# fitness-app

A cross-platform fitness application hosted by the repository owner.

## Project direction

- .NET with ASP.NET Core Razor Pages
- Entity Framework Core with SQLite
- Docker deployment for Raspberry Pi OS, Debian, and Windows 11 development, with a recommended copyable `docker-compose.yaml`
- Tests with at least 80% code coverage

## Database

The application uses EF Core with SQLite. The schema stores muscle groups and exercises, reusable equipment types and specific equipment items, workout sessions, exercise history, and per-set metrics. Exercises belong to a focus group, have a 1-5 like rating, and can associate with one or more active inventory items. Their planned targets specify a set count and either reps or duration per set. Completion count and last-performed date are stored on each exercise and updated when a completion is recorded. Weight values always include a unit (`Kilograms` or `Pounds`), and set records can track reps, weight, or duration. Each exercise can store one optional local photo/video or YouTube video reference.

The Materials page lets users create named material types, then add individual unnamed items under those types. Items can include optional weight/unit or color details; duplicate variations can represent separate inventory items. Removing an item is a logical deletion, so existing workout history remains associated with the original item.

The Exercises page manages the exercise catalog, including planned targets, focus groups, individual active materials, ratings, stored completion summaries, and optional media. The Media column shows `Photo`, `Video`, or `None`. Exercise media can be a JPEG, PNG, WebP, MP4, or WebM file copied to local application storage, or a YouTube URL. Local uploads are limited to 100 MB. Each exercise has one media item; users can replace or remove it in the exercise editor. A future exercise detail page can use the exercise media URL/embed helpers, while media is not displayed on the catalog table.

The Workout page starts a workout by selecting general or focus muscle groups, optional material types, and a default of 6 exercises. General groups appear alphabetically, and each general group's focus groups appear alphabetically beneath it. Every general group receives a deterministic automatic color, reused for the general checkbox and all of its focus checkboxes to make a large list easier to scan. An "All" option at the end of the general groups selects every general and focus group; clearing it clears every group. General-group selection is synchronized with its focus groups. Between the muscle groups and exercise count, the Materials section lists active material types alphabetically with all types and an "All" option selected by default; clearing a material type excludes exercises requiring items of that type while always keeping exercises that require no materials eligible. The generator excludes exercises performed today and never selects the same exercise twice. It weights focus groups and exercises by completion count, recency, and exercise likeness, so rarely and long-unperformed exercises receive more weight. A focus group may appear more than once, and a small or underrepresented pool degrades to the available unique exercises.

The initial workout page also shows the current weighted probabilities using all active focus groups and eligible exercises. The focus-group table displays each normalized focus probability and expands to show exact exercise probabilities calculated as the focus probability multiplied by the exercise's normalized weight within that focus group. A compact Recommended workout table ranks the top three eligible focus groups with the least completed exercise volume, and the Top 6 exercises table ranks the highest exact probabilities from all available exercises. The tables use the same deleted-item and same-day eligibility rules as workout generation.

After generation, the summary can be regenerated or accepted. The active workout table tracks done exercises—with a "Mark all done" button below the last exercise checkbox to mark every exercise done at once, and a count field with an "Add to workout" button at the end of the table to append more eligible exercises matching the current workout's muscle group and material filters—and allows changes to materials, set count, repetitions or duration, and likeness. Details open the existing exercise description/media when available. Ending a workout saves only done exercises; it creates one workout session and historical exercise logs/sets/equipment links. Completion counters and last-performed dates advance once per completed exercise. Material and likeness edits are applied to the catalog for future sessions, but the completed workout keeps the original likeness and material snapshot. Exercise name, focus group, and material display/load details are also snapshotted for history, so later catalog edits do not rewrite older records. The History page shows completed sessions newest first, with ordered exercise logs and summaries of matching set metrics. Set/repetition/duration edits are saved as the actual completed set values and become future planning targets.

Active workout state is retained for 12 hours of browser-session inactivity by default, preventing long workouts from expiring after the standard 20-minute ASP.NET session timeout. Override `Session__IdleTimeoutMinutes` in the environment to choose a value from 1 minute to 7 days. Expired or cleared active workouts now show a status explaining that the workout is no longer available instead of silently redirecting.

The `Restart workout` button is available at every workout stage. It discards the setup draft or active workout and returns to the initial page without saving a workout session or counting completed exercises. Navigation to another page and back preserves the current workout stage. Closing and reopening the browser starts a new session and resets the workout.

The Statistics page is a read-only dashboard built from completed workout sessions and their historical exercise logs. It shows total workouts, exercise completions, unique exercises, active training days, most/least performed active exercises, monthly workout activity, the top exercise names, focus-group distribution, and the five newest workouts. Rankings and focus-group summaries use the snapshot names saved in history, so later exercise renames or soft deletions do not rewrite earlier statistics.

The Settings page manages general muscle groups and focus groups. Each focus group belongs to one general group, and exercises are associated only with focus groups. Removing a focus group is logical so existing exercises and workout history retain that association; creating a focus group with the same name restores the existing record and its original general-group association. A general group can be deleted only after its focus groups are removed.

The default connection string creates `fitness.db` in the application's working directory. Override it per environment with `ConnectionStrings__FitnessDatabase`; for example, set it to `Data Source=/data/fitness.db` when `/data` is a persistent mounted volume in a Linux deployment. On startup, the app automatically applies pending EF Core migrations before serving requests. The configured database must be writable; startup fails if a migration cannot be applied.

## Docker deployment

Install Docker Desktop on Windows 11 and use its Linux-container configuration. The repository includes `Dockerfile` and `docker-compose.yaml` for building and running the app directly from the repository:

```sh
docker compose up --build
```

Open [http://localhost:8080](http://localhost:8080). Compose mounts a named volume at `/data`, and the app stores its SQLite database at `/data/fitness.db`. The volume survives container rebuilds and `docker compose down`; `docker compose down --volumes` removes it and permanently deletes the database.

Compose also stores exercise media at `/data/media`, so local photos and videos persist across container replacement. The storage root and 100 MB upload limit are configurable with `ExerciseMediaStorage__RootPath` and `ExerciseMediaStorage__MaxUploadBytes`.

Compose keeps active browser workout state for 720 minutes (12 hours) by default. Override `Session__IdleTimeoutMinutes` if a different idle timeout is needed.

### Build in the repository, run from another folder

To keep deployment files and container data outside the repository, build a tagged image from the repository first. Run this command from the repository root whenever you want to build or update the app image:

```powershell
docker build -t fitness-app:local .
```

In your separate containers directory, create a `fitness-app` folder and save the following as `docker-compose.yaml` in that folder:

```yaml
services:
  app:
    image: fitness-app:local
    ports:
      - "8080:8080"
    environment:
      ASPNETCORE_HTTP_PORTS: "8080"
      ConnectionStrings__FitnessDatabase: "Data Source=/data/fitness.db"
      ExerciseMediaStorage__RootPath: "/data/media"
      ExerciseMediaStorage__MaxUploadBytes: "104857600"
      Session__IdleTimeoutMinutes: "720"
    volumes:
      - fitness-data:/data
    restart: unless-stopped

volumes:
  fitness-data:
    name: fitness-data
```

Run the app from that external folder:

```powershell
docker compose up -d
```

The image is stored in Docker Desktop's local image store under the `fitness-app:local` tag. The external Compose file uses that image and a named `fitness-data` volume for `/data/fitness.db`; this database is separate from the repository database and persists when the container is replaced. The image tag must match in both the build command and Compose file.

When you add features or otherwise change the app, rebuild the image from the repository, then recreate the external Compose service so it uses the newly built image:

```powershell
# From the repository root
docker build -t fitness-app:local .

# From the external containers\fitness-app folder
docker compose up -d --force-recreate
```

`docker compose restart` only restarts the existing container and does not replace it with a newly built image. `docker compose down` stops and removes the container without deleting the named database volume. Do not use `docker compose down --volumes` if you want to keep the Docker database.

To follow logs or stop the external deployment, run these from its folder:

```powershell
docker compose logs --follow
docker compose down
```

To back up the SQLite file consistently, stop the app, copy the file from its container to the current directory, then start the app again:

```powershell
docker compose stop app
docker compose cp app:/data/fitness.db fitness-backup.db
docker compose start app
```

Move `fitness-backup.db` to a safe location outside the repository. No application secrets or machine-specific host paths are needed for this Compose setup.

Install the EF command-line tool if needed to manage migrations:

```sh
dotnet tool install --global dotnet-ef --version 11.0.0
```

For later model changes, create a migration with `dotnet ef migrations add <MigrationName>`. Pending migrations are applied automatically at app startup; to apply them manually, run `dotnet ef database update`.

Run the schema tests with coverage for the database context and domain model using `dotnet test FitnessApp.Tests/FitnessApp.Tests.csproj --settings FitnessApp.Tests/coverlet.runsettings --collect:"XPlat Code Coverage"`.

## Contributing and agent workflow

Implementation work for repository issues is tracked in GitHub. Before code changes begin, keep a local plan at `issues/Issue-<number>-<very-short-title>/plan.md`. The entire `issues/` directory is gitignored, so these plans are not committed.

Agent and repository guidance is maintained in `.github/copilot-instructions.md`. That guidance covers clarification, planning, implementation choices, testing, branching, merging, Docker support, documentation, and issue tracking.