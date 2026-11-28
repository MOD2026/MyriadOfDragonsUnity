# Owner checklist, 2026-10-24 (do the items in this order)

The order is the fastest way to unblock the closed test: item 1 starts a slow verification clock at Google, so it goes first and runs while you do the rest.
For every item: do the clicks, then send CC13 exactly the line under **Send back**. **Never send a password, a key, a keystore, a 2FA code or a D-U-N-S login to anyone.** You type those yourself, only into Google's own pages.

Tick when done: [ ] 1  [ ] 2  [ ] 3  [ ] 4  [ ] 5  [ ] 6  [ ] 7

---

## 1. Start the Play Console organisation account (starts the verification clock)

Why first: Google checks the company details and the D-U-N-S number, which can take days. Nothing else needs to wait for it.

**What we found:** a Play developer account already exists under `zihan.poh@gmail.com` (the Play Console asked that account to accept new Terms of Service; nobody accepted them). The Organisation account for Myriad of Dragons is created **fresh from the thebridged.co Google account**, not from the Gmail one.

Before you start (2 minutes, only to know what exists; change nothing):
1. In a browser signed in as `zihan.poh@gmail.com`, open https://play.google.com/console, then **Settings** (gear, left) > **Developer account** > **Account details**. Read the line **Account type** and tell CC13: `Gmail account type: Personal / Organisation / could not open`. If the Console shows the Terms of Service page first, do not tick or accept it just to read this; tell CC13 that and stop.

Where for the new account: https://play.google.com/console/signup, **signed in as `zihan.poh@thebridged.co`** (use a separate browser profile, or sign out of the Gmail account first, so Google does not pick the wrong one).

Clicks:
1. Click **Create account** (or **Get started**). Choose **Organization** (not "Yourself").
2. Developer name: the legal company name exactly as in your D-U-N-S record: `Bridged Pte Ltd` (compare the spelling and the "Ltd" with your D-U-N-S record before you submit; a mismatch stalls verification).
3. Address: `24 Bukit Batok Street 52 #14-02, Singapore 655290`.
4. Type your **D-U-N-S number** yourself when asked.
5. Fill the contact details Google asks for. Google will verify a phone number and an email by sending a code: type the codes yourself.
6. Pay the one-time registration fee yourself.
7. Submit. The Console says "verification pending" until Google finishes.

If Google asks for anything not on this list (extra documents, a website, an ID), or refuses a second developer account for you, do not guess: take a screenshot (hide phone numbers and payment details) and send it.

Full detail for later steps (app creation, signing, forms, products, listing, production access): `docs/PLAY_CONSOLE_SETUP_STATUS_2026-10-24.md`. Do not start those until the new Organisation account is verified.

Send back to CC13: `Gmail account type: ...`, then `Play Organisation account (thebridged.co): submitted, verification pending` (or `verified`), plus a screenshot of Settings > Developer account > Account details of the **new** account showing "Organization" (hide phone, D-U-N-S, payment).

---

## 2. One question (one minute): did you ever deploy Unity Cloud Code modules?

Where: https://cloud.unity.com, sign in, open the Myriad of Dragons project, left menu **Cloud Code** > **Modules**.

Answer with one word:
- **yes** if there is a list of modules (send the module names and the date, as text).
- **no** if the list is empty or the Cloud Code page says you have no modules.
- **not sure** if you cannot find the page. That is fine.

Send back to CC13: `Cloud Code modules deployed: yes / no / not sure` (+ the module names if yes).

---

## 3. Check the two mailboxes work (before you publish the web pages)

Why: the privacy and terms pages tell people to write to these two addresses.

Clicks:
1. From any email account of yours, write a new email to `support@thebridged.co`. Subject: `Mailbox test support 2026-10-24`. Body: `test`. Send.
2. Write another to `privacy@thebridged.co`. Subject: `Mailbox test privacy 2026-10-24`. Body: `test`. Send.
3. Open each mailbox (or wherever they forward) and look in Inbox and Spam. Reply to each test mail from the mailbox itself; check the reply reaches your own email.

Send back to CC13: `support@: arrived yes/no, reply works yes/no. privacy@: arrived yes/no, reply works yes/no.`

---

## 4. Put the three web pages online (free HTTPS hosting, no code)

**Status (MT-133): you do this step. CC13/MT does nothing until you upload via Netlify Drop (below) or tell us where `thebridged.co` is hosted. If thebridged.co already has a web host, tell us which one and we will give you the exact path `thebridged.co/myriad/privacy.html`, `/myriad/terms.html`, `/myriad/delete-account.html` instead.**

Files (in the project folder): `docs\WEBSITE\privacy.html`, `terms.html`, `delete-account.html`.
Use Netlify Drop (below). If it does not work for you, use the Cloudflare alternative at the end.

Clicks (Netlify Drop):
1. In File Explorer make a new folder `C:\Users\zihan\Desktop\myriad-legal`.
2. Copy the three files from `C:\Users\zihan\Downloads\MyriadOfDragonsUnity\docs\WEBSITE\` (or from your repo folder) into it. Do not rename them.
3. Open https://app.netlify.com/drop in your browser.
4. Drag the whole `myriad-legal` folder onto the page.
5. Netlify gives your site an address like `https://random-name-123.netlify.app`. A site made without an account may be deleted after about an hour, so **sign up or log in** (free) when it asks, and **claim** the site. Type your password yourself.
6. Rename the site so the address is stable: Site configuration > **Change site name** > type `myriad-of-dragons-legal` (or any free name). The address becomes `https://myriad-of-dragons-legal.netlify.app`.
7. Check all three addresses load in your browser (a padlock should show) and read the first lines:
   - `https://<your-site>.netlify.app/privacy.html`
   - `https://<your-site>.netlify.app/terms.html`
   - `https://<your-site>.netlify.app/delete-account.html`
8. Check the company name and address and `support@thebridged.co` / `privacy@thebridged.co` appear on the pages.

Cloudflare Pages alternative: https://dash.cloudflare.com > Workers & Pages > Create > Pages > **Upload assets** > name the project `myriad-of-dragons-legal` > drag the same folder > Deploy. Your addresses are `https://myriad-of-dragons-legal.pages.dev/privacy.html` and so on.

Send back to CC13: the three URLs as text, and `all three load: yes/no`.
(These go into Play Console later: privacy policy URL, delete-account URL, and the Terms link.)

---

## 5 and 6. Tester forms: DONE by MT (MT-134), nothing to build

All three forms are built and published in the `zihan.poh@gmail.com` Google account (the thebridged.co login was not needed):
- Sign-up, English: https://docs.google.com/forms/d/e/1FAIpQLSeNDiX4afhc_PYQLE7Oawes87KwssxEQ63hRhjhXxQ2ZpPMHQ/viewform
- Sign-up, Bahasa Malaysia: https://docs.google.com/forms/d/e/1FAIpQLSe82DDdHz7QYmSd6gsqzUhyr64cVJjriwxNU4POF_nd2lcsUg/viewform
- Feedback form: https://docs.google.com/forms/d/e/1FAIpQLSeZ-HncYiFTq8jKa2Zq-8qSoRlR9EL1rW5nklpua5-EYIX86w/viewform

What you do (5 minutes): open each link in a private window and read it once (text, required fields, the privacy note). Fill and submit the English sign-up form once with a test Gmail to see the response arrive: in Google Forms open the form > **Responses** tab, check the entry, then delete your test row. To see responses in a spreadsheet: Responses tab > the green Sheets icon > Create a new spreadsheet. Do not share the sheet.
Optional: to move the forms to the thebridged.co account, open each form > the three dots > **Make a copy** while signed in as thebridged.co, then publish the copies; the links above would then change and CC13 must replace them in `docs/TESTER_RECRUITMENT_KIT_2026-10-22.md` section 6.

Spec for reference: `docs/TESTER_SIGNUP_FORM_SPEC.md`, `docs/TESTER_SIGNUP_FORM_SPEC_BM.md`, `docs/TESTER_FEEDBACK_FORM.md`. The recruitment posts that use these links are in section 6 of `docs/TESTER_RECRUITMENT_KIT_2026-10-22.md`.

Send back to CC13: `forms checked: ok` (or what you want changed).

---

## 7. Downloading finished 3D files from Tencent (the routine, whenever a batch finishes)

Not needed for the closed test, so it is last. Do it each time a batch of figures is finished on Tencent Hunyuan 3D.

Clicks:
1. In File Explorer open `C:\Users\zihan\.codex\GLB_TOOLS\in\`. Make a new folder named `tencent_raw_` plus today's date, for example `tencent_raw_2026-10-24`.
2. On the Tencent Hunyuan 3D site where you generate (the same account), open your finished creations. For each finished model, download the **GLB** file (not OBJ, FBX or the preview video).
3. Move every downloaded file into the new folder. **Do not rename the files**: the file names carry the job IDs the build team uses to match them to cards.
4. Do not edit or remove the AI watermark or label in the models (Tencent's terms require it; the game's AI disclosure depends on it).
5. Count the files in the folder (select all, the count shows at the bottom of the window).

Send back to CC13: the folder path (for example `C:\Users\zihan\.codex\GLB_TOOLS\in\tencent_raw_2026-10-24`) and the number of files.

---

## What CC13 will do with what you send

- Item 1: starts the Play Console steps in `docs/PLAY_CONSOLE_SETUP_STATUS_2026-10-24.md` as soon as you say verified.
- Item 2: decides which server features can be turned on after the closed test.
- Items 3 and 4: the privacy, terms and delete-account URLs go into Play Console and into the game's link settings.
- Items 5 and 6: the sign-up form link goes into the recruitment posts; the feedback form link goes into the tester welcome message and the triage sheet (`docs/TESTER_FEEDBACK_TRIAGE.md`).
- Item 7: the build room optimises the files and puts them in the game.
