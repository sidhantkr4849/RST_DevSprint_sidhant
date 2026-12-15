# Local setup (partly unverified)

Prerequisites: .NET SDK 10.0.16 or later in the 10.0 line, Node.js 20+ with npm, and PostgreSQL 16+.

1. Create a PostgreSQL database named `examsphere` and a least-privileged local user with access to it.
2. Configure secrets in the backend process environment. For PowerShell:

   ```powershell
   $env:ConnectionStrings__DefaultConnection = "Host=localhost;Port=5432;Database=examsphere;Username=examsphere;Password=YOUR_LOCAL_PASSWORD"
   $env:Jwt__SigningKey = [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
   $env:Bootstrap__AdminEmail = "admin@example.test"
   $env:Bootstrap__AdminPassword = "Use-A-Unique-Long-Local-Password!"
   $env:Frontend__Origin = "http://localhost:5173"
   ```

   Never use the example values as production secrets. The bootstrapped admin is created only when both Bootstrap variables are supplied.
3. Apply the checked-in EF migration. A design-time factory uses `ConnectionStrings__DefaultConnection` when set; otherwise EF migration generation uses a placeholder local connection. Set the real local connection string in the current shell before `database update`:

   ```powershell
   dotnet tool install --global dotnet-ef --version 10.0.16
   dotnet ef database update --project backend/ExamSphere.Api.csproj --startup-project backend/ExamSphere.Api.csproj
   ```

   The initial migration is checked in. Database application is unverified because no PostgreSQL connection was configured in this workspace.
4. Start API: `dotnet run --project backend/ExamSphere.Api.csproj`. The checked-in launch profile uses `https://localhost:7138` (HTTP `5050`); browse `https://localhost:7138/swagger` and `GET /health`.
5. Set `VITE_API_BASE_URL=https://localhost:7138` in `frontend/.env`, then from `frontend/` run `npm ci` and `npm run dev`.
6. Authenticate at `POST /api/auth/login`, then use its bearer token with protected routes. The sample Postman collection is `postman/ExamSphere.postman_collection.json`.

The frontend build and initial migration generation were verified. Applying the migration to PostgreSQL, live database behavior, and a full browser login flow have not been verified yet.

Troubleshooting: `Jwt:SigningKey` must contain at least 32 UTF-8 bytes; `DefaultConnection` must point to PostgreSQL; trust the local HTTPS development certificate with `dotnet dev-certs https --trust`; verify `Frontend:Origin` exactly matches the browser origin; migrations must be applied before database-backed requests.
