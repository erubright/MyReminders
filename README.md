# MyReminders

A small reminder service. A reminder has a title, optional notes, an optional due date
and a done flag. Reminders are stored in Postgres and can be managed from a web page,
from a command-line tool, or directly over NATS.

```mermaid
flowchart LR
    Browser --> App[MyRemindersApp]
    App -->|REST| Db[MyRemindersDb]
    CLI[remind CLI] <-->|NATS| NATS
    NATS <--> Db
    Db --> PG[(Postgres)]
```

The web page calls MyRemindersApp, which forwards to the MyRemindersDb REST API. The
`remind` CLI talks to the same service over NATS request/reply. Every change is also
published on `reminders.events.*`, which `remind watch` follows.

## What's in the repo

.NET:

- `MyRemindersDb` - the reminders service: REST API, NATS service and change events.
  Data access uses Entity Framework Core with the Npgsql provider. The model is
  scaffolded from the existing `reminders` table (database-first, `scaffold.sh`).
- `MyRemindersApp` - the web UI (static HTML and JavaScript) and the API behind it.
- `MyRemindersDb.Tests`, `MyRemindersApp.Tests` - unit tests. They run during the
  Docker build, and the build fails if any of them fail.

Rust:

- `MyRemindersCli` - the `remind` command-line client, over NATS.
- `MyRemindersE2e` - end-to-end tests. Runs the same create, update, get, list and
  delete scenario through the web API and over NATS.

Docker Compose also runs Postgres, NATS (with JetStream) and fluent-bit, which collects
container logs into `./logs`.

## Requirements

Docker, and a [Rust toolchain](https://rustup.rs) for the `remind` CLI.

Images are pulled from Docker Hub, which works without an account. If a build fails with
a pull rate limit error, `docker login` with a free account raises the limit.

## Build and test

```bash
./build.sh   # build the images (runs the unit tests)
./start.sh   # start Postgres, NATS and the services
./test.sh    # run the end-to-end tests
```

## Using it

The services need to be running first (`./start.sh`). Then open http://localhost:8080 to
add, edit, complete and delete reminders.

The `remind` CLI runs natively. Install it once with:

```bash
cargo install --path MyRemindersCli
```

It connects to `nats://localhost:4222` by default. Use `--server` or `NATS_URL` to point it
at another NATS server.

```bash
remind add "Buy groceries"
remind list
remind watch
```

`watch` prints every change as it happens. Leave it running, make some changes in the
web page, and they show up in the console. Press Ctrl+C to exit. `remind --help` lists
the other commands.

| Port | Service                       |
|------|-------------------------------|
| 8080 | MyRemindersApp (web UI)       |
| 8085 | MyRemindersDb (REST API)      |
| 4222 | NATS                          |
| 5432 | Postgres                      |

Both .NET services expose health checks at `/actuator/health`.

When you're done, `./stop.sh` stops everything and removes the volumes, so the data
goes with it.
