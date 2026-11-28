# Antivirus folder exclusions: owner guide (MT-142, 2026-10-24)

For the OWNER. The owner does every click. MT never changes a security setting. Plain language, no screenshots.

Windows version on this PC: Windows 11 Home, build 10.0.26200. Antivirus product versions were not read from this PC; each product's steps below say what they are based on. Anything not confirmed from an official page is marked **UNVERIFIED**.

## Folders to exclude (same five in every product)

1. `C:\Users\zihan\.codex\worktrees`
2. `C:\Program Files\Unity`
3. `C:\Users\zihan\AppData\Local\Unity`
4. `C:\Users\zihan\AppData\Local\Temp`
5. `C:\Users\zihan\Builds`

Why: Unity builds write thousands of small files; real-time scanning slows or stalls them.

Risk, read once: an excluded folder is not scanned. `Temp` is the riskiest of the five (downloads and installers land there). If the product lets you pick, exclude `Temp` last, or skip it and re-add only if builds are still slow. Exclude only these five. Never exclude `Downloads`.

Before and after, stay safe: keep the antivirus itself switched on. Do not turn real-time protection off. Do not accept any offer in the product to "turn off protection to continue".

## 1. Bitdefender Antivirus (Windows)

Source (official): https://www.bitdefender.com/consumer/support/answer/125476/ , read 2026-10-24. The page names no Windows or product edition; it says only "the Bitdefender interface". Treat the menu names as the current consumer app (Protection > Antivirus). Product version: **UNVERIFIED** (check yours under Settings > About).

Add the folders (repeat for each of the five):
1. Click **Protection** in the left menu. In the **Antivirus** box click **Open**.
2. Open the **Settings** tab, click **Manage Exceptions**, then **+ Add an Exception**.
3. Paste the folder path (or use the magnifying glass to browse), turn the switch next to **Antivirus** on, click **Save**.

Extra, only if builds are still slow: Advanced Threat Defense has its own list. Per Bitdefender community answers it accepts programs (.exe) one by one, not folders (community reply, https://community.bitdefender.com/en/discussion/101926/am-i-managing-exceptions-correctly , **UNVERIFIED** for your version). Add `C:\Program Files\Unity\Hub\Unity Hub.exe` and `Unity.exe` there only if you see them blocked.

Does a folder exception cover subfolders? Bitdefender staff in the community say yes (https://community.bitdefender.com/en/discussion/94093/does-folder-exception-except-all-sub-folders). One user reported otherwise: **UNVERIFIED**; test it (below).

Check it worked (the official page does not describe logs: **UNVERIFIED**):
- Click **Protection**, then the **Notifications** or **Events** list (name varies by version) and look for entries mentioning those folders during a Unity build. No entries for those paths while a build runs means they are not being scanned.
- Practical test: run a Unity build before and after; compare the time. This is the reliable check.

Remove again: **Protection > Antivirus > Open > Settings > Manage Exceptions**, click the bin icon next to the entry (official page above).

## 2. McAfee (Total Protection / LiveSafe style consumer app)

Sources read 2026-10-24:
- Official McAfee help (old product, "Exclude a folder"): https://download.mcafee.com/products/webhelp/5/affid/756/1033/GUID-BA648B78-244A-47F1-8AD6-4A57BA8955BC.html . It is for the "Verizon Internet Security Suite powered by McAfee" and covers custom and scheduled scans only. It does NOT mention real-time scanning.
- McAfee community (not official): folders cannot be excluded from Real-Time Scanning, only files, and McAfee drops a file from the list if it changes (https://forums.mcafee.com/t5/Total-Protection/Stopping-McAfee-removing-items-from-Real-Time-Scanning-exclude/td-p/639924 and https://forums.mcafee.com/t5/VirusScan/How-to-exclude-folders-from-real-time-scan/td-p/658116/page/2 ). Roughly 3 to 8 years old.
- No current official McAfee page for Windows 11 real-time exclusions was found. **Everything below is UNVERIFIED for your version.**

Try (the current consumer app, menu names may differ):
1. Open McAfee. Click **My Protection** (or the gear **Settings**), then **Real-Time Scanning**.
2. Find **Excluded Files** (or **Excluded Files and Folders**). Click **Add file** / **Add folder**.
3. Pick the folder, confirm, click **Apply** or **Done**. Repeat for each of the five.

If there is only **Add file** and no **Add folder**: McAfee consumer real-time scanning probably cannot exclude folders (community reports). Then tell CC13 and we use the other option: exclude the build program files only, for example `C:\Program Files\Unity\Hub\Unity Hub.exe` and the editor's `Unity.exe`, and accept the slower builds, or move to a product that supports folder exclusions.

Check it worked: open **McAfee > My Protection > Scan history** or **Security History** (name varies; **UNVERIFIED**) and look for scan or quarantine entries for those folders while a Unity build runs. Time a build before and after.

Remove again: same screen, select the entry, click **Remove** / **Delete** (**UNVERIFIED**; the old official page does not describe removing).

## 3. Reason Cybersecurity (Reason Antivirus)

No official step list was found. Searches of the vendor's support and cyberpedia pages (https://cyberpedia.reasonlabs.com/EN/file%20exclusions.html , https://cyberpedia.reasonlabs.com/EN/exclusions%20list.html) returned only generic glossary text ("open settings, then find the section for file or folder exclusions"). reasonlabs.com/support returned 404. **Every step below is UNVERIFIED; do not rely on the exact names.**

Try:
1. Open Reason Antivirus (system tray icon or Start menu), then **Settings** (gear).
2. Look for **Exclusions**, **Allowed items**, **Ignore list** or **Exceptions**.
3. Add each folder by path or Browse, then confirm. If the app has no such screen, stop and tell CC13; do not keep guessing.

Do NOT confuse it with Cybereason (a different company whose pages come up in search).

Check it worked: Reason's log or scan history screen (**UNVERIFIED**); and a before/after Unity build time.

Remove again: same Exclusions screen, remove the entry (**UNVERIFIED**).

## 4. Windows Security (Defender) is also running unless a third-party product turned it off

If any of the above is active, Windows Security normally goes passive and needs no exclusions. If it is active, official steps (Microsoft, https://support.microsoft.com/en-us/help/4577461/how-to-add-a-file-type-or-process-exclusion-to-windows-security ): Windows Security > Virus & threat protection > Manage settings > Exclusions > Add or remove exclusions > Add an exclusion > Folder. Remove the same way (the entry's Remove button).

## 5. How to check from the build side (works for any product)

1. Time one full Unity build before adding exclusions (the build log prints total time).
2. Add the exclusions. Time the same build again.
3. If the second is clearly faster and no antivirus notifications appear, it is working. If not, an exclusion did not take; recheck the product's list.

## 6. Remove all exclusions when finished

Do each product's removal step above for each of the five folders. Afterwards open the exclusions list and confirm it is empty (or contains only what you had before today).

## What MT will not do

Open or change any security product, add, edit or remove an exclusion, or turn protection off. If a vendor page asks for a login, MT stops and tells the owner.
