mod client;
mod models;

use std::time::Duration;

use anyhow::Result;
use chrono::{DateTime, Local, Utc};
use clap::{Args, Parser, Subcommand};

use client::RemindersClient;
use models::{Reminder, ReminderQuery};

#[derive(Debug, Parser)]
#[command(name = "remind", version, about)]
struct Cli {
    /// NATS server URL
    #[arg(
        long,
        env = "NATS_URL",
        default_value = "nats://localhost:4222",
        global = true
    )]
    server: String,

    /// Seconds to wait when connecting and for each reply
    #[arg(long, default_value_t = 5, global = true)]
    timeout: u64,

    /// Print JSON instead of a table
    #[arg(long, global = true)]
    json: bool,

    #[command(subcommand)]
    command: Command,
}

#[derive(Debug, Subcommand)]
enum Command {
    /// List reminders, soonest due first
    List(ListArgs),

    /// Show one reminder in detail
    Get{
        /// Reminder id
        id: i64
    },

    /// Delete a reminder
    Delete{
        /// Reminder id
        id: i64
    },
}

#[derive(Debug, Args)]
struct ListArgs {
    /// Only reminders whose title contains this text (case-insensitive)
    #[arg(long)]
    title: Option<String>,

    /// Only completed reminders
    #[arg(long, conflicts_with = "open")]
    done: bool,

    /// Only reminders not yet completed
    #[arg(long)]
    open: bool,

    /// Only reminders due before this time (RFC 3339, e.g. 2026-12-01T00:00:00Z)
    #[arg(long)]
    due_before: Option<DateTime<Utc>>,

    /// Only reminders due at or after this time
    #[arg(long)]
    due_after: Option<DateTime<Utc>>,

    /// Maximum number to return (service default 50, max 200)
    #[arg(long)]
    limit: Option<u32>,

    /// Number to skip, for paging
    #[arg(long)]
    offset: Option<u32>,
}

impl From<ListArgs> for ReminderQuery {
    fn from(args: ListArgs) -> Self {
        let completed = match (args.done, args.open) {
            (true, _) => Some(true),
            (_, true) => Some(false),
            _ => None,
        };
        ReminderQuery {
            title: args.title,
            completed,
            due_before: args.due_before,
            due_after: args.due_after,
            limit: args.limit,
            offset: args.offset,
        }
    }
}

#[tokio::main]
async fn main() -> Result<()> {
    let cli = Cli::parse();
    let client = RemindersClient::connect(&cli.server, Duration::from_secs(cli.timeout)).await?;

    match cli.command {
        Command::List(args) => {
            let reminders = client.list(&args.into()).await?;
            print_reminders(&reminders, cli.json)?;
        }
        Command::Get { id } => {
            let reminder = client.get(id).await?;
            print_reminder(&reminder, cli.json)?;
        }
        Command::Delete { id } => {
            client.delete(id).await?;
            println!("Deleted reminder {id}.");
        }
    }

    Ok(())
}

fn print_reminders(reminders: &[Reminder], json: bool) -> Result<()> {
    if json {
        println!("{}", serde_json::to_string_pretty(reminders)?);
        return Ok(());
    }
    if reminders.is_empty() {
        println!("No reminders.");
        return Ok(());
    }

    println!("{:>5}  {:<4}  {:<16}  TITLE", "ID", "DONE", "DUE");
    for r in reminders {
        println!(
            "{:>5}  {:<4}  {:<16}  {}",
            r.id,
            if r.completed { "yes" } else { "" },
            format_due(r.due_at),
            r.title
        );
    }
    Ok(())
}

fn print_reminder(r: &Reminder, json: bool) -> Result<()> {
    if json {
        println!("{}", serde_json::to_string_pretty(r)?);
        return Ok(());
    }

    println!("ID:          {}", r.id);
    println!("Title:       {}", r.title);
    println!("Description: {}", r.description.as_deref().unwrap_or("-"));
    println!("Due:         {}", format_due(r.due_at));
    println!("Completed:   {}", if r.completed { "yes" } else { "no" });
    println!("Created:     {}", format_local(r.created_at));
    println!("Updated:     {}", format_local(r.updated_at));
    Ok(())
}

fn format_due(due: Option<DateTime<Utc>>) -> String {
    due.map(format_local).unwrap_or_else(|| "-".to_string())
}

fn format_local(time: DateTime<Utc>) -> String {
    time.with_timezone(&Local).format("%Y-%m-%d %H:%M").to_string()
}