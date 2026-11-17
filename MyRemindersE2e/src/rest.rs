use crate::api::RemindersApi;
use my_reminders_cli::models::{Reminder, ReminderQuery, ReminderRequest, ValidationErrors};
use reqwest::{Response, StatusCode};
use serde::Deserialize;
use serde::de::DeserializeOwned;

use crate::error::ApiError;

pub struct RestClient {
    http: reqwest::Client,
    base_url: String,
}

impl RestClient {
    pub fn new(http: reqwest::Client, app_url: &str) -> Self {
        Self {
            http,
            base_url: format!("{}/api/reminders", app_url.trim_end_matches('/')),
        }
    }
    fn url(&self, id: i64) -> String {
        format!("{}/{id}", self.base_url)
    }
}

impl RemindersApi for RestClient {
    async fn list(&self, query: &ReminderQuery) -> Result<Vec<Reminder>, ApiError> {
        let response = self.http.get(&self.base_url).query(query).send().await?;
        read(response).await
    }

    async fn get(&self, id: i64) -> Result<Reminder, ApiError> {
        let response = self.http.get(self.url(id)).send().await?;
        read(response).await
    }

    async fn create(&self, request: &ReminderRequest) -> Result<Reminder, ApiError> {
        let response = self.http.post(&self.base_url).json(request).send().await?;
        read(response).await
    }

    async fn update(&self, id: i64, request: &ReminderRequest) -> Result<Reminder, ApiError> {
        let response = self.http.put(self.url(id)).json(request).send().await?;
        read(response).await
    }

    async fn delete(&self, id: i64) -> Result<(), ApiError> {
        let response = self.http.delete(self.url(id)).send().await?;
        check(response).await?;
        Ok(())
    }
}

/// The parts of ASP.NET's ValidationProblem body we care about.
#[derive(Deserialize)]
struct ValidationProblem {
    errors: ValidationErrors,
}

/// Turns 404 / 400 / other non-2xx statuses into `ApiError`s; passes 2xx responses through.
async fn check(response: Response) -> Result<Response, ApiError> {
    match response.status() {
        status if status.is_success() => Ok(response),
        StatusCode::NOT_FOUND => Err(ApiError::NotFound),
        StatusCode::BAD_REQUEST => {
            let problem: ValidationProblem = response.json().await?;
            Err(ApiError::Validation(problem.errors))
        }
        status => Err(ApiError::Status(status)),
    }
}

/// `check`, then decode the JSON body as `T`.
async fn read<T: DeserializeOwned>(response: Response) -> Result<T, ApiError> {
    Ok(check(response).await?.json().await?)
}
