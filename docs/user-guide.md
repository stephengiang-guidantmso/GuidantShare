# User guide

For people who send or receive health-plan files.

## Signing in

1. Open the link in your invite email and choose a password (at least 12 characters, not a common password, not containing your email name).
2. Sign in with your email and password, then enter a 6-digit code (two-step sign-in, for everyone):
   - **Authenticator app** is the default. Open the app on your phone and enter the code it shows for GuidantShare.
   - **Try another way** offers the two choices: the authenticator app, or **Email me a code** (a code is emailed to your address; it works for a few minutes).
   - The first time, there is no app yet, so you get an emailed code. After you sign in you are taken to **Settings** and **must set up the authenticator app before you can use anything else** (this also applies to everyone the day the feature is switched on): confirm your password, scan the QR code with Microsoft Authenticator, Google Authenticator or similar, and enter the first code.
   - Lost your phone? Sign in with an emailed code and replace the app under Settings → Security, or ask an administrator to reset your two-step.
   - **Remember me on this device for 14 days** (ticked by default): that browser then only asks for your password for 14 days. Untick it on a shared computer. Changing your password, an administrator resetting your password or two-step, or **Sign out everywhere** under Settings → Security makes every browser ask for a code again.
3. You are signed out after 60 minutes of no activity, and after 12 hours however busy you are.
4. After 5 wrong passwords or codes the account is locked for 15 minutes.
5. Forgot your password? Use *Forgot password* on the sign-in page. It asks an administrator to reset your password; they send you a reset link by email, so it can take a little while and you do not need to ask again. (The page always answers the same way so it never reveals who has an account.)

## The home page

The home page shows one card per health plan, in a fixed order. Click a card to open it.

## Opening a plan

A plan page has two big cards, each with its action in small text underneath:

- **Files received from *plan*** (Download) shows files that arrived from the partner.
- **Send files to *plan*** (Upload) is for files you want sent to the partner. If a plan has no upload folder the card is disabled.

If a plan has several folders (for example *Main*, *Quality*, *FromCCHP*, or separate numbered folders), you choose one first. Folders that several accounts share appear only once.

## Browsing files

- Files are listed **newest first** with their size and modified time.
- **Subfolders** appear at the top; click one to go in. You can open any folder beneath the one you started in.
- **Search** filters both files and subfolders by name.
- Use the page controls to move through long lists.
- **Refresh** reloads the folder. Listings are cached for about 30 seconds.
- **Click a file name** to download it. The file comes through this site, so you do not need a ShareFile account. This works in upload folders too.
- **Open in ShareFile** opens the current folder in ShareFile's own web app (needs a ShareFile login).

The header of the page shows where the folder lives in ShareFile and which remote location feeds it, so you know what you are looking at.

## Uploading

1. Open the plan, choose **Upload**, then the folder.
2. Drag files onto the drop area or use the file picker.
3. If a file with the same name already exists you are asked whether to **overwrite** it. Choose carefully: overwriting replaces what the partner will receive.
4. After the upload you get a link to the file in ShareFile.

Rules the app enforces:

- File names cannot contain path characters; anything before the last `/` or `\` is dropped.
- Empty files are refused.
- The default size limit is 500 MB (an individual folder can set a lower limit).
- A folder may restrict file types (for example only `.csv`); other types are refused with a message listing what is allowed.

Every upload is recorded (who, what, when, size, result), including failures and name conflicts.

## What the messages mean

| Message | Meaning |
|---|---|
| "ShareFile is disconnected. Ask a SuperAdmin to reconnect." | The shared connection was removed or expired. Tell an admin. |
| "ShareFile could not be reached" | ShareFile or the network had a problem. Try again shortly. |
| "A file with that name already exists." | Choose overwrite or rename your file. |
| "That folder isn't part of this plan." | You tried to open a folder outside the one you started in. |
| "Uploads aren't available for this folder." | The folder is for downloads only. |
| "Too many attempts. Try again later." | Account lockout after repeated wrong passwords. |

## Tips

- You never need a partner's SFTP or portal password. FileSync handles those connections.
- Files you upload are picked up by FileSync on its next cycle; they do not reach the partner instantly.
- If a folder you expect is missing, ask an admin; plans and folders are managed in Settings.
