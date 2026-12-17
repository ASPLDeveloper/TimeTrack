# Testing the TimeTrack API with Postman

This guide walks through authenticating and calling the versioned API from Postman. Use a development or test database when trying requests that create, update, submit, approve, or delete data.

## 1. Configure JWT authentication

The API requires a private signing key of at least 32 bytes. From PowerShell, in the `TimeTrack` project directory, set it in .NET user secrets:

```powershell
Set-Location 'D:\Time Sheets\TimeTrack'
dotnet user-secrets init
dotnet user-secrets set "Authentication:Jwt:SigningKey" "<replace-with-a-private-random-secret-at-least-32-bytes>"
```

If user secrets are already initialized for the project, skip `dotnet user-secrets init`. Do not put the signing key in source control. Restart the app after setting it.

In Visual Studio, run the **TimeTrack.Web** launch profile. Its default API base URL is `http://localhost:5000`; use the listening URL shown in the Output window if it differs.

## 2. Create a Postman environment

Create an environment with these variables:

| Variable | Initial value |
|---|---|
| `baseUrl` | `http://localhost:5000` |
| `token` | Leave empty |

Select the environment before sending requests. The examples below use `{{baseUrl}}` and `{{token}}`.

## 3. Get a JWT access token

Create a request with:

- Method: `POST`
- URL: `{{baseUrl}}/api/v1/auth/token`
- Body: **raw** → **JSON**

```json
{
  "email": "your-account-email",
  "password": "your-account-password"
}
```

Use the current password for the account. The default development password applies only to demo accounts that were newly seeded with that default.

A successful response contains `accessToken`, `tokenType`, `expiresAtUtc`, and the account's role information. To save the token automatically, add this script in the request's **Post-response** tab:

```javascript
const body = pm.response.json();
pm.test("Token request succeeded", function () {
	pm.response.to.have.status(200);
	pm.expect(body.accessToken).to.be.a("string");
});
pm.environment.set("token", body.accessToken);
```

## 4. Authorize protected requests

For each protected request, open **Authorization**:

1. Select **Bearer Token** as the type.
2. Enter `{{token}}` as the token.

For example, send `GET {{baseUrl}}/api/v1/auth/me` to confirm the token works and see the authenticated user's roles. Tokens expire after 60 minutes by default; request a new one when expired.

## 5. Try the API

### Employee timesheets

Use an account with the **Employee** role. First retrieve the week's timesheet:

```http
GET {{baseUrl}}/api/v1/timesheets?weekStart=2026-12-07
```

Dates are ISO formatted (`YYYY-MM-DD`); `weekStart` is normalized to Monday. To add an entry, first get an active project ID from `GET {{baseUrl}}/api/v1/projects`, then send:

```http
POST {{baseUrl}}/api/v1/timesheets/entries
Content-Type: application/json
```

```json
{
  "date": "2026-12-07",
  "isWeekOff": false,
  "projectId": 1,
  "category": "Development",
  "taskName": "Test the API",
  "description": "Added through Postman",
  "hours": 1.5
}
```

The response includes the timesheet and entry IDs. Use an entry ID to update or delete an entry:

```http
PUT {{baseUrl}}/api/v1/timesheets/entries/{entryId}
DELETE {{baseUrl}}/api/v1/timesheets/entries/{entryId}
```

The `PUT` request accepts the same JSON fields as `POST`. To submit the week:

```http
POST {{baseUrl}}/api/v1/timesheets/submit
Content-Type: application/json
```

```json
{
  "weekStart": "2026-12-07"
}
```

A week-off entry uses `"isWeekOff": true` and a Saturday or Sunday date; no project or work details are needed for that entry.

### Manager/Admin approvals

Use a **Manager** or **Admin** token. HR accounts do not have approval access:

```http
GET {{baseUrl}}/api/v1/approvals?weekStart=2026-12-07
GET {{baseUrl}}/api/v1/approvals/{timesheetId}
```

To approve a submitted timesheet:

```http
POST {{baseUrl}}/api/v1/approvals/{timesheetId}/review
Content-Type: application/json
```

```json
{
  "approve": true,
  "remarks": "Reviewed"
}
```

For rejection, set `approve` to `false` and include remarks.

### Admin/HR users and projects

Use an **Admin** or **HR** token for user management and project changes. Examples:

```http
GET {{baseUrl}}/api/v1/users
GET {{baseUrl}}/api/v1/projects?includeInactive=true
```

Create a project with `POST {{baseUrl}}/api/v1/projects` and body:

```json
{
  "name": "Postman test project"
}
```

Create a user with `POST {{baseUrl}}/api/v1/users` and body:

```json
{
  "fullName": "Postman Test User",
  "email": "postman.test@example.com",
  "designation": "Tester",
  "role": "Employee",
  "password": "ReplaceWithAUnique12!"
}
```

The password must also meet the app's Identity password policy. User and project status can be set with `PUT /api/v1/users/{id}/status` or `PUT /api/v1/projects/{id}/status`, using `{ "isActive": false }` (or `true`).

Delete with `DELETE /api/v1/users/{id}` or `DELETE /api/v1/projects/{id}`. Deletion returns a conflict if timesheet history or entries reference that record; deactivate it instead.

## Common responses

- `200` / `201` / `204`: request succeeded.
- `400`: invalid input or a business rule was not met.
- `401`: missing/expired/invalid token, or invalid login credentials.
- `403`: token is valid but its user does not have the required role.
- `404`: requested record was not found.
- `409`: deletion or creation conflicts with existing data.
- `503`: JWT signing key is not configured correctly.

API write requests use JSON and do not require a browser antiforgery token; they must still include a valid Bearer token and the required role.
