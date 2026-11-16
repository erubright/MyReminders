//! NATS request/reply client for the MyRemindersDb `reminders.svc.*` endpoints.

use std::time::Duration;

use async_nats::{ConnectOptions, Message, RequestErrorKind};
use futures::{Stream, StreamExt};
use serde::{Serialize, de::DeserializeOwned};
use thiserror::Error;

use crate::models::{
    IdMessage, Reminder, ReminderDeletedEvent, ReminderEvent, ReminderQuery, ReminderRequest,
    UpdateReminderMessage, ValidationErrors,
};

const SUBJECT_PREFIX: &str = "reminders.svc";
const EVENTS_PREFIX: &str = "reminders.events";
const SERVICE_ERROR: &str = "Nats-Service-Error";
const SERVICE_ERROR_CODE: &str = "Nats-Service-Error-Code";

/// Everything that can go wrong talking to the reminders service.
#[derive(Debug, Error)]
pub enum ClientError {
    #[error("cannot connect to NATS at {url}")]
    Connect {
        url: String,
        #[source]
        source: async_nats::ConnectError,
    },

    #[error("no reminders service is listening on '{0}' (is MyRemindersDb running?)")]
    NoResponders(String),

    #[error("the reminders service did not reply in time")]
    TimedOut,

    #[error("NATS request failed")]
    Request(#[source] async_nats::RequestError),

    #[error("{message} (service error {code})")]
    Service {
        code: u16,
        message: String,
        errors: Option<ValidationErrors>,
    },

    #[error("could not encode the request")]
    Encode(#[source] serde_json::Error),

    #[error("cannot subscribe to reminder events")]
    Subscribe(#[source] async_nats::SubscribeError),

    #[error("unknown event subject '{0}'")]
    UnknownEvent(String),

    #[error("could not decode a message from the reminders service")]
    Decode(#[source] serde_json::Error),
}

/// A connection to NATS, with one method per service endpoint.
pub struct RemindersClient {
    nats: async_nats::Client,
}

impl RemindersClient {
    pub async fn connect(url: &str, timeout: Duration) -> Result<Self, ClientError> {
        let nats = ConnectOptions::new()
            .name("remind-cli")
            .connection_timeout(timeout)
            .request_timeout(Some(timeout))
            .connect(url)
            .await
            .map_err(|source| ClientError::Connect {
                url: url.to_string(),
                source,
            })?;
        Ok(Self { nats })
    }

    pub async fn list(&self, query: &ReminderQuery) -> Result<Vec<Reminder>, ClientError> {
        let reply = self.request("list", query).await?;
        decode(&reply)
    }

    pub async fn get(&self, id: i64) -> Result<Reminder, ClientError> {
        let reply = self.request("get", &IdMessage { id }).await?;
        decode(&reply)
    }

    /// Success is and empty reply
    pub async fn delete(&self, id: i64) -> Result<(), ClientError> {
        self.request("delete", &IdMessage { id }).await?;
        Ok(())
    }

    pub async fn create(&self, request: &ReminderRequest) -> Result<Reminder, ClientError> {
        let reply = self.request("create", request).await?;
        decode(&reply)
    }

    pub async fn update(
        &self,
        id: i64,
        reminder: ReminderRequest,
    ) -> Result<Reminder, ClientError> {
        let reply = self
            .request("update", &UpdateReminderMessage { id, reminder })
            .await?;
        decode(&reply)
    }

    /// Read-modify-write: fetches the reminder, lets `change` edit a copy of it,
    /// and sends the whole thing back (update replaces every field).
    pub async fn modify(
        &self,
        id: i64,
        change: impl FnOnce(&mut ReminderRequest),
    ) -> Result<Reminder, ClientError> {
        let current = self.get(id).await?;
        let mut request = ReminderRequest::from(&current);
        change(&mut request);
        self.update(id, request).await
    }

    /// Subscribes to `reminders.events.>`; the stream yields one item per change, forever.
    pub async fn watch(
        &self,
    ) -> Result<impl Stream<Item = Result<ReminderEvent, ClientError>>, ClientError> {
        let subscriber = self
            .nats
            .subscribe(format!("{EVENTS_PREFIX}.>"))
            .await
            .map_err(ClientError::Subscribe)?;

        Ok(subscriber.map(|msg| parse_event(&msg)))
    }

    /// Sends `body` as JSON to `reminders.svc.<endpoint>` and returns the reply,
    /// or the service error carried in its headers.
    async fn request<B: Serialize>(
        &self,
        endpoint: &str,
        body: &B,
    ) -> Result<Message, ClientError> {
        let subject = format!("{SUBJECT_PREFIX}.{endpoint}");
        let payload = serde_json::to_vec(body).map_err(ClientError::Encode)?;

        let reply = self
            .nats
            .request(subject.clone(), payload.into())
            .await
            .map_err(|e| match e.kind() {
                RequestErrorKind::NoResponders => ClientError::NoResponders(subject),
                RequestErrorKind::TimedOut => ClientError::TimedOut,
                _ => ClientError::Request(e),
            })?;

        check_service_error(reply)
    }
}

/// A NATS service signals failure with headers, not the body.
fn check_service_error(reply: Message) -> Result<Message, ClientError> {
    let Some(headers) = &reply.headers else {
        return Ok(reply);
    };
    let Some(code) = headers.get(SERVICE_ERROR_CODE) else {
        return Ok(reply);
    };

    Err(ClientError::Service {
        code: code.as_str().parse().unwrap_or(0),
        message: headers
            .get(SERVICE_ERROR)
            .map(|v| v.to_string())
            .unwrap_or_default(),
        errors: serde_json::from_slice(&reply.payload).ok(),
    })
}

fn decode<T: DeserializeOwned>(reply: &Message) -> Result<T, ClientError> {
    serde_json::from_slice(&reply.payload).map_err(ClientError::Decode)
}

/// The last subject token says what happened; the payload depends on it.
fn parse_event(msg: &Message) -> Result<ReminderEvent, ClientError> {
    let kind = msg
        .subject
        .as_str()
        .strip_prefix(EVENTS_PREFIX)
        .and_then(|rest| rest.strip_prefix('.'));

    match kind {
        Some("created") => Ok(ReminderEvent::Created(decode(msg)?)),
        Some("updated") => Ok(ReminderEvent::Updated(decode(msg)?)),
        Some("deleted") => {
            let deleted: ReminderDeletedEvent = decode(msg)?;
            Ok(ReminderEvent::Deleted { id: deleted.id })
        }
        _ => Err(ClientError::UnknownEvent(msg.subject.to_string())),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use async_nats::HeaderMap;

    fn reply(headers: Option<HeaderMap>, body: &str) -> Message {
        message("_INBOX.test", headers, body)
    }

    fn message(subject: &str, headers: Option<HeaderMap>, body: &str) -> Message {
        Message {
            subject: subject.into(),
            reply: None,
            payload: body.to_owned().into(),
            headers,
            status: None,
            description: None,
            length: body.len(),
        }
    }

    fn error_headers(code: &str, message: &str) -> HeaderMap {
        let mut headers = HeaderMap::new();
        headers.insert(SERVICE_ERROR_CODE, code);
        headers.insert(SERVICE_ERROR, message);
        headers
    }

    #[test]
    fn reply_without_headers_is_success() {
        let msg = check_service_error(reply(None, "[]")).expect("no error headers");
        assert_eq!(&msg.payload[..], b"[]");
    }

    #[test]
    fn not_found_becomes_service_error() {
        let err =
            check_service_error(reply(Some(error_headers("404", "Not Found")), "")).unwrap_err();

        match err {
            ClientError::Service {
                code,
                message,
                errors,
            } => {
                assert_eq!(code, 404);
                assert_eq!(message, "Not Found");
                assert!(errors.is_none());
            }
            other => panic!("expected Service error, got {other:?}"),
        }
    }

    #[test]
    fn validation_failure_carries_field_errors() {
        let body = r#"{"Title":["The Title field is required."]}"#;
        let err = check_service_error(reply(Some(error_headers("400", "Validation failed")), body))
            .unwrap_err();

        let ClientError::Service {
            code: 400,
            errors: Some(errors),
            ..
        } = err
        else {
            panic!("expected 400 with errors, got {err:?}");
        };
        assert_eq!(errors["Title"], vec!["The Title field is required."]);
    }

    #[test]
    fn parses_created_event() {
        let body = r#"{"id":3,"title":"Buy milk","description":null,"dueAt":null,"completed":false,"createdAt":"2026-11-15T21:48:17Z","updatedAt":"2026-11-15T21:48:17Z"}"#;

        let event = parse_event(&message("reminders.events.created", None, body)).unwrap();

        let ReminderEvent::Created(reminder) = event else {
            panic!("expected Created, got {event:?}");
        };
        assert_eq!(reminder.id, 3);
        assert_eq!(reminder.title, "Buy milk");
    }

    #[test]
    fn parses_deleted_event() {
        let event = parse_event(&message("reminders.events.deleted", None, r#"{"id":3}"#)).unwrap();
        assert_eq!(event, ReminderEvent::Deleted { id: 3 });
    }

    #[test]
    fn unknown_event_subject_is_an_error() {
        let err = parse_event(&message("reminders.events.archived", None, "{}")).unwrap_err();
        assert!(
            matches!(err, ClientError::UnknownEvent(subject) if subject == "reminders.events.archived")
        );
    }

    #[test]
    fn bad_event_payload_is_a_decode_error() {
        let err = parse_event(&message("reminders.events.updated", None, "not json")).unwrap_err();
        assert!(matches!(err, ClientError::Decode(_)));
    }
}
