# Admin guide

For superadmins. Only superadmins see **FileSync** and **Users**, and the ShareFile connection under **Settings** (everyone has Settings, which holds their own Security section).

### Users page

#### Inviting someone

1. Click *Invite*, enter the email and choose a role (*User* or *SuperAdmin*).
2. The app saves the invite first, then emails a link (valid **72 hours**, **single use**). If sending fails the invite still exists; the page shows the status and error and you can resend.
3. You can also copy the link and send it yourself. The link is only shown to you.
4. The person opens the link, picks a password, and can then sign in.

Invite rules: the email must be valid, not already a user, and not already have a pending invite (use *Resend* instead). *Resend* issues a fresh link, at most once a minute and up to 20 times per invite. *Revoke* cancels a pending invite.

#### Managing users

- **Role:** change between User and SuperAdmin.
- **Deactivate:** blocks sign-in, and the app treats the account as signed out from then on. Reactivate any time.
- **Change password:** you type a new password for the person (the usual password rules apply). They are signed out everywhere; tell them the new password yourself.
- **Password reset requests:** when someone uses *Forgot password*, nothing is emailed to them. They appear here (and a yellow banner on every admin page counts them), and the administrators with **Email alerts** ticked in the Users table (on by default for every superadmin; you can tick or untick it for any superadmin) get an email saying who is waiting. Press **Send reset link** (emails them a link and shows it to you) or **Change password**; either closes the request. **Dismiss** closes it without doing anything. Asking again while waiting only raises the count; it does not email anyone again.
- **Send reset link:** emails a reset link and also shows it to you.
- **Two-step column:** shows whether the person has set up an authenticator app or still signs in with emailed codes only.
- **Reset two-step:** for someone who lost their phone. It removes their authenticator app and signs them out; at their next sign-in they use an emailed code and set the app up again. If it is *you* who lost both your phone and your email, run `GuidantShare.Api.exe reset-two-factor --email you@guidantmso.com` on the server.
- **Recent activity** (bottom of the page): the latest 100 downloads (who, which plan and folder, which file) and the latest 100 sign-ins, including failed passwords and failed codes. Look at it now and then for failures, odd hours or unusual volumes. Each person can download at most `Download:MaxFilesPerDay` files a day.
- **Remove:** deletes the account. Their upload history is kept.
- You cannot deactivate, demote or remove yourself.

#### Roles

| Role | Can do |
|---|---|
| User | Browse plans, download, upload |
| SuperAdmin | Everything a user can, plus FileSync, Users and Settings |

### Settings page

Everyone has a **Settings** tab with a **Security** section (set up or replace the authenticator app, sign out everywhere). Until someone sets up their authenticator app, Settings is the only page they can open. For superadmins Settings also holds **GuidantShare's own ShareFile connection**. (FileSync has a separate connection to the same ShareFile account; connecting one does not affect the other.)

#### ShareFile connection

One box holds the status (a green *Connected* or yellow *Not connected* label with who connected and when), the settings and the buttons. (This is GuidantShare's own connection; FileSync has a separate one.)

Fields: the client ID and client secret of the ShareFile API app. The ShareFile account (the part before `.sharefile.com`, `guidantmso`) is not entered: it comes from the `ShareFile:Subdomain` setting. The secret is encrypted and never shown again. Leave the secret blank to keep the saved one.

The redirect address is not a setting. It is always the site's own address plus `/api/sharefile/callback` (for this site `https://guidantshare.guidantmso.com/api/sharefile/callback`, built from `Email:PublicBaseUrl`), and the box shows it. Register exactly that address as the redirect URI on the ShareFile API app; after you approve, ShareFile sends you straight back here and the connection is made, with nothing to paste.

Buttons:

- **Save and connect:** saves the fields above (encrypted), then opens ShareFile in a new tab. Sign in as the **owner account** and approve. Use it the first time and whenever you change a setting.
- **Reconnect** (shown once settings are saved; labelled *Connect* until it is connected): signs in to ShareFile again with the **saved** settings. It does not read or change the fields, so use it when the connection drops.
- **Disconnect:** removes the connection; users will see "ShareFile is disconnected".

The app keeps only the refresh token (encrypted).

### FileSync page

The same screens as FileSync's own dashboard (jobs, transfer ledger, retry queue, SFTP explorer, audit logs, Verify Sync, portal code prompt), served through GuidantShare. FileSync itself is not reachable from the internet. Two additions:

- Each job has **Website Health Plan** and **Website Folder Name** fields. They decide where the job appears for users. See [Plans and folders](admin-guide.md#plans-and-folders).
- A yellow warning lists jobs that are labelled wrongly (no plan, no ShareFile folder, or ShareFile folders that disagree inside one website folder).

In a job's **Sync Options**, **Check permissions** shows what the login can do in the partner's folder (Read, Write, Delete markers); it also runs on Test Connection and Save. If **Delete from target** is on but delete is not allowed or cannot be confirmed, the save is stopped with a warning until you untick it, and the delete options stay greyed out. **Upload under a temporary name, then rename** can be turned off for partner drop-boxes that collect files the moment they appear. Details: FileSync's operations guide, problems 7, 8a and 8b.

Saved partner passwords are never shown here. Leave the password blank to keep the saved one, or type a new one to replace it. Every change you make on this page is recorded (who, which call, result).

### What admins never see

Partner passwords. The app has no place to enter them and no field that holds them.

## Plans and folders

GuidantShare has no catalog of its own. The health plans and folders users see are **built live from FileSync's jobs**, so they cannot go stale and nobody enters them twice.

### How a job becomes a folder

Each FileSync job has two website fields, set in **FileSync → Transfer Jobs → edit job**:

| Job field | Meaning |
|---|---|
| **Website Health Plan** | The plan card on the home page, for example `Clever Care`. Blank = the job is not shown to users |
| **Website Folder Name** | The folder inside the plan, for example `278` or `UM`. Blank = the plan name |

The job's direction decides Download or Upload: *remote ➜ ShareFile* is **Download**, *ShareFile ➜ remote* is **Upload**. Only **enabled** jobs are shown. A disabled job stays visible in the FileSync screen only.

### Grouping

Jobs with the same plan, direction and folder name become **one** folder, whatever login or server they use. Plan and folder names are matched ignoring upper and lower case.

Example. Four jobs, all with Website Health Plan `Clever Care`:

| Job | Direction | Folder name |
|---|---|---|
| Clever Care 1 - 278 | Upload | 278 |
| Clever Care 1 - UM | Upload | UM |
| Clever Care 2 - 278 | Upload | 278 |
| Clever Care 2 - UM | Upload | UM |

Users see one **Clever Care** card. Inside it, **Upload** lists two folders, **278** and **UM**. The two logins stay separate in FileSync, which does the syncing.

### The ShareFile folder

A folder's ShareFile location is the job's **ShareFile Folder ID**. Jobs that are grouped into one folder should point at the same ShareFile folder. If they do not (for example a typo in one job), the FileSync screen shows a warning naming both jobs. Users still see the folder, using the ShareFile folder of the **oldest** job, so nothing disappears while you fix it.

GuidantShare reads that folder with its own ShareFile connection (Settings), which must be able to open every folder. The startup log lists any folder it cannot open.

### What users never see

The website only receives plan name, folder name, direction, ShareFile folder id and its display path. Hosts, logins, remote paths and passwords stay in FileSync.

### Freshness and outages

GuidantShare asks FileSync for the list about every 45 seconds. A change in FileSync shows up on the website within about a minute (SuperAdmins can force it with `?refresh=true`). If FileSync cannot be reached, users keep seeing the last list with a notice that it may be out of date, and browsing and uploading in ShareFile keep working. If FileSync was never reachable since the site started, users see a clear "unavailable" message.

### Subfolders

A folder may point at a parent that has subfolders. Users can open every subfolder beneath it, but only folders the server has listed from it.

### Removing a plan or folder

Disable or delete the job in FileSync (or clear its Website Health Plan). Nothing is deleted in ShareFile. Upload history stays readable.

### New environment

1. Create the superadmin and connect ShareFile (Settings).
2. In FileSync, set Website Health Plan and Website Folder Name on each job and enable it.
3. Sign in as a normal user and open each plan.
