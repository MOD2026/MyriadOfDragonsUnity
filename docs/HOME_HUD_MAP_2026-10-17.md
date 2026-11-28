# Home HUD map: UX107 MockHUD slots -> real Home functions (CR-208). HUD composition only; the scene stays bare land (D307).
Sources: NAV_BLUEPRINT_V4 Part A (2.1-2.4), `EmpireHomeChrome`, `EmpireHomeRoutes`. Empty slots are left OUT; nothing here is invented. Tests NOT RUN.
| Slot (mock) | Real function (route) | Piece | Condition |
|---|---|---|---|
| Top-left ring | Avatar: level in the ring, name + "Avatar Ln" beside it (`OpenAvatar`) | Orb_Hud_Blue scaled to the ring | always |
| Top-right strip | Gold, Gems, Stamina, Materials (Gold/Gems -> Shop packs, Stamina -> Shop supplies, Materials display only) | Pills_Resources_3 (Gold, Gems, Stamina) + one Wallet_Pill_Normal for Materials | always |
| Left row 1 | Quests (`HomeRail_Quests`, red count) | Socket_Normal + Dot_Notification | always |
| Left row 2 | Events (`Pillar` Events, countdown, badge) | Socket_Normal + Dot_Notification | always (Battle Pass inside) |
| Left row 3 | Shop (`HomeRail_Shop`) | Socket_Normal | always |
| Left row 4 | World Map (`HomeRail_WorldMap`) | Socket_Normal | DEMO / social only |
| Left row 5 | Guild (`HomeRail_Guild`) | Socket_Normal | DEMO / social only |
| Left row 6 | none (Mail has no entry point in a real build) | left out | n/a |
| Left button, blue | MENU -> Settings (`HomeRail_Menu`; Settings holds Replay Tutorial) | Toast_Plate or Button_Build_Normal | always |
| Left button, brown | none | left out | n/a |
| Bottom slots 1-3 | STORY (campaign / opening story), CARDS (Collection, Deck Builder, Lineup), VANGUARD (Field Ops hub) | Socket_Normal + the existing home icons | always (hub has 2 tiles in a real build) |
| Bottom slots 4-7 | none: no other Home function exists (Avatar is the ring, Settings is MENU, Mail has no route). Candidates if you want them filled: Spell Loadout, Deck Builder, Settings (all reachable today, none on Home) | left out | n/a |
| Big round orb (bottom right) | BUILD / DONE (`EmpireBuildMode`, moves out of the bottom bar) | Orb_Hud_Blue | always |
**Has no slot in the mock:** the chapter card (Card_Chapter), the chat bar (Bar_Chat; hidden in a real build anyway), the Events tile/banner duplicate, the REVIEW BUILD tag, the "+" control (never wired). They stay where they are or are dropped; you decide.
**Pieces missing:** a SMALL ROUND slot (Chrome3DV1 Socket_* are square octagons), a left row = round socket + label well, the blue rail body with six rows (SideRail is a 4-socket square rail), the 7-round-slot bottom bar plate, the top-left profile ring with name plate. Orb_Hud_Blue is the only round piece, and it is a 547x515 ring, not a socket.
**CR-209 decisions as built (pieces from GUI-154):** profile = Profile_Ring_Plate (level in the ring, "Name · Avatar Ln" in the name window); resources = two Strip_Resources_Wide (Gold+Gems, Stamina+Materials); the rail body has THREE rows, so Quests, Events, Shop fill them, the bottom bar well = World Map (demo/social builds only, blank in a real build), the bronze button = MENU; **Guild has no slot** (demo only, still reachable through its own route); Events shows no count (no real source) and the fake baked "2 / 2D 18H" badge is gone; bottom bar = Cap_Left + 4 Ring_Tile + Cap_Right (STORY, CARDS, VANGUARD, SPELLS) at 0.95 scale; BUILD/DONE = Orb_Build_Big; chapter card bottom-left under the rail; chat bar not built on the Empire Home (demo/social only, no slot); review tag top, between the profile and the strips.
