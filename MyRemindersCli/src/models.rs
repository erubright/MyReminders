use chrono::{DateTime, Utc};
use serde::{Deserialize, Serialize};
use std::collections::HashMap;

/// A reminder as returned by the MyRemindersDb service (mirrors the .NET `ReminderResponse`).
#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct Reminder {
    pub id: i64,
    pub title: String,
    pub description: Option<String>,
    pub due_at: Option<DateTime<Utc>>,
    pub completed: bool,
    pub created_at: DateTime<Utc>,
    pub updated_at: DateTime<Utc>,
}

/// Filters for `reminders.svc.list` (mirrors the .NET `ReminderQuery`). Unset fields are omitted.
#[derive(Debug, Default, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReminderQuery {
    #[serde(skip_serializing_if = "Option::is_none")]
    pub title: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub completed: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub due_before: Option<DateTime<Utc>>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub due_after: Option<DateTime<Utc>>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub limit: Option<u32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub offset: Option<u32>,
}

/// Body for create, and the reminder part of update for the MyRemindersDb service (mirrors the .NET `ReminderRequest`).
#[derive(Debug, Clone, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReminderRequest {
    pub title: String,
    pub description: Option<String>,
    pub due_at: Option<DateTime<Utc>>,
    pub completed: bool,
}
impl From<&Reminder> for ReminderRequest {
    fn from(r: &Reminder) -> Self {
        Self {
            title: r.title.clone(),
            description: r.description.clone(),
            due_at: r.due_at,
            completed: r.completed,
        }
    }
}

/// The body for get and delete for the MyRemindersDb service (mirrors the .NET `ReminderIdMessage`).
#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct IdMessage {
    pub id: i64,
}

/// The update request for the MyRemindersDb service (mirrors the .NET `UpdateReminderMessage`).
#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct UpdateReminderMessage {
    pub id: i64,
    pub reminder: ReminderRequest,
}

/// Errors when validating ReminderRequest for the MyRemindersDb service (mirrors the .NET `error dictionary in TryValidate`).
pub type ValidationErrors = HashMap<String, Vec<String>>;

/// Payload of `reminders.events.deleted` (mirrors the .NET `ReminderDeletedEvent`).
#[derive(Debug, Clone, PartialEq, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ReminderDeletedEvent {
    pub id: i64,
}

/// A change announced by MyRemindersDb on `reminders.events.*`.
/// Serializes as one flat JSON object tagged with `"event"`.
#[derive(Debug, Clone, PartialEq, Serialize)]
#[serde(tag = "event", rename_all = "lowercase")]
pub enum ReminderEvent {
    Created(Reminder),
    Updated(Reminder),
    Deleted { id: i64 },
}

#[cfg(test)]
mod tests {
    use super::*;
    use chrono::{TimeZone, Timelike};

    // Real reply captured from reminders.svc.get / list
    const REMINDER_JSON: &str = r#"{"id":1,"title":"Buy milk","description":"2% gallon","dueAt":"2026-11-15T17:00:00Z","completed":false,"createdAt":"2026-11-14T20:46:42.673338Z","updatedAt":"2026-11-14T20:46:42.673338Z"}"#;
    const NO_DUE_JSON: &str = r#"{"id":1,"title":"Buy milk","description":null,"dueAt":null,"completed":false,"createdAt":"2026-11-14T20:46:42.673338Z","updatedAt":"2026-11-14T20:46:42.673338Z"}"#;

    #[test]
    fn deserializes_reminder_from_service_json() {
        let r: Reminder = serde_json::from_str(REMINDER_JSON).expect("valid reminder JSON");

        assert_eq!(r.id, 1);
        assert_eq!(r.title, "Buy milk");
        assert_eq!(r.description.as_deref(), Some("2% gallon"));
        assert_eq!(
            r.due_at,
            Some(Utc.with_ymd_and_hms(2026, 11, 15, 17, 0, 0).unwrap())
        );
        assert!(!r.completed);
        assert_eq!(r.created_at.nanosecond(), 673_338_000); // microseconds survive
    }

    #[test]
    fn null_fields_deserialize_as_none() {
        let r: Reminder = serde_json::from_str(NO_DUE_JSON).expect("valid reminder JSON");
        assert_eq!(r.description, None);
        assert_eq!(r.due_at, None);
    }

    #[test]
    fn default_reminder_query_serialize_empty_object() {
        assert_eq!(
            serde_json::to_string(&ReminderQuery::default()).unwrap(),
            "{}"
        );
    }

    #[test]
    fn set_reminder_query_fields_serialize() {
        let q = ReminderQuery {
            title: Some("milk".to_string()),
            due_after: Some(Utc.with_ymd_and_hms(2026, 11, 20, 14, 0, 0).unwrap()),
            limit: Some(3),
            ..Default::default()
        };
        assert_eq!(
            serde_json::to_value(&q).unwrap(),
            serde_json::json!({"title": "milk", "dueAfter": "2026-11-20T14:00:00Z", "limit": 3})
        );
    }

    #[test]
    fn reminder_request_none_sent_null() {
        let req = ReminderRequest {
            title: "x".into(),
            description: None,
            due_at: None,
            completed: false,
        };
        assert_eq!(
            serde_json::to_value(&req).unwrap(),
            serde_json::json!({"title": "x", "description": null, "dueAt": null, "completed": false})
        );
    }

    #[test]
    fn reminder_request_all_fields() {
        let req = ReminderRequest {
            title: "reminder_1".into(),
            description: Some("description".into()),
            due_at: Some(Utc.with_ymd_and_hms(2026, 11, 20, 14, 0, 0).unwrap()),
            completed: true,
        };
        assert_eq!(
            serde_json::to_value(&req).unwrap(),
            serde_json::json!({"title": "reminder_1", "description": "description", "dueAt": "2026-11-20T14:00:00Z", "completed": true})
        );
    }

    #[test]
    fn reminder_request_from() {
        let r: Reminder = serde_json::from_str(REMINDER_JSON).unwrap();
        let req = ReminderRequest::from(&r);
        assert_eq!(
            req,
            ReminderRequest {
                title: "Buy milk".into(),
                description: Some("2% gallon".into()),
                due_at: r.due_at,
                completed: false,
            }
        );
    }

    #[test]
    fn update_reminder_request_all_fields() {
        let update_req = UpdateReminderMessage {
            id: 1,
            reminder: ReminderRequest {
                title: "reminder_1".into(),
                description: Some("description".into()),
                due_at: Some(Utc.with_ymd_and_hms(2026, 11, 20, 14, 0, 0).unwrap()),
                completed: true,
            },
        };
        assert_eq!(
            serde_json::to_value(&update_req).unwrap(),
            serde_json::json!({"id":1,"reminder":{"title": "reminder_1", "description": "description", "dueAt": "2026-11-20T14:00:00Z", "completed": true}})
        );
    }

    // Real 400 body captured from reminders.svc.create with no title
    const VALIDATION_ERRORS_JSON: &str = r#"{"Title":["The Title field is required."]}"#;

    #[test]
    fn validation_errors_deserialize_from_service_json() {
        let errors: ValidationErrors =
            serde_json::from_str(VALIDATION_ERRORS_JSON).expect("valid errors JSON");

        assert_eq!(errors.len(), 1);
        assert_eq!(errors["Title"], vec!["The Title field is required."]);
        assert!(errors.get("title").is_none()); // keys are case-sensitive, as sent
    }

    #[test]
    fn validation_errors_keep_multiple_messages_per_field() {
        let json = r#"{"Title":["The Title field is required.","Another rule"],"":["Object-level error"]}"#;
        let errors: ValidationErrors = serde_json::from_str(json).unwrap();

        assert_eq!(errors["Title"].len(), 2);
        assert_eq!(errors[""], vec!["Object-level error"]);
    }
    #[test]
    fn deleted_event_deserializes_from_service_json() {
        let event: ReminderDeletedEvent = serde_json::from_str(r#"{"id":3}"#).unwrap();
        assert_eq!(event, ReminderDeletedEvent { id: 3 });
    }

    #[test]
    fn reminder_event_serializes_flat_with_event_tag() {
        let reminder: Reminder = serde_json::from_str(REMINDER_JSON).unwrap();

        let created = serde_json::to_value(ReminderEvent::Created(reminder)).unwrap();
        assert_eq!(created["event"], "created");
        assert_eq!(created["id"], 1);

        let deleted = serde_json::to_string(&ReminderEvent::Deleted { id: 3 }).unwrap();
        assert_eq!(deleted, r#"{"event":"deleted","id":3}"#);
    }
}
