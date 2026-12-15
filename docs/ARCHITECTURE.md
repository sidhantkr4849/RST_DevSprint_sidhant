# Architecture

ExamSphere is a single ASP.NET Core 10 Web API with a separately built React/Vite client and PostgreSQL through EF Core/Npgsql. Controllers validate HTTP contracts and authorization; services hold token/question application logic; `ExamSphereDbContext` owns persistence and relational constraints. ASP.NET Identity stores password hashes and roles. JWT claims carry identity and roles; protected routes use backend role policies.

```mermaid
flowchart LR
  Browser[React client] -->|HTTPS + JSON + Bearer JWT| API[ASP.NET Core Controllers]
  API --> Services[Application Services]
  Services --> Identity[ASP.NET Identity]
  Services --> EF[EF Core DbContext]
  Identity --> EF
  EF --> PG[(PostgreSQL)]
  API --> OpenAPI[Swagger UI in Development]
```

Current request path: browser login → Identity password verification/lockout → signed short-lived JWT → controller authorization → EF query/service → DTO response. Student question payloads omit `CorrectOption`; staff question-bank routes are protected and examiners see only questions they created. Exam creation validates schedules, question ownership, marks, and student assignments. Attempts are student-owned, answers persist through the API, evaluation runs server-side, and published results are visible to students. A background service scans expired attempts every five seconds; a conditional status update and unique result key make finalization idempotent. Monitoring ingestion checks active attempt ownership and is exposed to authorized exam managers.

## Decisions and current gaps

- Roles are `ADMINISTRATOR`, `EXAMINER`, and `STUDENT`, created on application startup.
- Administrator bootstrap is opt-in through server-side environment variables and only creates an account when configured and not already present.
- Every JWT request rechecks account activation, the Identity security stamp, and current role assignments, so deactivation, password reset, or role change revokes existing tokens immediately.
- PostgreSQL is the only configured database provider.
- CORS allows only the configured frontend origin.
- The checked-in `InitialCreate` migration and model snapshot were generated with EF Core. Applying the migration to PostgreSQL remains unverified because this workspace has no local database connection configured.
- Full examiner/admin analytics, account update/reset workflows, exam editing/deletion, and broad integration/security tests remain outstanding.
