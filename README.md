# fitness-app

A cross-platform fitness application hosted by the repository owner.

## Project direction

- .NET with ASP.NET Core Razor Pages
- Entity Framework Core with SQLite
- Docker deployment for Raspberry Pi OS, Debian, and Windows 11 development, with a recommended copyable `docker-compose.yaml`
- Tests with at least 80% code coverage

## Database

The application uses EF Core with SQLite. The schema stores muscle groups and exercises, reusable equipment types and specific equipment items, workout sessions, exercise history, and per-set metrics. Exercises belong to a focus group, have a 1-5 like rating, and can associate with one or more active inventory items. Their planned targets specify a set count and either reps or duration per set. Completion count and last-performed date are stored on each exercise; they start at zero/empty and will be updated by a future logging feature when a completion is recorded. Weight values always include a unit (`Kilograms` or `Pounds`), and set records can track reps, weight, or duration.

The Materials page lets users create named material types, then add individual unnamed items under those types. Items can include optional weight/unit or color details; duplicate variations can represent separate inventory items. Removing an item is a logical deletion, so existing workout history remains associated with the original item.

The Exercises page manages the exercise catalog, including planned targets, focus groups, individual active materials, ratings, and stored completion summaries. Material choices show weight/unit or band color when available, and logically deleted inventory items are excluded. Removing an exercise is a logical deletion so future workout history can preserve its association.

The Settings page manages general muscle groups and focus groups. Each focus group belongs to one general group, and exercises are associated only with focus groups. Removing a focus group is logical so existing exercises and workout history retain that association; creating a focus group with the same name restores the existing record and its original general-group association. A general group can be deleted only after its focus groups are removed.

The default connection string creates `fitness.db` in the application's working directory. Override it per environment with `ConnectionStrings__FitnessDatabase`; for example, set it to `Data Source=/data/fitness.db` when `/data` is a persistent mounted volume in a Linux deployment. On startup, the app automatically applies pending EF Core migrations before serving requests. The configured database must be writable; startup fails if a migration cannot be applied.

Install the EF command-line tool if needed to manage migrations:

```sh
dotnet tool install --global dotnet-ef --version 11.0.0
```

For later model changes, create a migration with `dotnet ef migrations add <MigrationName>`. Pending migrations are applied automatically at app startup; to apply them manually, run `dotnet ef database update`.

Run the schema tests with coverage for the database context and domain model using `dotnet test FitnessApp.Tests/FitnessApp.Tests.csproj --settings FitnessApp.Tests/coverlet.runsettings --collect:"XPlat Code Coverage"`.

## Contributing and agent workflow

Implementation work for repository issues is tracked in GitHub. Before code changes begin, keep a local plan at `issues/Issue-<number>-<very-short-title>/plan.md`. The entire `issues/` directory is gitignored, so these plans are not committed.

Agent and repository guidance is maintained in `.github/copilot-instructions.md`. That guidance covers clarification, planning, implementation choices, testing, branching, merging, Docker support, documentation, and issue tracking.