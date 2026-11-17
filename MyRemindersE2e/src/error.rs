use my_reminders_cli::client::ClientError;
use my_reminders_cli::models::ValidationErrors;
use reqwest::StatusCode;
use thiserror::Error;

/// What a scenario step can get back, whichever way it talks to MyReminders.
#[derive(Debug, Error)]
pub enum ApiError {
    #[error("reminder not found")]
    NotFound,

    #[error("validation failed: {0:?}")]
    Validation(ValidationErrors),

    #[error("unexpected HTTP status {0}")]
    Status(StatusCode),

    #[error("HTTP request failed")]
    Http(#[from] reqwest::Error),

    #[error(transparent)]
    Nats(ClientError),
}
/// NATS service errors carry an HTTP-like code; map them onto the same outcomes as REST.
impl From<ClientError> for ApiError {
    fn from(err: ClientError) -> Self {
        match err {
            ClientError::Service { code: 404, .. } => ApiError::NotFound,
            ClientError::Service {
                code: 400,
                errors: Some(errors),
                ..
            } => ApiError::Validation(errors),
            other => ApiError::Nats(other),
        }
    }
}
