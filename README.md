# ExamSphere

ExamSphere is a role-aware online examination platform foundation for students, examiners, and administrators. This repository was empty when work began, so the current state is a greenfield first increment, not a completed platform.

## Problem and solution

Online assessments need trustworthy identity, controlled access, reliable persistence, and an experience students can use under time pressure. ExamSphere establishes a .NET 10, PostgreSQL, and React foundation with Identity-backed login, JWT access tokens, role-protected account management, subject/question bank APIs, and an accessible responsive client shell.

## Current implemented features

- .NET 10 ASP.NET Core Web API with controllers, OpenAPI/Swagger UI, JWT validation, CORS allowlist, health endpoint, and built-in DI.
- ASP.NET Identity password hashing, unique emails, password complexity, failed-login lockout, active-account check, and three seeded roles.
- Administrator user creation/list/read/update/deactivation/reactivation and password reset endpoints; no credential hashes are returned.
- Subject create/list/update/delete with creator checks and integrity protection.
- Staff question bank list/read/create/update/delete, four distinct options, difficulty, marks, safe integrity restrictions, and correct answer hidden from student APIs.
- EF Core/Npgsql model for subjects, questions, exams, assignments, attempts, answers, results, and monitoring events.
- Exam creation and publication with schedule, question, subject, mark, and student assignment validation.
- Student attempt start/resume, server-calculated deadline, saved answers, manual submit, automatic expiry finalization, server-side MCQ evaluation, and result publication gating.
- Best-effort browser activity recording with owner checks; events are review signals.
- React/Vite sign-in, student exam workflow with answer recovery/autosave states, exam timer based on server time, results view, and real API-backed overview.

## Roles

| Role | Current API permissions |
|---|---|
| ADMINISTRATOR | User management, subjects, and question bank |
| EXAMINER | Create subjects and questions; update subjects they created |
| STUDENT | Own assigned exams and attempts, save/resume answers, submit, record own monitoring signals, view published own results |

## Technology and layout

- Backend: C#, ASP.NET Core 10, EF Core 10, PostgreSQL/Npgsql, ASP.NET Identity, JWT.
- Frontend: React 19, JavaScript, Vite.
- API: Swagger/OpenAPI; Postman collection under `postman/`.

```text
frontend/       React application
backend/        ASP.NET Core project, Controllers, Services, Models, Data, Migrations
docs/           API, ER model, architecture, and setup notes
postman/        Safe sample API collection and environment
.github/        GitHub Actions CI
```

## Run locally

Prerequisites: .NET 10 SDK, Node.js 20+ / npm, PostgreSQL 16+. Detailed instructions and environment examples are in [docs/HOW-TO-RUN.md](docs/HOW-TO-RUN.md). Backend secrets must be provided through server-side environment variables. No real credentials belong in this repository.

```powershell
dotnet restore backend/ExamSphere.Api.csproj
dotnet build backend/ExamSphere.Api.csproj
dotnet run --project backend/ExamSphere.Api.csproj
cd frontend
npm ci
npm run dev
```

Swagger: `https://localhost:7138/swagger` in Development. API contracts currently implemented are listed in [docs/API-DOCUMENTATION.md](docs/API-DOCUMENTATION.md). The model diagram is in [docs/ER-DIAGRAM.md](docs/ER-DIAGRAM.md), and design notes are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Authentication

`POST /api/auth/login` returns a signed short-lived bearer JWT. Send it as `Authorization: Bearer <token>`. Role checks are performed by ASP.NET authorization on the server. Configure the signing key with `Jwt__SigningKey` (32+ bytes), issuer, and audience. Configure a bootstrap administrator with `Bootstrap__AdminEmail` and `Bootstrap__AdminPassword`; bootstrap is opt-in and the password is validated by Identity.

## Data model

The EF model covers identity, subjects, questions, examination plans/assignments, attempts, saved answers, results, and monitoring events. See [the ER diagram](docs/ER-DIAGRAM.md). An `InitialCreate` EF migration is checked in and generated successfully. It has not yet been applied to a live PostgreSQL database.

## Postman

Import `postman/ExamSphere.postman_collection.json` and `postman/ExamSphere.local.postman_environment.json`. Set local admin/student credentials and IDs. The collection covers health, login/profile, users, subjects, questions, and a basic create/publish/start/save/monitor/submit sequence. Deadline boundary and negative ownership scenarios still need fuller assertions.

## Screenshots

No screenshot is included yet. After running the frontend, capture the actual sign-in and workspace screens and add image files under `docs/screenshots/`; do not add mock product screens.

## Build and testing status

- Backend build: verified successfully after dependency security updates.
- Frontend build: verified with Vite.
- Automated tests: 2 JWT token service unit tests pass; broader authorization, schedule, PostgreSQL integration, and browser workflow tests remain outstanding.
- Initial EF migration generated; PostgreSQL application/integration: not verified.
- CI: workflow configured for backend tests/build and frontend production build.

## GitHub

This workspace has no configured GitHub remote or authenticated GitHub CLI session. Public repository creation as `RST_DevSprint_SidhantKumar` and collaborator invitation for `ricrbhopal` are not verified. Local Git history is being created in focused commits.

## Known limitations and next work

Exam editing/deletion, dashboards and analytics, frontend authoring for staff, extensive automated integration/security tests, PostgreSQL migration application, complete Postman scenarios, and end-to-end PostgreSQL/browser verification remain incomplete. Do not deploy before database migration and full verification.

## Future improvements

Finish administration and examiner workflows, generate and apply database migrations, broaden tests and Postman coverage, verify the full application against PostgreSQL, capture actual screenshots, and publish the repository after remote compliance checks.
