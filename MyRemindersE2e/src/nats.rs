use crate::api::RemindersApi;
use crate::error::ApiError;
use my_reminders_cli::client::RemindersClient;
use my_reminders_cli::models::{Reminder, ReminderQuery, ReminderRequest};
use std::time::Duration;

/// A NATS client's API: MyRemindersDb `reminders.svc.*`, through the CLI's `RemindersClient`.
pub struct NatsApi(RemindersClient);

impl NatsApi {
    pub async fn connect(url: &str) -> Result<Self, ApiError> {
        let client = RemindersClient::connect(url, Duration::from_secs(5)).await?;
        Ok(Self(client))
    }
}

impl RemindersApi for NatsApi {
    async fn list(&self, query: &ReminderQuery) -> Result<Vec<Reminder>, ApiError> {
        Ok(self.0.list(query).await?)
    }

    async fn get(&self, id: i64) -> Result<Reminder, ApiError> {
        Ok(self.0.get(id).await?)
    }

    async fn create(&self, request: &ReminderRequest) -> Result<Reminder, ApiError> {
        Ok(self.0.create(request).await?)
    }

    async fn update(&self, id: i64, request: &ReminderRequest) -> Result<Reminder, ApiError> {
        Ok(self.0.update(id, request.clone()).await?)
    }

    async fn delete(&self, id: i64) -> Result<(), ApiError> {
        Ok(self.0.delete(id).await?)
    }
}
