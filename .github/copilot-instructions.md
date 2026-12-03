# Repository instructions

## Before implementation

- Read the relevant GitHub issue and inspect the existing code and documentation first. If not available integration to github, use the gh cli tool to get issue details and comments.
- Ask clarifying questions before starting work when requirements, acceptance criteria, architecture, or expected behavior are ambiguous.
- Before implementation, create or update `issues/Issue-<number>-<very-short-title>/plan.md` for the issue. Use a concise, descriptive title in the folder name. Include the goal, scope, decisions, implementation steps, risks, and validation criteria. The `issues/` directory is gitignored, so plans are local working documents and must not be committed.
- After creating or updating the plan, present it to the user and stop. Do not begin implementation or make code changes until the user has reviewed and explicitly approved the plan. If the user requests changes, revise the plan and wait for approval again.
- Explain significant coding and architectural decisions as the work proceeds so the implementation is understandable.

## Technology

- Build the web application with .NET and Razor Pages.
- Use ASP.NET Core Razor Pages patterns rather than mixing an SPA framework into the frontend.
- Use Entity Framework Core with SQLite for persistence.
- Keep application configuration environment-aware and avoid committing secrets or machine-specific paths.
- Keep deployment artifacts compatible with Linux (Raspberry Pi OS and Debian) and Windows 11 development environments.
- Package the application for Docker and provide a recommended, ready-to-copy `docker-compose.yaml` so repository users can run it with minimal setup.
- Configure the Compose example to persist the database and other writable data paths with mounted storage, and document required environment variables and setup steps without including secrets.

## Quality and testing

- Follow standard .NET conventions, keep classes and methods focused, and prefer clear code over clever code.
- Keep dependencies minimal and justified.
- Add or update focused tests for behavior changes and regressions.
- Maintain at least 80% line coverage for test runs; when coverage rules are configured, do not weaken or bypass them.
- Run the smallest relevant test set while developing, then run the complete applicable suite before completing work.
- Treat warnings and failing tests as issues to resolve, not as acceptable defaults.

## Git and GitHub workflow

- Work each issue on `feature/<issue>-<2-3-word-description>` or `fix/<issue>-<2-3-word-description>` (for example, `feature/4-exercise-database`). Use a short, descriptive kebab-case suffix after the issue number.
- Before merging, finish and validate the work on the feature branch.
- Merge the work into `dev`; never merge feature work directly into `main`.
- Keep `main` stable and leave manual promotion from `dev` to `main` to the repository owner.
- Reference the relevant GitHub issue in commits and pull requests.
- Use clear commit messages that describe the behavior changed.
- At the end of work on an issue, create `validation.md` in the same local `issues/Issue-<number>-<short-title>/` folder as `plan.md`. Include two sections:
  - **Agent-validated:** list checks the agent actually performed and passed, each as a checked Markdown checkbox (`[x]`). Do not claim checks that were not run or did not pass.
  - **Recommended user validation:** list relevant optional checks for the user, such as running the app and interacting with the changed functionality, each as an unchecked Markdown checkbox (`[ ]`).
- Close the issue and merge its work into `dev` only after the user indicates their optional validation is complete (including by checking off their recommended items) or directly orders the agent to close and merge. Creating `validation.md` or completing agent checks alone is not authorization to close or merge.

## Documentation

- Update README sections, configuration samples, comments, and setup instructions directly affected by a behavior or setup change.
- Document architecture choices that future maintainers need to understand.
- Keep Docker, environment, database migration, and local-development instructions accurate.
