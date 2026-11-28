# Tour46 (build 2d63e8461) read against UI_QUALITY_TARGETS (CR-776 / P776)

Read from the 38 screenshots (Home, Quests, Events, Shop, Chat, Guild Hall, Story, Cards, Deck, Formation, Vanguard, Vein Relay, Command Circuit, War Room, Expedition (behind its help card), Avatar and Tavern as in tour45, Battle Pass, Settings, the four building sheets, Result). S1 = breaks the screen, S2 = clearly wrong, S3 = polish. FIXED = in this commit set; OPEN (reason) = not done. The build lacks some of my earlier commits (Home zoom buttons, the 2ff0a560f chip), so those are not repeated here.

| Screen | Defect | Sev | Status |
|---|---|---|---|
| Home | UPGRADE plates: the cost line ("G 0 M 1,100") is about 16 px; one plate still runs off the right edge ("UPGRADE I", x 1800, y 865) | S2 | OPEN (FR: `EmpireWorldHome`) |
| Home | building name tags overlap each other and the buildings (ACADEMY over GUILD HALL, BARRACKS over GATE) | S2 | OPEN (FR) |
| Home | chat ticker is one clipped line over the Academy | S3 | OPEN (hidden in the first-session window) |
| Quests | GO text unreadable: the dark text of CR-752 sat on a darker button | S1 | FIXED: light text with a dark outline (the audit may still read 2.9:1: it measures the sprite average, not the shade the player sees) |
| Quests | the reward numbers under DAY 1 to 7 look double-struck ("155", "250", "65") and the DAY labels touch the CLAIMED plates | S2 | OPEN (needs the duplicate text found in the LoginWell kit; not found by reading) |
| Events | disabled CLAIM plate is faint | S3 | OPEN (disabled look by design) |
| Shop | BACK is a plain button, not the shared kit Back | S2 | OPEN (Metagame seat's `ShopPresenter`) |
| Chat | the sender portrait covered "TYPE A MESSAGE" | S2 | FIXED: placeholder and typed text start 64 px right |
| Chat | CHAT / INBOX / FRIENDS tab labels are crossed by the plate ornaments | S3 | OPEN (art) |
| Guild Hall | the header subtitle was cut after "GUILD POWER:" (the value 120 is missing) | S1 | FIXED: field 42 px tall, two lines at 18 px |
| Guild Hall | tile captions (VIEW & MANAGE GUILD, CONTRIBUTE & SUPPORT, RANKINGS & REWARD, GUILD RESEARCH) touch the plate end ornaments | S2 | OPEN (the text is wider than the plate window at 18 px; needs shorter copy from ST) |
| Guild Hall | "GUILD MASTER:" label has no name | S2 | OPEN (data / label, not layout) |
| Story | none (cards inside x 64 to 1856) | | |
| Cards | the PERMIT label lost its first letter under the icon | S2 | FIXED: label starts at 0.33 of the pill |
| Cards | "LOCKED - NEEDS A SPARE COPY..." and "OWNED: 85" overlap the panel's bottom frame; chip text ALL / NEW is cut by the ornaments; SPARTAN WARRIOR touches the plate ends | S2 | OPEN (frame geometry in `CollectionPresenter.Cards3D`, not changed blind) |
| Deck | OWNED CARDS wraps to two lines over the frame; tab labels ANDRAS / KTINI / PNEVMAS / DECK / COST touch the ornaments; the "DECK CONFIRMED..." line crosses the panel's bottom border | S2 | OPEN (same: frame and tab geometry) |
| Formation | lane plaques FRONT / MIDDLE / BACK: text crossed by the plate ornaments; AVATAR label over the energy bar | S3 | OPEN |
| Vanguard | the MISSIONS & CARGO title sat 18 px higher than its neighbours, under the compass crest | S2 | FIXED: one text centre line on every tile |
| Vein Relay | the rule text wraps to a second line that the lane orbs overlap; FRONT / MIDDLE / BACK labels are off-centre under their orbs | S2 | OPEN (card layout in the Frontier boards) |
| Command Circuit | the header subtitle and DAILY TRIALS line sit on the plate's lower edge; BROKEN CAUSEWAY / FORGOTTEN SANCTUM titles touch the card frame | S2 | OPEN |
| War Room, Expedition | audited under their help cards: no readable defect | | |
| Battle Pass | none beyond tour44b (bottom row fixed) | | |
| Settings | none new (feedback button inside the panel) | | |
| Building sheets | UPGRADE hit area was 2 to 3 px under 88 (a panel drawn at 0.98 scale) | S2 | FIXED (item 1: the padding is now in canvas px) |
| Result | the VICTORY plaque is cut at the top edge; the level strip text sits between its two border lines; the FEEDBACK link is low contrast over the rubble | S2 | OPEN (plaque position in `ApplyResultKit`; link: add a dark backing next) |
