# Player smoke route (MT-68)

The gate before any owner build. Code: `Assets/Scripts/UI/SmokeRoute.cs`. Tests: `SmokeRouteTests`.

Run a player build with `-smoke` (or the environment variable `MOD_SMOKE=1`). Nothing happens on a normal start. The route passes the startup landing by pressing its primary button through the real EventSystem, then for each table entry:
1. opens the screen through the SAME `HomePagePresenter` method the Home button calls (reflection on the method name in the table);
2. presses the screen's main buttons (`Press` names, or every safe button for Settings and the Vanguard hub) through the real EventSystem: a raycast at the button centre first, and the click is sent only when the first hit's click handler is that button, so a covered button FAILS and the covering object is named;
3. waits 0.5 s of real frames, then asserts: the expected canvas is active with at least 5 visible graphics, no exception was logged, Back returns to Home, and Home is not blank (the EmpireCanvas is drawn, or the Home hub is drawn);
4. writes `PASS` / `FAIL step | reason` to Player.log (prefix `[Smoke]`) and to `smoke_report.txt` (persistentDataPath and the working directory), and exits 0 (all PASS) or 1.

A failed Back is recovered with `HomePagePresenter.ForceHomeForSmoke()` so the next step can run.

Table (method names): Quests `OpenQuestsEventsHub(0)`, Events `OpenEvents`, Shop tabs 0-3 `OpenShop(false)` (the GEMS tab exists in a review build only), Settings `OpenSettings` (all safe buttons), Avatar `OpenAvatar(false)`, Cards `OpenCollection`, Deck `OpenDeckBuilder`, Vanguard hub `OpenActivitiesHub` (all tiles), Campaign map `OpenStoryCampaign`, War Room `OpenWarRoomFromHome`, World Map `OpenWorldMapFromHome`, Chat `OpenChatSocial`, Friends `OpenFriends`, Mail `OpenMailInbox`, Guild `OpenGuildHallEntry`.

Not in the table yet (no stable public entry): Lineup, Campaign PLAY, Battle placing. Add a step when its entry method exists (or when the Campaign map exposes the stage Play button name). Unsafe buttons (delete, logout, reset, unlink, buy, purchase) are never pressed.

## Home restoration (MT-68 fix)
`HomePagePresenter.ReconcileHome()` runs from Update every 0.5 s. With no screen open (`AnyLeafOpen()`: the known leaf canvases, the tab hub, the Social drawer, a running battle, the startup landing) the Home hub canvas must be active, and an Empire presenter without a canvas is dropped so the redirect rebuilds it. A hub hidden with nothing open for 1.5 s is restored and `[HomeNav]` is logged. This replaces every screen having to remember to restore Home. It is a reconciler, not a NavigationStack: the existing opener stack stays for "back to the screen that opened me".

## Vein Relay step (MT-71)
`OpenVeinRelayFromHome` opens the Vein Relay screen (the `vein_relay` flag is ON). The step presses START (`Btn_Action`) through the real EventSystem, then asserts that `MinigamePlaySurface` is open, that the status line does not hold the "go through" error, and presses its Close button. The Vanguard hub step also opens the Vein Relay tile.

## MT-74 / MT-69 steps
- After every step the route dismisses any open information dialog (`LoginModalBase.Dismiss`, the path a tap on its Dim uses).
- `Settings > Cloud Save dialog > dismiss`: presses the Cloud Save status, expects `CloudSaveCanvas`, presses its Dim (a real hit test), expects the dialog gone and Back of Settings working.
- `Settings sections and controls`: Settings is a popup with six sections; the route presses each rail row and every safe control in it, English last. Not pressed: Cloud Save status (own step), Replay Tutorial, help links, Contact Support, the Linked pill, delete and log out.
- Startup landing: if the hit test finds nothing at the landing button's centre three times, the button's own click runs and the miss is reported only if the landing stays up. A camera canvas with no camera set is hit-tested through the main camera.

## Shop pack popup (MT-69 item 3)
A tap on a pack hit target selects the pack and opens `ShopPackPopup` (art, the seven rarities per draw type, draws, floor, effective chances, pity, BUY). The right-hand detail box (`Shop3DDetail`) is hidden. Tapping the popup's Dim or CLOSE dismisses it; BUY dismisses it and runs the purchase flow.

## Window fit (MT-77)
`CanvasFit` (one policy) keeps every root canvas on ScaleWithScreenSize from 1920x1080 and matches so the whole frame is inside the window: height on a wider screen (20:9 phones), width on a narrower one (16:10, 4:3). `CanvasFitDriver` re-applies it when the window is resized. The battle canvas carries `CanvasFitOptOut` (its own rule). Run the player at `-screen-width 1280 -screen-height 720` and `-screen-width 2400 -screen-height 1080` and screenshot Landing, Home and Shop.
