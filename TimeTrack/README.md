# TimeTrack - IT Timesheet Management

TimeTrack is an ASP.NET Core 8 MVC application using Razor views, Bootstrap, Entity Framework Core, SQL Server, and ASP.NET Core Identity.

## Features
- Employee-specific timesheets with daily entries and weekly submission
- Manager/Admin approval flows with remarks on rejection
- Admin user and project management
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
| `GET` | `/api/v1/projects?includeInactive=true` | Admin |
| `POST` | `/api/v1/projects` | Admin; create project |
| `PUT` | `/api/v1/projects/{id}/status` | Admin; JSON `isActive` |
| `DELETE` | `/api/v1/projects/{id}` | Admin; only if no time entry uses it |
| `GET` | `/api/v1/users` | Admin |
| `POST` | `/api/v1/users` | Admin; create user |
| `PUT` | `/api/v1/users/{id}/status` | Admin; JSON `isActive` |
| `DELETE` | `/api/v1/users/{id}` | Admin; only if no timesheet history exists |

API writes use JSON and return standard HTTP status codes with problem details for errors. Role and business validation follows the existing application rules. For step-by-step Postman setup and request examples, see [API-POSTMAN.md](API-POSTMAN.md).

## Run locally

Requirements: .NET 8 SDK and SQL Server LocalDB. Visual Studio's **TimeTrack.Web** launch profile opens the browser and runs the app in Development. From a terminal, run:

```powershell
dotnet restore
dotnet run --project .\TimeTrack.Web.csproj
```

Open `http://localhost:5000` if a browser does not open automatically. In Development, the app applies migrations and creates demo accounts/projects on first start. Configure `Seed:DefaultPassword` with local user secrets or a Development environment variable before starting the app. It is used for newly created development accounts; migrating the legacy Admin and Manager accounts to the addresses below resets their passwords once. Existing accounts already using the new addresses keep their current passwords. On Development startup, remaining `@test.com` accounts and their owned timesheets are removed; reviewer references on other users' timesheets are cleared.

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

## Production deployment

- Use a managed SQL Server database and provide its connection string through deployment secrets (`ConnectionStrings__DefaultConnection`). Do not put production credentials in `appsettings.json`.
- Apply EF Core migrations as a deployment step before starting the production app. Production startup checks for pending migrations and refuses to start if any remain.
- On the first production start, configure `Seed__AdminEmail` and `Seed__AdminPassword` as deployment secrets to create the initial administrator. Use a unique password with at least 12 characters. Remove the bootstrap secrets after an active admin exists.
- Demo users and sample projects are created only in Development. If reusing a database that contains demo users, remove them before production startup.
- Serve the app over HTTPS. Production authentication cookies are marked secure, and HSTS is enabled outside Development.

Install the .NET EF CLI matching the project's EF Core version if it is not already available, then apply migrations against the configured production database with `dotnet ef database update --project .\TimeTrack.Web.csproj` in your deployment pipeline.
