# Owner non-art release checklist (AD-57, checked by CC13 2026-10-20)

Source: AD-57 reply. Items marked CC13 are my corrections. Everything here is OWNER work unless a room is named.

Order (shortest path to a compliant Android public beta):
1. Privacy, Terms, Delete-account pages live on thebridged.co (/privacy, /terms, /delete-account; delete page needs a request form or email route, account-id instructions, 30-day grace, export info). Rooms: MT supplies the text, owner publishes.
2. privacy@ and support@thebridged.co mailboxes working.
3. Play Console + merchant profile + tax forms.
4. Play App Signing on; dedicated upload key stored in 3 places (company vault, offline archive, second location).
5. Internal-test AAB uploaded (needs FR: size under base limit or PAD, API 36).
6. Google Sign-In: Android OAuth client with package name + Play App Signing SHA-1 (wrong SHA-1 is the usual failure). Needs step 5 first.
7. Facebook Login: Meta app, Android platform, package + key hash, privacy/terms/data-deletion URLs, Data Use Checkup. Review time UNVERIFIED.
8. Apple Sign-In: NOT needed for an Android-only launch; revisit (App Store guideline 4.8) only when an iOS build exists.
9. Products: gems_150, gems_750, gems_1500, gems_3000, gems_7500, first_muster_bundle as in-app products, plus the MONTHLY GEM LEDGER ($9.99 = 50 Gems a day for 30 days, cosmetic badge only) as a subscription/time-based product: it IS in the locked catalog (register 2026-10-18, BS-77) and ships only if the server-time receipt and restore contract is ready; create the Play product when BE confirms. (CC13 corrected an earlier wrong note that said it was not in the catalog.) $49.99 per account per rolling 30 days is the beta spend ceiling.
10. Real-phone test (about 2 h): install from internal track, consent, age flow, guest, Google/Facebook sign-in, purchase with licence tester + receipt + restore, restart/force close, offline launch, progress kept, language switch, privacy links, data export request, delete request, notifications.
11. Lawyer review of the public-beta legal package: privacy (GDPR, UK GDPR, PDPA, LGPD, PIPA, child data), purchases (gems, passes, random items, odds disclosure), UGC (guild chat, mail, moderation, reports), data (retention, deletion, export, cross-border), terms (refunds, virtual items, liability).
12. Store submission prep (screenshots, listing, ratings, Data Safety form).
Biggest risk (AD-57): the account ecosystem (sign-in providers, privacy URLs, delete flow, compliance), not the game.
