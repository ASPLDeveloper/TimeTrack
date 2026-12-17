# TimeTrack - IT Timesheet Management

TimeTrack is an ASP.NET Core 8 MVC application using Razor views, Bootstrap, Entity Framework Core with SQL Server in Development and PostgreSQL outside Development, and ASP.NET Core Identity.

## Features
- Employee-specific timesheets with daily entries and weekly submission
- Manager/Admin approval flows with remarks on rejection
- Admin and HR user/project management, including setting user passwords; Manager/Admin approval flows
- Role-based access, validation, account lockout, and antiforgery protection

## REST API

The versioned API is available under `/api/v1` and uses JWT bearer tokens. Browser pages continue to use the existing cookie login.

Configure `Authentication:Jwt:SigningKey` as an environment variable named `Authentication__Jwt__SigningKey` or in local user secrets. Use a private random secret of at least 32 bytes; do not commit it. The issuer, audience, and access-token lifetime are configured in `appsettings.json`. Access tokens expire after 60 minutes by default, and deactivated accounts are rejected on API requests.

Obtain a token with `POST /api/v1/auth/token` and JSON `{ "email": "user@example.com", "password": "your-password" }`. Send the returned token on protected requests as `Authorization: Bearer <accessToken>`.

| Method | Endpoint | Access |
|---|---|---|
| `POST` | `/api/v1/auth/token` | Anonymous; obtain a JWT |
| `GET` | `/api/v1/auth/me` | Any authenticated user |
| `GET` | `/api/v1/timesheets?weekStart=YYYY-MM-DD` | Employee; own weekly timesheet |
| `POST` | `/api/v1/timesheets/entries` | Employee; add an entry or week off |
| `PUT` | `/api/v1/timesheets/entries/{id}` | Employee; update own entry |
| `DELETE` | `/api/v1/timesheets/entries/{id}` | Employee; delete own entry |
| `POST` | `/api/v1/timesheets/submit` | Employee; submit own week (`weekStart` in JSON) |
| `GET` | `/api/v1/approvals?weekStart=YYYY-MM-DD` | Manager/Admin |
| `GET` | `/api/v1/approvals/{timesheetId}` | Manager/Admin; view details |
| `POST` | `/api/v1/approvals/{timesheetId}/review` | Manager/Admin; JSON `approve` and optional `remarks` |
| `GET` | `/api/v1/projects` | Any authenticated user; active projects |
| `GET` | `/api/v1/projects?includeInactive=true` | Admin/HR |
| `POST` | `/api/v1/projects` | Admin/HR; create project |
| `PUT` | `/api/v1/projects/{id}/status` | Admin/HR; JSON `isActive` |
| `DELETE` | `/api/v1/projects/{id}` | Admin/HR; only if no time entry uses it |
| `GET` | `/api/v1/users` | Admin/HR |
| `POST` | `/api/v1/users` | Admin/HR; create user |
| `PUT` | `/api/v1/users/{id}/status` | Admin/HR; JSON `isActive` |
| `DELETE` | `/api/v1/users/{id}` | Admin/HR; only if no timesheet history exists |

API writes use JSON and return standard HTTP status codes with problem details for errors. Role and business validation follows the existing application rules. For step-by-step Postman setup and request examples, see [API-POSTMAN.md](API-POSTMAN.md).

## Run locally

Requirements: .NET 8 SDK and SQL Server LocalDB. Visual Studio's **TimeTrack.Web** launch profile opens the browser and runs the app in Development. From a terminal, run:

```powershell
Get-Content ..\.env | Where-Object { $_ -match '^\s*[^#]' } | ForEach-Object {
    $name, $value = $_ -split '=', 2
    Set-Item "Env:$name" $value
}
dotnet restore
dotnet run --project .\TimeTrack.Web.csproj
```

The repository-root `.env` is ignored by Git and contains this machine's Development settings. TimeTrack loads it only when the environment is explicitly set to Development; the PowerShell commands above can also import values into the current terminal session. Open `http://localhost:5000` if a browser does not open automatically. In Development, the app applies migrations and creates demo accounts/projects on first start.
`Seed:DefaultPassword` from `.env` is used for newly created development accounts; migrating the legacy Admin and Manager accounts to the addresses below resets their passwords once. Existing accounts already using the new addresses keep their current passwords. On Development startup, remaining `@test.com` accounts and their owned timesheets are removed; reviewer references on other users' timesheets are cleared.

| Email | Role |
|---|---|
| umesh@atisunya.co | Admin |
| atul@atisunya.co | Manager |
| hr@atisunya.co | HR |

## Weekly timesheet reminder email

The app sends a plain-text reminder on the configured day and time in the server's local time zone to active, email-confirmed users who can submit timesheets (Employee, Intern, HR, Function Consultant, Technical Consultant, or Senior Engineer). The default schedule is Friday at 11:30 AM. The web application must be running at the scheduled time, and this in-process scheduler is intended for a single running app instance.

Configure the schedule in `appsettings.json` or with environment variables:

| Setting | Environment variable | Default | Example |
|---|---|---|---|
| Enabled | `WeeklyTimesheetReminder__Enabled` | `true` | `false` |
| Day | `WeeklyTimesheetReminder__DayOfWeek` | `Friday` | `Monday` |
| Local time (24-hour) | `WeeklyTimesheetReminder__TimeOfDay` | `11:30` | `16:45` |

Invalid day or time values stop the reminder worker and are reported in the application logs. Restart the app after changing these settings.

Configure SMTP using environment variables or local user secrets. The sender address and SMTP login may be the administrator's email, but the password must be the SMTP password or provider app password—not the admin's TimeTrack login password. Do not commit real credentials. In Development, set the SMTP password from the `TimeTrack` project directory with:

```powershell
dotnet user-secrets set "Email:SmtpPassword" "<rotated SMTP/app password>" --project .\TimeTrack.Web.csproj
```

| Setting | Environment variable | Example |
|---|---|---|
| SMTP server | `Email__SmtpHost` | `smtp.example.com` |
| SMTP port | `Email__SmtpPort` | `587` |
| SMTP username (admin email/login) | `Email__SmtpUsername` | `admin@example.com` |
| SMTP password/app password | `Email__SmtpPassword` | Your SMTP app password |
| Sender email address | `Email__FromAddress` | `admin@example.com` |
| Sender name (optional) | `Email__FromName` | `TimeTrack` |
| SSL/TLS (optional, defaults to true) | `Email__EnableSsl` | `true` |

The reminder email's From address is always `Email:FromAddress`; the configured SMTP account must be authorized to send from it. These SMTP settings are also used to send password-recovery OTPs. 
All SMTP settings, including username and password, must be present for email delivery. 
Set them in local user secrets or the hosting environment and restart the app. If settings are missing or a send fails, errors are reported in the application logs. 
If the app is stopped at the scheduled time, it will wait until the next scheduled weekly run.

## Docker deployment

The root-level `Dockerfile` builds a Linux image using the .NET 8 runtime. It listens on Render's `PORT` environment variable and defaults to container port `8080` for Docker Compose; terminate HTTPS at your hosting platform or reverse proxy. Production uses PostgreSQL; provide a reachable PostgreSQL database (the image does not include a database server).

Build from the repository root:

```powershell
docker build -t timetrack:latest .
```

For Docker Compose, copy `.env.example` to `.env.docker`, replace every sample value, then run `docker compose --env-file .env.docker up --build -d`. This keeps your native Development `.env` separate. The configuration names match those used by the app and Render; `TIMETRACK_HTTP_PORT` only controls the host port in Compose. For Render or another platform, set the same application variables directly as secrets/configuration. Never commit local env files or use sample values in production.

### Container environment variables

| Purpose | Environment variable | Required |
|---|---|---|
| PostgreSQL connection string | `ConnectionStrings__DefaultConnection` | Yes in Production |
| Stable JWT signing key (at least 32 bytes) | `Authentication__Jwt__SigningKey` | Yes outside Development |
| First production admin email | `Seed__AdminEmail` | Only until an active admin exists |
| First production admin password (12+ characters) | `Seed__AdminPassword` | Only until an active admin exists |
| SMTP server, port, username, password, sender address | `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `Email__FromAddress` | Only for email delivery |
| SMTP sender name and TLS | `Email__FromName`, `Email__EnableSsl` | Optional (defaults to `TimeTrack` and `true`) |
| Weekly reminder schedule | `WeeklyTimesheetReminder__Enabled`, `WeeklyTimesheetReminder__DayOfWeek`, `WeeklyTimesheetReminder__TimeOfDay` | Optional (defaults to enabled, Friday, 11:30 server-local time) |

Development uses the existing SQL Server LocalDB connection from `appsettings.json`; non-Development environments use PostgreSQL. These databases are separate: existing Development data is not copied to Production. Set `ConnectionStrings__DefaultConnection` to an Npgsql connection string in Production, for example `Host=db.example.com;Port=5432;Database=timetrack;Username=timetrack;Password=<secret>;SSL Mode=Require`. Generate a private random JWT key of at least 32 bytes and keep it stable across restarts and replicas. SMTP settings are also required for password-recovery OTPs. If SMTP is not configured, disable reminders with `WeeklyTimesheetReminder__Enabled=false`.

### Production deployment

- Apply the PostgreSQL EF Core migrations as a deployment step before starting the app. Production startup checks for pending PostgreSQL migrations and refuses to start if any remain. Set `ConnectionStrings__DefaultConnection` in the deployment environment and run `dotnet ef database update --project .\\TimeTrack\\TimeTrack.Web.csproj --context PostgreSqlApplicationDbContext` from the repository root.
- On the first production start, set `Seed__AdminEmail` and `Seed__AdminPassword` as deployment secrets to create the initial administrator. Remove the bootstrap secrets after an active admin exists.
- Demo users and sample projects are created only in Development. If reusing a database that contains demo users, remove them before production startup.
- Serve the app over HTTPS. Production authentication cookies are marked secure, and HSTS is enabled outside Development.

The SMTP credentials previously stored in `appsettings.json` have been removed. Rotate that credential before deployment if it was real or has been used elsewhere.
