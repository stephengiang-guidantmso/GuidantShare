# Reference

## API reference

Base path `/api` (plus `/health`). JSON in and out. Errors are `{ "error": "message" }` and sometimes a `code`.

**Auth:** a cookie session (`sfw.auth`). Signed out gives `401`; a signed-in non-superadmin calling an admin route gives `403`.

**CSRF:** every non-GET call to `/api/...` must send the header `X-CSRF-TOKEN` with the value from `GET /api/auth/csrf`. Missing or wrong gives `400 Invalid CSRF token`. Fetch a fresh token after signing in or out.

**Rate limits:** auth routes 20 per minute per client address; uploads 120 and FileSync proxy calls 600 per minute per user. Over the limit gives `429`.

Legend: 🌐 public, 🔑 any signed-in user, 👑 superadmin.

### Health

| | Route | Returns |
|---|---|---|
| 🌐 | `GET /health` | `{ status, email, emailMode, fileSync, sharefile }` where `sharefile` is `connected`, `disconnected` or `not_configured`, and `fileSync` is `ok` or `unreachable` |

### Authentication

| | Route | Body / query | Notes |
|---|---|---|---|
| 🌐 | `GET /api/auth/csrf` | | `{ token }` |
| 🌐 | `POST /api/auth/login` | `{ email, password }` | Step 1. Same `401` message for unknown user and wrong password. 5 failures lock the account for 15 minutes. With two-step on (always outside development) it signs no one in: returns `{ step: "code", pendingToken, method, methods, email }` (`method` is the default, `authenticator` or `email`; someone without an app is emailed a code at once). With it off (development) it returns `{ id, email, role, twoFactor, twoFactorRequired }` |
| 🌐 | `POST /api/auth/2fa/verify` | `{ pendingToken, method, code, remember }` | Step 2. With `remember: true` it also sets the `sfw.trusted` cookie (14 days): that browser then signs in with the password alone while the account's security stamp is unchanged. Signs in and returns `{ id, email, role, twoFactor, twoFactorRequired }`. A wrong code counts toward the same 5-failure lockout; `401` with `code: "expired"` when the token is older than 5 minutes |
| 🌐 | `POST /api/auth/2fa/email-code` | `{ pendingToken }` | "Try another way": emails a 6-digit code (`{ ok, sent }`; `sent` is false within 30 seconds of the last one). `400` when emailed codes are turned off for someone who has an app |
| 🔑 | `POST /api/auth/sign-out-everywhere` | | Ends every session of this account and forgets every remembered device |
| 🔑 | `POST /api/auth/2fa/setup` | `{ password }` | Starts (or restarts) the authenticator setup: needs the password again, switches the old app off, returns `{ key, uri }` for the QR code |
| 🔑 | `POST /api/auth/2fa/confirm` | `{ code }` | Checks the first code from the app and turns it on |
| 🌐 | `POST /api/auth/logout` | | |
| 🔑 | `GET /api/auth/me` | | `{ id, email, role, twoFactor, twoFactorRequired }`; `401` if inactive |
| 🌐 | `GET /api/auth/invite-info?token=` | | `{ email }` or `404` |
| 🌐 | `POST /api/auth/accept-invite` | `{ token, password }` | Single use. Password rules apply |
| 🌐 | `POST /api/auth/forgot-password` | `{ email }` | Always `200`. For an active account it files a password reset request and emails the SuperAdmins who have notifications on (once per waiting request); nothing is sent to the person |
| 🌐 | `POST /api/auth/reset-password` | `{ email, token, password }` | |

### Users and invites (👑)

Until a person has set up their authenticator app, every call outside `/api/auth/*` answers `403` with `{ code: "two_factor_setup_required" }`, for administrators too.

| Route | Body | Notes |
|---|---|---|
| `GET /api/users` | | `{ users: [...], invites: [...] }` (pending invites only) |
| `PATCH /api/users/{id}` | `{ isActive?, role?, notify? }` | Role is `User` or `SuperAdmin`. You cannot deactivate or demote yourself. `notify` is the "Email alerts" checkbox: whether this SuperAdmin is emailed when someone needs attention (on by default) |
| `DELETE /api/users/{id}` | | Removes the account (not yourself). Their upload history is kept |
| `POST /api/users/{id}/password` | `{ password }` | The admin sets a new password (normal password rules); the user is signed out everywhere |
| `POST /api/users/{id}/reset-password` | | `{ ok, error, resetLink }` (emails a reset link; closes their open password request when the email was sent) |
| `POST /api/users/{id}/reset-two-factor` | | Removes their authenticator app and signs them out; they sign in with an emailed code and set it up again |
| `GET /api/password-requests` | | Open requests: `[ { id, userId, email, requestedUtc, lastRequestedUtc, count } ]` |
| `POST /api/password-requests/{id}/dismiss` | | Closes a request without doing anything |
| `GET /api/audit` | | Latest 100 downloads and 100 sign-in events |
| `POST /api/invites` | `{ email, role, emailOnly?, noEmail? }` | `emailOnly: true` hides the link in the response. `noEmail: true` with `emailOnly: false` creates the invite without sending and returns `inviteLink` |
| `POST /api/invites/{id}/resend` | | New token, one per minute, up to 20 attempts |
| `POST /api/invites/{id}/revoke` | | |

Invite response: `{ id, email, emailStatus, emailError, inviteLink }`.

### ShareFile connection (👑)

| Route | Body | Notes |
|---|---|---|
| `GET /api/sharefile/status` | | `{ configured, connected, subdomain, connectedBy, connectedUtc, error, redirectUri, clientId }` |
| `POST /api/sharefile/settings` | `{ clientId, clientSecret? }` | Blank secret keeps the saved one. The subdomain (`ShareFile:Subdomain`) and the redirect address are set by the server; any `subdomain` or `redirectUri` sent is ignored |
| `POST /api/sharefile/connect` | | `{ url }` to open in a new tab |
| `GET /api/sharefile/callback` | `?code&state` | Where ShareFile sends the browser after approval (this site's own redirect address) |
| `POST /api/sharefile/exchange` | `{ code }` | Accepts the bare code or the full address containing `code=` |
| `POST /api/sharefile/disconnect` | | |

### FileSync proxy (👑)

`GET|POST|PUT|DELETE /api/filesync/{path}` forwards a call to FileSync's private API (`/api/{path}`) and returns its answer unchanged (status, JSON, CSV downloads). Only the calls the FileSync screens need are allowed (`workflows`, `workflows/{id}/run|toggle|cancel|verify|browse`, `verifications/...`, `sftp/verify`, `runs`, `transfers...`, `logs`, `catalog`, `portal-code`, `health`). Anything else, including `credentials`, `debug` and `swagger`, gets `403` and is never forwarded. CSRF applies to every non-GET call. Changes are recorded in `AdminAudits` (who, which call, result; never the request body). Rate limit: 600 per minute per user. If FileSync cannot be reached the answer is `502`.

### Plans, folders, files and uploads (🔑)

The plans and folders come from FileSync's enabled jobs (see [Plans and folders](admin-guide.md#plans-and-folders)). Plans are identified by a `key` (for example `clever-care`) and folders by a `key` that includes the direction (for example `upload-278`).

| Route | Notes |
|---|---|
| `GET /api/plans` | `{ stale, fetchedUtc, plans: [ { key, name, hasDownload, hasUpload } ] }`. `stale: true` means FileSync could not be reached and the last good list is shown. `?refresh=true` skips the cache (superadmins only) |
| `GET /api/plans/{planKey}` | `{ key, name, stale, folders: [ { key, label, direction, shareFilePath } ] }` or `404` |
| `GET /api/plans/{planKey}/folders/{folderKey}/files` | Query: `folder`, `search`, `page`, `pageSize` (1 to 100, default 25), `refresh` |
| `GET /api/plans/{planKey}/folders/{folderKey}/exists?name=&folder=` | `{ exists }` for a same-named file (case-insensitive) |
| `POST /api/plans/{planKey}/folders/{folderKey}/uploads` | Multipart form: `file`, optional `folder`, optional `overwrite=true`. Upload folders only |
| `GET /api/uploads/{id}` | Your own receipt (superadmins can read anyone's): `{ auditId, fileName, status, sharefileLink, error, createdUtc }` |

Files response:

```json
{
  "plan": "CAQH", "label": "CAQH", "direction": "Download", "stale": false,
  "total": 12, "page": 1, "pageSize": 25, "refreshedUtc": "...",
  "isRoot": true,
  "folderLink": "https://acme.sharefile.com/home/shared/fo...",
  "location": { "shareFilePath": "Shared Folders/SFTP Drop CAQH" },
  "folders": [ { "id": "fo...", "name": "2026" } ],
  "items": [ { "id": "fi...", "name": "roster.csv", "size": 2048, "modifiedUtc": "..." } ]
}
```

#### `GET /api/plans/{planKey}/folders/{folderKey}/files/{fileId}/download`

Streams one file (`application/octet-stream`, `Content-Disposition: attachment`). `fileId` must be listed in the folder; add `?folder=<id>` for a file in a subfolder. Works in download and upload folders. Errors are JSON: 404 the file is not in the folder, 503 `code: "disconnected"`, 502 ShareFile unreachable, 429 rate limit.

#### Status codes you may see

| Code | Meaning |
|---|---|
| 400 | Validation failure, CSRF failure, or a folder that is not part of the plan folder |
| 401 / 403 | Signed out / not a superadmin |
| 404 | Unknown or removed plan, folder or receipt |
| 409 | Upload name already exists (`code: "exists"`) |
| 429 | Rate limit |
| 502 | ShareFile (or, on the proxy, FileSync) could not be reached or failed |
| 503 | ShareFile disconnected (`code: "disconnected"`), or FileSync unreachable with no catalog loaded yet (`code: "filesync_unavailable"`) |

## Configuration

Settings come from, in increasing priority: `src/GuidantShare.Api/appsettings.json`, `appsettings.{Environment}.json`, `appsettings.Local.json` (gitignored, optional), environment variables, and command-line arguments. Environment variables use `__` for nesting, for example `Email__Mode=Graph`.

### Settings

| Setting | Default | Purpose |
|---|---|---|
| `Urls` | `http://localhost:5080` | Address(es) Kestrel listens on. Production: `http://127.0.0.1:5080` (set in `appsettings.Production.json`), so only the reverse proxy can reach it |
| `AllowedHosts` | `*` | Host header allow-list. Set to your hostname in production |
| `Upload:MaxBytes` | `524288000` (500 MB) | Upload size limit. The request body limit is this plus 1 MB |
| `Auth:TwoFactor` | `Required` | `Required`: everyone needs the second step. `Off` is for development only; the API refuses to start in any other environment with `Off` |
| `Auth:AllowEmailCode` | `true` | Lets people who have an authenticator app also choose an emailed code. Turn off once everyone has an app (people without one can always use the emailed code to get in and set it up) |
| `Auth:MaxSessionSeconds` | `43200` (12 hours) | A session ends this long after sign-in however busy it is (it also ends after 60 idle minutes) |
| `Download:MaxFilesPerDay` | `500` | Files one person can download per day (UTC); more answers `429` |
| `ShareFile:Subdomain` | `guidantmso` | The company's ShareFile account (the part before `.sharefile.com`). Not entered in Settings |
| `Upload:AllowedExtensions` | none | Optional comma-separated list (for example `csv,txt`) applied to every upload folder |
| `FileSync:BaseUrl` | `http://localhost:5000` | FileSync's private API. It must stay on this machine |
| `FileSync:ApiKey` | none | Must equal FileSync's `Api:Key`. Set it with an environment variable (`FileSync__ApiKey`), never in git |
| `FileSync:CacheSeconds` | `45` | How long the plan list is reused before FileSync is asked again |
| `ShareFile:Mode` | none | `Mock` = offline stand-in for ShareFile, for local development only (refused in Production) |
| `Data:Dir` | `./data` | Folder for the database, key and logs |
| `Data:KeyPath` | `{Data:Dir}/keys/master.key` | AES key that encrypts stored secrets |
| `Data:ConnectionString` | `Data Source={Data:Dir}/app.db` | SQLite connection |
| `Email:Mode` | `Log` | `Log` or `Graph` |
| `Email:PublicBaseUrl` | `http://localhost:5080` | Base of invite and reset links |
| `Email:TenantId`, `Email:ClientId`, `Email:ClientSecret`, `Email:Mailbox` | none | Microsoft Graph sending (mode `Graph`) |
| `Email:FromName` | `GuidantShare` | Display name |
| `Logging:*` | Information | Standard .NET logging; Serilog reads the same section |
| `ASPNETCORE_ENVIRONMENT` | `Production` unless set | `Development` relaxes the secure-cookie requirement and disables HSTS |

### Email modes

- **Log:** invite and reset emails are written to the log. Good for development and for installs where an admin shares links by hand.
- **Graph:** emails are sent with Microsoft Graph using an app registration (client credentials) that is allowed to send as `Email:Mailbox`. A startup check logs an error if the configuration is wrong, and `/health` reports `email: "misconfigured"`. Transient failures (throttling, 5xx) are retried up to three times with backoff; permanent failures (rejected message, mailbox not allowed to send) are recorded on the invite so an admin can see and resend.

### ShareFile settings are not in these files

The client ID, client secret and refresh token are set in the app (Settings; the subdomain is the `ShareFile:Subdomain` setting; the redirect address is always `<Email:PublicBaseUrl>/api/sharefile/callback`) and stored encrypted in the database. See [ShareFile integration](architecture.md#sharefile-integration).

### Fixed in code

| Behavior | Value | Where |
|---|---|---|
| Password rules | at least 12 characters, a small common-password blocklist, at least 5 distinct characters, must not contain the email name | `Program.cs`, `CommonPasswordValidator.cs` |
| Lockout | 5 failures, 15 minutes | `Program.cs` |
| Session | 60 minutes idle (sliding), 12 hours at most; checked against the account on every request | `Program.cs` |
| Invite lifetime | 72 hours | `InviteService.cs` |
| Folder listing cache | 30 seconds | `Endpoints.cs` |
| FileSync retry after a failure | 10 seconds | `FileSyncClient.cs` |
| Rate limits | auth 20/min per address; uploads 120/min and FileSync proxy 600/min per user | `Program.cs` |
| ShareFile HTTP timeout | 10 minutes | `ShareFileService.cs` |
| Default page size | 25 (1 to 100) | `Endpoints.cs` |

### Example `appsettings.Local.json`

```json
{
  "Urls": "http://localhost:5080",
  "AllowedHosts": "share.example.com",
  "Email": {
    "Mode": "Graph",
    "PublicBaseUrl": "https://share.example.com",
    "TenantId": "<tenant guid>",
    "ClientId": "<app guid>",
    "ClientSecret": "<set via environment variable instead>",
    "Mailbox": "noreply@example.com"
  },
  "Upload": { "MaxBytes": 524288000 }
}
```

Prefer environment variables for secrets such as `Email__ClientSecret` so they never sit in a file.
