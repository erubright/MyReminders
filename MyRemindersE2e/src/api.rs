use my_reminders_cli::models::{Reminder, ReminderQuery, ReminderRequest};

use crate::error::ApiError;

/// The five operations, whichever way the scenario talks to MyReminders (REST or NATS).
pub trait RemindersApi {
    async fn list(&self, query: &ReminderQuery) -> Result<Vec<Reminder>, ApiError>;
    async fn get(&self, id: i64) -> Result<Reminder, ApiError>;
    async fn create(&self, request: &ReminderRequest) -> Result<Reminder, ApiError>;
    async fn update(&self, id: i64, request: &ReminderRequest) -> Result<Reminder, ApiError>;
    async fn delete(&self, id: i64) -> Result<(), ApiError>;
}
