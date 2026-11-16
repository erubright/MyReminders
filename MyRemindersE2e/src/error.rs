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
}
