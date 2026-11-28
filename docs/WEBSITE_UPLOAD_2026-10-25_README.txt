Myriad of Dragons legal-page upload pack
========================================

Folder layout
-------------
Upload the three folders and their index.html files into the website document root:

  privacy/index.html        -> https://thebridged.co/privacy
  terms/index.html          -> https://thebridged.co/terms
  delete-account/index.html -> https://thebridged.co/delete-account

This is the standard directory-index layout for GoDaddy hosting. Each page is self-contained: inline CSS, no scripts, no external assets, passwords, or secrets.

GoDaddy File Manager steps
--------------------------
1. Sign in to GoDaddy and open Hosting > Manage > File Manager for the site serving thebridged.co.
2. Open the document root (normally public_html; use the root containing the existing site index.html).
3. Create folders named privacy, terms, and delete-account.
4. Upload the matching index.html into each folder. Do not rename them.
5. If GoDaddy asks whether to overwrite an existing file, stop and confirm the target before replacing it.
6. Do not upload this README or the source docs unless the owner wants them public.

30-second verification
----------------------
Open each URL in a private/incognito browser window and confirm it shows the expected page title and readable text (not a 404):

  https://thebridged.co/privacy
  https://thebridged.co/terms
  https://thebridged.co/delete-account

Check once on phone width, follow each page's Privacy/Terms/Delete account navigation, and confirm the address/contact text is present. If any URL redirects to a GoDaddy 404, verify the folders are directly under the document root and that each file is named index.html.

Source and contacts
-------------------
Source pages: docs/WEBSITE/privacy.html, terms.html, delete-account.html.
Company: Bridged Pte Ltd, 24 Bukit Batok Street 52 #14-02, Singapore 655290.
Privacy: privacy@thebridged.co    Support: support@thebridged.co