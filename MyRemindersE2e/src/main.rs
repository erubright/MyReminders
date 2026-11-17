mod api;
mod error;
mod nats;
mod rest;
mod scenario;

use anyhow::{Result, bail};
use std::process::ExitCode;
use std::time::{Duration, Instant};

use crate::nats::NatsApi;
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
    //  Run the scenario lifecycle with REST implementation
    scenario::run(&RestClient::new(http, &config.app_url), "rest").await?;
    let nats = NatsApi::connect(&config.nats_url).await?;
    println!("ok    connected to {}", config.nats_url);
    //  Run the scenario lifecycle with NATS implementation
    scenario::run(&nats, "nats").await?;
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
