use my_reminders_cli::client::{ClientError, RemindersClient};
use my_reminders_cli::models::{Reminder, ReminderEvent, ReminderQuery, ReminderRequest};

use std::process::ExitCode;
use std::time::Duration;

use anyhow::Result;
use chrono::{DateTime, Local, Utc};
use clap::{ArgGroup, Args, Parser, Subcommand};
use futures::StreamExt;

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

    /// Print JSON instead of a table output
    #[arg(long, global = true)]
    json: bool,

    #[command(subcommand)]
    command: Command,
}

#[derive(Debug, Subcommand)]
enum Command {
    /// Create a reminder
    Add(AddArgs),

    /// List reminders, soonest due first
    List(ListArgs),

    /// Show one reminder in detail
    Get {
        /// Reminder id
        id: i64,
    },

    /// Delete a reminder
    Delete {
        /// Reminder id
        id: i64,
    },

    /// Change fields of a reminder; anything not given stays as it is
    Update(UpdateArgs),

    /// Mark a reminder as completed
    Done {
        /// Reminder id
        id: i64,
    },

    /// Print reminder changes as they happen (Ctrl+C to stop)
    Watch,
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

#[derive(Debug, Args)]
struct AddArgs {
    /// What to be reminded about
    title: String,

    /// Longer notes
    #[arg(short, long)]
    description: Option<String>,

    /// When it is due (RFC 3339, e.g. 2026-12-01T09:00:00Z)
    #[arg(long)]
    due: Option<DateTime<Utc>>,
}

impl From<AddArgs> for ReminderRequest {
    fn from(args: AddArgs) -> Self {
        ReminderRequest {
            title: args.title,
            description: args.description,
            due_at: args.due,
            completed: false,
        }
    }
}

#[derive(Debug, Args)]
#[command(group(
    ArgGroup::new("changes")
        .required(true)
        .multiple(true)
        .args(["title", "description", "clear_description", "due", "clear_due", "done", "open"])
))]
struct UpdateArgs {
    /// Reminder id
    id: i64,

    /// New title
    #[arg(long)]
    title: Option<String>,

    /// New description
    #[arg(short, long, conflicts_with = "clear_description")]
    description: Option<String>,

    /// Remove the description
    #[arg(long)]
    clear_description: bool,

    /// New due time (RFC 3339, e.g. 2026-12-01T09:00:00Z)
    #[arg(long, conflicts_with = "clear_due")]
    due: Option<DateTime<Utc>>,

    /// Remove the due time
    #[arg(long)]
    clear_due: bool,

    /// Mark as completed
    #[arg(long, conflicts_with = "open")]
    done: bool,

    /// Mark as not completed
    #[arg(long)]
    open: bool,
}

impl UpdateArgs {
    /// Applies only the changes the user asked for.
    fn apply(self, request: &mut ReminderRequest) {
        if let Some(title) = self.title {
            request.title = title;
        }

        if self.clear_description {
            request.description = None;
        } else if self.description.is_some() {
            request.description = self.description;
        }

        if self.clear_due {
            request.due_at = None;
        } else if self.due.is_some() {
            request.due_at = self.due;
        }

        if self.done {
            request.completed = true;
        } else if self.open {
            request.completed = false;
        }
    }
}

#[tokio::main]
async fn main() -> ExitCode {
    match run(Cli::parse()).await {
        Ok(()) => ExitCode::SUCCESS,
        Err(err) => {
            report(&err);
            ExitCode::FAILURE
        }
    }
}

async fn run(cli: Cli) -> Result<()> {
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
        Command::Add(args) => {
            let reminder = client.create(&args.into()).await?;
            if cli.json {
                print_reminder(&reminder, true)?;
            } else {
                println!("Created reminder {}.", reminder.id);
            }
        }
        Command::Update(args) => {
            let id = args.id;
            let reminder = client.modify(id, |request| args.apply(request)).await?;
            print_reminder(&reminder, cli.json)?;
        }
        Command::Done { id } => {
            let reminder = client
                .modify(id, |request| request.completed = true)
                .await?;
            if cli.json {
                print_reminder(&reminder, true)?;
            } else {
                println!("Completed reminder {id}: {}", reminder.title);
            }
        }
        Command::Watch => {
            let mut events = client.watch().await?;
            eprintln!("Watching for reminder changes (Ctrl+C to stop)...");
            while let Some(event) = events.next().await {
                match event {
                    Ok(event) => print_event(&event, cli.json)?,
                    Err(err) => eprintln!("Skipping event: {err}."),
                }
            }
        }
    }

    Ok(())
}

/// Prints the error chain, plus any per-field validation errors from the service.
fn report(err: &anyhow::Error) {
    eprintln!("Error: {err:?}");

    if let Some(ClientError::Service {
        errors: Some(errors),
        ..
    }) = err.downcast_ref::<ClientError>()
    {
        for (field, messages) in errors {
            for message in messages {
                eprintln!("  {field}: {message}");
            }
        }
    }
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

fn print_event(event: &ReminderEvent, json: bool) -> Result<()> {
    if json {
        // One compact object per line (NDJSON), so it can be piped to jq.
        println!("{}", serde_json::to_string(event)?);
        return Ok(());
    }

    let now = Local::now().format("%H:%M:%S");
    match event {
        ReminderEvent::Created(r) => println!("{now}  created  {}", describe(r)),
        ReminderEvent::Updated(r) => println!("{now}  updated  {}", describe(r)),
        ReminderEvent::Deleted { id } => println!("{now}  deleted  #{id}"),
    }
    Ok(())
}

/// `#7 Dentist [done] (due 2026-11-20 09:30)`
fn describe(r: &Reminder) -> String {
    let mut text = format!("#{} {}", r.id, r.title);
    if r.completed {
        text.push_str(" [done]");
    }
    if let Some(due) = r.due_at {
        text.push_str(&format!(" (due {})", format_local(due)));
    }
    text
}

fn format_due(due: Option<DateTime<Utc>>) -> String {
    due.map(format_local).unwrap_or_else(|| "-".to_string())
}

fn format_local(time: DateTime<Utc>) -> String {
    time.with_timezone(&Local)
        .format("%Y-%m-%d %H:%M")
        .to_string()
}
