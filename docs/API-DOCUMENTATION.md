# API documentation

Base URL for local development: `https://localhost:7138`. Swagger UI is available at `/swagger` in Development. All JSON endpoints use `Content-Type: application/json`. Error responses use ASP.NET Problem Details or a short `{ "error": "..." }` body.

## Authentication

`POST /api/auth/login` is anonymous. Request: `{ "email": "admin@example.test", "password": "..." }`. A success response contains `accessToken`, `expiresAtUtc`, `displayName`, and `roles`. Use `Authorization: Bearer <accessToken>` for protected endpoints. Invalid or inactive accounts receive the same `401` response. Identity lockout is configured after five failed password attempts, and the login route is rate limited to ten requests per minute per IP (`429` when exceeded). Each JWT request validates current account activation, security stamp, and current roles, which revokes sessions following deactivation, password reset, or role change.

`GET /api/auth/me` requires a valid, unexpired JWT. Returns the current account profile and role names. It never returns password hashes.

## Users — ADMINISTRATOR

| Method | Path | Purpose | Responses |
|---|---|---|---|
| POST | `/api/users` | Create a user and assign one of the three roles | 201, 400 validation, 401, 403, 409 duplicate email |
| GET | `/api/users?page=1&pageSize=20&role=STUDENT&search=` | Search and paginate user accounts | 200, 401, 403 |
| GET | `/api/users/{id}` | Read a user without credentials | 200, 401, 403, 404 |
| PATCH | `/api/users/{id}/active` | Set account active state; body is a JSON boolean | 204, 400 self-deactivation, 401, 403, 404 |
| PUT | `/api/users/{id}` | Update display name, email, and role | 200, 400, 401, 403, 404, 409 |
| POST | `/api/users/{id}/password-reset` | Set a new password using Identity's reset-token workflow | 204, 400 validation, 401, 403, 404 |

Create-user body: `{ "displayName":"Student One", "email":"student@example.test", "temporaryPassword":"Strong...", "role":"STUDENT" }`. Password must satisfy the configured ASP.NET Identity rules (12+ characters, upper/lowercase, digit, symbol). Only an administrator can create accounts or grant roles.

## Subjects

| Method | Path | Purpose | Access |
|---|---|---|---|
| GET | `/api/subjects?page=1&pageSize=20&search=` | Paged subject listing/search | Anonymous |
| POST | `/api/subjects` | Create `{ "name":"Algebra", "description":"..." }` | ADMINISTRATOR or EXAMINER |
| PUT | `/api/subjects/{id}` | Rename/update description | ADMINISTRATOR or creating EXAMINER |
| DELETE | `/api/subjects/{id}` | Delete only if not referenced by questions/examinations | ADMINISTRATOR |

Names are unique case-insensitively at the API layer. In-use subjects return `409` rather than breaking references.

## Questions

| Method | Path | Purpose | Access |
|---|---|---|---|
| GET | `/api/questions?page=1&pageSize=20&subjectId=&difficulty=&search=` | Search question bank; page size max 100 | ADMINISTRATOR or EXAMINER |
| GET | `/api/questions/{id}` | Get a question bank item | ADMINISTRATOR or EXAMINER |
| POST | `/api/questions` | Create a four-option MCQ | ADMINISTRATOR or EXAMINER |
| PUT | `/api/questions/{id}` | Update an unused question | ADMINISTRATOR or owning EXAMINER |
| DELETE | `/api/questions/{id}` | Delete an unused question | ADMINISTRATOR or owning EXAMINER |

Create body fields: `subjectId`, `text`, `optionA`, `optionB`, `optionC`, `optionD`, `correctOption` (1–4), `difficulty` (`Easy`, `Medium`, `Hard`), and positive `marks`. Options must be nonempty and distinct. Staff responses contain `correctOption`; examiners see only questions they created. Student attempt responses expose option text and saved selection without answer keys.

## Examinations and attempts

All endpoints below require JWT authentication.

| Method | Path | Purpose | Roles |
|---|---|---|---|
| GET | `/api/examinations` | List published assigned exams for students, owned exams for examiners, all exams for administrators | Any authenticated role |
| POST | `/api/examinations` | Create an exam with question IDs, assigned student IDs, UTC schedule, optional duration | ADMINISTRATOR, EXAMINER |
| PUT | `/api/examinations/{id}/publication` | Publish/unpublish by sending a JSON boolean | ADMINISTRATOR, owner EXAMINER |
| POST | `/api/examinations/{id}/attempts` | Start or resume an eligible assigned student attempt | STUDENT |
| GET | `/api/attempts/mine` | List current student's active attempts for recovery after refresh | STUDENT |
| GET | `/api/attempts/{id}` | Resume own attempt; response contains options and saved selections, never correct answers | Owning STUDENT |
| PUT | `/api/attempts/{id}/answers/{questionId}` | Save `{ "selectedOption": 1 }`; null clears answer | Owning STUDENT |
| POST | `/api/attempts/{id}/submit` | Finalize and evaluate once | Owning STUDENT |

Exam creation body includes `title`, `description`, `instructions`, `subjectId`, nonempty `questionIds`, `studentIds`, `passingMarks`, `startsAtUtc`, `endsAtUtc`, and optional `durationMinutes`. UTC start must precede end; duration is positive and cannot exceed the window; all questions must exist and share the selected subject; total marks are calculated from the bank; assignments must be active STUDENT accounts. Students can start only during the published schedule. Attempt deadline is the earlier of scheduled end or start time plus duration. Save/submit after the deadline is rejected/finalized server-side. Monitoring runs every five seconds and uses a conditional status update plus a unique result key to avoid repeated finalization.

## Results and monitoring

| Method | Path | Purpose | Roles |
|---|---|---|---|
| GET | `/api/results/me` | Read own results only after publication | STUDENT |
| GET | `/api/results/examinations/{id}` | List results for an owned exam | ADMINISTRATOR, owner EXAMINER |
| PUT | `/api/results/examinations/{id}/publication` | Publish/unpublish results; cannot publish while an attempt remains active | ADMINISTRATOR, owner EXAMINER |
| POST | `/api/attempts/{id}/monitoring` | Record allowed best-effort activity event with client sequence | Owning STUDENT with active attempt |
| GET | `/api/examinations/{id}/monitoring` | Review event signals for an owned exam | ADMINISTRATOR, owner EXAMINER |

Monitoring event body: `{ "eventType":"visibility_hidden", "sequence":1, "metadata":"optional short context" }`. Supported event types: `visibility_hidden`, `visibility_visible`, `window_blur`, `window_focus`, `fullscreen_exit`, `copy`, `paste`, `context_menu`. Timestamps are assigned by the server. These are review signals, not proof of misconduct.

## Not implemented yet

Examination editing/deletion, activity dashboard analytics, and question search totals are not implemented yet. The exam and attempt paths above are operational in code but require a generated/applied PostgreSQL migration before they can be run end to end. The documented health probe is `GET /health` (anonymous, 200).
