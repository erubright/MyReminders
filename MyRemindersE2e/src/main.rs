mod error;
mod rest;

use std::process::ExitCode;
use std::time::{Duration, Instant};

use anyhow::{Result, bail};

use my_reminders_cli::models::{ReminderQuery, ReminderRequest};

use crate::error::ApiError;
use crate::rest::RestClient;

/// Where the system under test lives; overridable so the same binary runs on the Mac or in compose.
struct Config {
    app_url: String,
    nats_url: String,
}

impl Config {
    fn from_env() -> Self {
        Self {
            app_url: env_or("APP_URL", "http://localhost:8080"),
            nats_url: env_or("NATS_URL", "nats://localhost:4222"),
        }
    }
}

fn env_or(name: &str, default: &str) -> String {
    std::env::var(name).unwrap_or_else(|_| default.to_string())
}

#[tokio::main]
async fn main() -> ExitCode {
    let config = Config::from_env();
    match run(&config).await {
        Ok(()) => {
            println!("PASS");
            ExitCode::SUCCESS
        }
        Err(err) => {
            eprintln!("FAIL: {err:#}");
            ExitCode::FAILURE
        }
    }
}

async fn run(config: &Config) -> Result<()> {
    let http = reqwest::Client::builder()
        .timeout(Duration::from_secs(5))
        .build()?;

    wait_until_ready(&http, &config.app_url, Duration::from_secs(60)).await?;
    println!("ok    {} is ready", config.app_url);
    smoke_test(&RestClient::new(http, &config.app_url)).await?;
    println!("todo  NATS at {}", config.nats_url);
    Ok(())
}

/// Polls the App's readiness probe, which is only UP when MyRemindersDb is ready too.
async fn wait_until_ready(http: &reqwest::Client, app_url: &str, timeout: Duration) -> Result<()> {
    let url = format!(
        "{}/actuator/health/readiness",
        app_url.trim_end_matches('/')
    );
    let deadline = Instant::now() + timeout;
    loop {
        let last = match http.get(&url).send().await {
            Ok(response) if response.status().is_success() => return Ok(()),
            Ok(response) => response.status().to_string(),
            Err(err) => err.to_string(),
        };
        if Instant::now() >= deadline {
            bail!("{url} not ready after {timeout:?}: {last}");
        }
        tokio::time::sleep(Duration::from_secs(2)).await;
    }
}

/// Step 2 only: one round trip through each REST call. Step 3 replaces this with the real scenario.
async fn smoke_test(rest: &RestClient) -> Result<()> {
    let created = rest
        .create(&ReminderRequest {
            title: "e2e smoke".to_string(),
            description: None,
            due_at: None,
            completed: false,
        })
        .await?;
    println!("ok    created {}", created.id);

    let mut request = ReminderRequest::from(&created);
    request.completed = true;
    let updated = rest.update(created.id, &request).await?;
    println!(
        "ok    updated {} completed={}",
        updated.id, updated.completed
    );

    let fetched = rest.get(created.id).await?;
    println!("ok    got {} '{}'", fetched.id, fetched.title);

    let query = ReminderQuery {
        title: Some("e2e smoke".to_string()),
        ..Default::default()
    };
    println!("ok    listed {}", rest.list(&query).await?.len());

    rest.delete(created.id).await?;
    println!("ok    deleted {}", created.id);

    match rest.get(created.id).await {
        Err(ApiError::NotFound) => println!("ok    get after delete is NotFound"),
        other => bail!("expected NotFound after delete, got {other:?}"),
    }

    let invalid = ReminderRequest {
        title: String::new(),
        ..request
    };
    match rest.create(&invalid).await {
        Err(ApiError::Validation(errors)) => println!("ok    empty title rejected: {errors:?}"),
        other => bail!("expected Validation for empty title, got {other:?}"),
    }
    Ok(())
}
