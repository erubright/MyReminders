use std::collections::BTreeSet;
use std::fmt::Debug;

use anyhow::{Result, bail, ensure};
use chrono::{DateTime, TimeZone, Utc};
use my_reminders_cli::models::{Reminder, ReminderQuery, ReminderRequest};

use crate::api::RemindersApi;
use crate::error::ApiError;

/// Runs the whole create → update → get → list → delete lifecycle against `api`,
/// then deletes anything it created, even when a step failed.
pub async fn run(api: &impl RemindersApi, name: &str) -> Result<()> {
    let prefix = format!("e2e-{name}-{}", Utc::now().timestamp_millis());
    let mut created = Vec::new();

    let result = lifecycle(api, name, &prefix, &mut created).await;

    for id in created {
        // Best effort: the delete step normally removed them already (NotFound is fine).
        let _ = api.delete(id).await;
    }
    result
}

async fn lifecycle(
    api: &impl RemindersApi,
    name: &str,
    prefix: &str,
    created: &mut Vec<i64>,
) -> Result<()> {
    let ok = |step: &str| println!("ok    [{name}] {step}");
    let jan_15 = utc(2030, 1, 15);
    let feb_01 = utc(2030, 2, 1);
    let mar_01 = utc(2030, 3, 1);

    // 1. Create: one bare, one with every field set, one already completed.
    let bare = request(&format!("{prefix} groceries"), None, None, false);
    let full = request(
        &format!("{prefix} dentist"),
        Some("bring x-rays"),
        Some(feb_01),
        false,
    );
    let done = request(&format!("{prefix} taxes"), None, Some(mar_01), true);

    let mut groceries = create(api, &bare, created).await?;
    let mut dentist = create(api, &full, created).await?;
    let mut taxes = create(api, &done, created).await?;
    ok("create: 3 reminders round-trip their fields");

    match api.create(&request("", None, None, false)).await {
        Err(ApiError::Validation(errors)) if errors.contains_key("Title") => {}
        other => bail!("create with empty title: expected a Title validation error, got {other:?}"),
    }
    ok("create: empty title is rejected");

    // 2. Update: set fields, complete one, clear a due date and reopen another.
    groceries = update(api, &groceries, |r| {
        r.description = Some("milk, eggs".into());
        r.due_at = Some(jan_15);
    })
    .await?;
    dentist = update(api, &dentist, |r| r.completed = true).await?;
    taxes = update(api, &taxes, |r| {
        r.due_at = None;
        r.completed = false;
    })
    .await?;
    ok("update: 3 reminders changed");

    match api.update(i64::MAX, &bare).await {
        Err(ApiError::NotFound) => {}
        other => bail!("update of a missing id: expected NotFound, got {other:?}"),
    }
    ok("update: missing id is NotFound");

    // 3. Get: what was stored is exactly what update returned.
    for expected in [&groceries, &dentist, &taxes] {
        let actual = api.get(expected.id).await?;
        expect_eq(&format!("get {}", expected.id), &actual, expected)?;
    }
    ok("get: 3 reminders match their update responses");

    // 4. List: filters, ordering (due date, no-due last) and paging, scoped to this run's prefix.
    let mine = || ReminderQuery {
        title: Some(prefix.to_string()),
        ..Default::default()
    };
    let all = [groceries.id, dentist.id, taxes.id];

    expect_eq("list by title", &ids(api, mine()).await?, &all.to_vec())?;
    let completed = ReminderQuery {
        completed: Some(true),
        ..mine()
    };
    expect_eq(
        "list completed",
        &ids(api, completed).await?,
        &vec![dentist.id],
    )?;
    let open = ReminderQuery {
        completed: Some(false),
        ..mine()
    };
    expect_eq(
        "list open",
        &ids(api, open).await?,
        &vec![groceries.id, taxes.id],
    )?;
    let before = ReminderQuery {
        due_before: Some(feb_01),
        ..mine()
    };
    expect_eq(
        "list due before Feb 1",
        &ids(api, before).await?,
        &vec![groceries.id],
    )?;
    let after = ReminderQuery {
        due_after: Some(feb_01),
        ..mine()
    };
    expect_eq(
        "list due on/after Feb 1",
        &ids(api, after).await?,
        &vec![dentist.id],
    )?;

    let page1 = ids(
        api,
        ReminderQuery {
            limit: Some(2),
            ..mine()
        },
    )
    .await?;
    let page2 = ids(
        api,
        ReminderQuery {
            limit: Some(2),
            offset: Some(2),
            ..mine()
        },
    )
    .await?;
    expect_eq("page sizes", &(page1.len(), page2.len()), &(2, 1))?;
    let paged: BTreeSet<i64> = page1.into_iter().chain(page2).collect();
    expect_eq(
        "pages cover every reminder once",
        &paged,
        &BTreeSet::from(all),
    )?;
    ok("list: title, completed, due range and paging");

    // 5. Delete: each one goes, stays gone, and a second delete is NotFound.
    for id in all {
        api.delete(id).await?;
        expect_not_found(&format!("get {id} after delete"), api.get(id).await)?;
        expect_not_found(&format!("delete {id} again"), api.delete(id).await)?;
    }
    expect_eq("list after delete", &ids(api, mine()).await?, &vec![])?;
    ok("delete: 3 reminders gone");
    Ok(())
}

/// Creates `request`, records its id for cleanup, and checks the stored fields.
async fn create(
    api: &impl RemindersApi,
    request: &ReminderRequest,
    created: &mut Vec<i64>,
) -> Result<Reminder> {
    let reminder = api.create(request).await?;
    created.push(reminder.id);
    expect_eq("created fields", &ReminderRequest::from(&reminder), request)?;
    Ok(reminder)
}

/// Read-modify-write like `remind update`, then checks the response reflects the change.
async fn update(
    api: &impl RemindersApi,
    current: &Reminder,
    change: impl FnOnce(&mut ReminderRequest),
) -> Result<Reminder> {
    let mut request = ReminderRequest::from(current);
    change(&mut request);
    let updated = api.update(current.id, &request).await?;
    expect_eq("updated fields", &ReminderRequest::from(&updated), &request)?;
    ensure!(
        updated.updated_at >= current.updated_at,
        "updatedAt went backwards for {}",
        current.id
    );
    Ok(updated)
}

async fn ids(api: &impl RemindersApi, query: ReminderQuery) -> Result<Vec<i64>> {
    Ok(api.list(&query).await?.iter().map(|r| r.id).collect())
}

fn request(
    title: &str,
    description: Option<&str>,
    due_at: Option<DateTime<Utc>>,
    completed: bool,
) -> ReminderRequest {
    ReminderRequest {
        title: title.to_string(),
        description: description.map(str::to_string),
        due_at,
        completed,
    }
}

fn utc(year: i32, month: u32, day: u32) -> DateTime<Utc> {
    Utc.with_ymd_and_hms(year, month, day, 9, 0, 0).unwrap()
}

fn expect_eq<T: PartialEq + Debug>(what: &str, actual: &T, expected: &T) -> Result<()> {
    ensure!(
        actual == expected,
        "{what}: expected {expected:?}, got {actual:?}"
    );
    Ok(())
}

fn expect_not_found<T: Debug>(what: &str, result: Result<T, ApiError>) -> Result<()> {
    match result {
        Err(ApiError::NotFound) => Ok(()),
        other => bail!("{what}: expected NotFound, got {other:?}"),
    }
}
