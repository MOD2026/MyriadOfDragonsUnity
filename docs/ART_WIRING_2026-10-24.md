# Art wiring audit — 2026-10-24

Compared current presenter loads with the existing `Resources/UI` folders and the provisional gate in `f206/docs/ART_GATE_2026-10-24.md` plus UX-282. This is a static audit only; no Unity run was performed. “Unverified” means CU must confirm the visual result.

## Battle arena — Battle4DV1

- Loaded: `Assets/Scripts/UI/BattleArenaV3View.cs:418,428,430,456-505` loads the dark backdrop fallback, `Board_Plate`, `Arena_Floor_Close`, avatar plates, timeline/rails and orbs.
- Existing but not clearly loaded: `HandTray`, `Energy_Orb`, `Button_Confirm_*`, `Button_Undo_*`, `Orb_Purple`, and the alternate `Arena_Floor_*` variants. They are present in `Assets/Resources/UI/Battle4DV1/pieces` but the view uses generated/legacy controls for parts of the HUD.
- Flat/generated: `BattleArenaV3View.cs:480` explicitly disables the timeline strip; `BattleArenaV3View.cs:525` uses a translucent generated hand rail after loading the legacy reserve fallback. These are safe only to replace when the mock confirms the corresponding kit region; do not change without capture evidence.
- Mis-sized/layered: `BattleArenaV3Layout.cs:137,150` fixes rail and hand rects in pixels; verify against Battle4DV1 manifest and safe area. Owner CR should capture this screen.

## Lineup

- Loaded: `Assets/Scripts/UI/DeckShellKit.cs:124-198` loads `Lineup3DV1` backdrop, board and cells; `DeckBuilderPresenter.cs:534-598` loads lane plaques, hero/synergy panels and tray.
- Existing but not clearly loaded: `Banner_Left/Right`, `Class_Socket`, `NamePlate_Normal/Selected`, `Panel_Right`, and several `Cell_Frame_*` states are present but the active formation path uses generated labels/legacy panels for some fields.
- Flat/generated: `DeckBuilderPresenter.cs:491` and `DeckShellKit.cs:198` construct the board and labels procedurally; no direct defect is safe to change without CU capture because the kit includes both board and cell art.
- Mis-sized/layered: `DeckBuilderPresenter.cs:534` lane plaques and `:541-598` right panels/tray use fixed pixel sizes; compare to Lineup3DV1 manifest. Capture required.

## Story frame

- Loaded: `Assets/Scripts/Story/StoryOverlayPresenter.cs:603-636` loads `Panel_Story_Dark_Wide`; `:990` loads Story3DV1 cut-outs; the kit also contains `Frame_Dialogue_Slim`, `Plate_Name_Tab`, `Button_Auto_*`, `Button_Skip_*`, and progress dots.
- Existing but not clearly loaded: `Frame_Dialogue_Slim`, `Plate_Name_Tab`, `Button_Auto_*`, `Button_Skip_*`, `Dot_Progress_*` are available, but the active path intentionally uses the fused `Panel_Story_Dark_Wide` at `:604`. This is a known UX-217/UX-217b choice, not a safe silent swap.
- Flat/generated: fallback ring at `:619-624` is generated only when the kit panel is missing; no safe fix needed while the panel exists.
- Mis-sized/layered: `:628-636` adds offsets around the panel; verify against the measured text windows. Route visual changes to Story/UX after capture.

## Command Circuit

- Loaded: `Assets/Scripts/UI/SoloCircuitPresenter.cs:189,224,398,422-524` loads `Header_Primary`, crest, `Card_Available/Card_Locked/Card_Claimed`, button states and `Bar_Progress_Nodes3`.
- Existing but not clearly loaded: `CommandCircuit3DV1` has `TrialCard_Active/Cleared/Locked`, `Row_Normal/Selected/Disabled`, progress bars, badge variants and separate gold/grey/blue icons; the presenter mostly uses the Card_* family and generated card content. The alternate TrialCard family should be capture-verified before swapping.
- Flat/generated: `SoloCircuitPresenter.cs:174` intentionally clears a generic image; `:141-143` uses a canvas/clean field rather than a dedicated backdrop because the kit has no backdrop. Do not create a replacement rectangle.
- Mis-sized/layered: header/card rects around `:189-422` are the known title/card-height risk. Fix requires current compare; no safe art-only change made.

## Mail

- Loaded: `Assets/Scripts/UI/MailInboxPresenter.cs` loads MailChat3DV1 mail backdrop/panel pieces (static grep confirms the kit family); `MailChat3DV1` contains `Backdrop_Mail_1920x1080`, `Frame_InboxList8`, `Frame_MessagePanel`, `Panel_Letter`, parchment rows, attachment slots and delete buttons.
- Existing but not clearly loaded: `Panel_Letter`, `Slot_Attachment_*`, `Button_Delete_*`, `Row_Parchment_*`, and `Popover_Report` are the intended mail pieces; any remaining legacy list rows should be replaced only in the mail presenter’s active path.
- Flat/generated: no unambiguous safe replacement identified without the Mail capture. Leave the audit for CU rather than guessing at a panel hierarchy.
- Mis-sized/layered: compare the letter/attachment windows to `plate_text_fields_mailchat3dv1.json`; capture required.

## Chat

- Loaded: `Assets/Scripts/UI/ChatSocialPresenter.cs:257,268-297,357-370` loads `Backdrop_Chat_1920x1080`, channel/message rows, medallions, input bar and send button.
- Existing but not clearly loaded: `Popover_Report`, `Row_Read/Unread`, `Field_Input`, and `Button_Send_Pressed/Disabled` exist but are not all used in the review layer path.
- Flat/generated: `ChatSocialPresenter.cs:261` sets `ChatPanel` sprite to null and a generated dark colour; `:269`, `:358` similarly clear row sprites. This is a probable wiring defect, but `Row_Channel_Dark` is not a full panel; safe replacement requires the exact panel piece/overlay from the manifest.
- Mis-sized/layered: `:274` uses an 18 px channel subtitle and `:295` uses an 18 px counter, below the 22 px rule; raise/reflow only after CU confirms windows. Existing send label inset at `:706` is already a safe adjustment.

## Friends

- Loaded: `Assets/Scripts/UI/FriendsPresenter.cs:394-470` loads `Backdrop_Friends_1920x1080`, friend/request rows, avatars, add/gift buttons and search field.
- Existing but not clearly loaded: `Button_Accept`, `Button_Decline`, `Button_Kebab`, `Strip_Gift`, `Row_Friend_Offline/Online`, and `Row_Request` are present; active code should be checked per row state.
- Flat/generated: `FriendsPresenter.cs:415` clears `Tab_Normal` sprites for both list panels and applies generated translucent colours. `Tab_Normal` is a tab, not a panel, so no safe substitute is proven by filename; do not bind it as a full panel.
- Mis-sized/layered: `:460` uses a 20 px request subtitle and `:520` a 22 px status; compare field windows before changing. Capture required.

## Vanguard tiles

- Loaded: `Assets/Scripts/UI/ActivitiesHubRevisedKit.cs:25,73-92` loads the clean hub backdrop, `Tile_Art_*`, tile frame and Lineup title plates.
- Existing but not clearly loaded: `Badge_Banner_*`, `Badge_Hex_*`, `Card_Active/Card_Available`, progress bars and button states are available in ActivitiesHub3DV1 but not all are used by the five-tile path.
- Flat/generated: `ActivitiesHubRevisedKit.cs:87` uses `FO_TileFrame_9Patch`; this is an existing kit frame, not generated art. No safe replacement.
- Mis-sized/layered: title plate placement at `:91-92` is the correct wiring direction; verify tile labels do not sit over art. No code change made without capture.

## Shop Supplies

- Loaded: `Assets/Scripts/UI/ShopPresenter.Kit.cs`/`ShopSuppliesReviewKit.cs` use Shop3DV1 detail/buy/supply pieces; `Detail_Panel_Tall_Supplies`, supply rows and `Artifact_EvolutionPermit` exist.
- Existing but not clearly loaded: `UX246_SuppliesWarmPlates/Supplies_WarmCreamPlates.png` is an approved source-library plate but is not a `Resources` piece in the current tree; the active kit therefore cannot load it by `Resources.Load`.
- Flat/generated: legacy Shop supply rows and fallback colours remain in the old path; CR owns ShopPresenter files. No safe edit made.
- Mis-sized/layered: detail panel native aspect and permit picture window must be verified from the supplies manifest. Route to CR/UX.

## Campaign stage card

- Loaded: `Assets/Scripts/UI/CampaignMapPresenter.TwoLevel.cs:101-125,629-831` loads Campaign3DV1 stage frame, stone/empty pieces, Enter states, stars and chapter decoration.
- Existing but not clearly loaded: `Card_Stone_1..5`, `Pedestal_Stage_*`, `Ring_Stone_Socket` and `Stars_*` exist; the active stage-card path still uses `Stage_Card_Parchment` through the compatibility mapping in `:101`, so the stone family is not consistently selected.
- Flat/generated: fallback panel fills and node colours at `:512-544` are generated only when sprites are missing; do not replace them blindly.
- Mis-sized/layered: stage title at `:727` and card ornaments at `:629-637` need capture verification. Safe fix is to switch the compatibility mapping to the approved stone card only once the card state/manifest mapping is confirmed.

## Delete Account

- Loaded: `Assets/Scripts/UI/DeleteAccountFlow.cs:88-98` loads `Delete_Step1_Card` through `Delete_Step4_Card`; the four-step art is present.
- Existing but not clearly loaded: `DeleteAccount_FourStepCards.png` is a source-library composite, while the runtime uses the four individual LoginOnboarding3DV1 cards. This is correct if the individual windows match the mock.
- Flat/generated: `DeleteAccountFlow.cs:70` uses a generated dark backdrop; this is a scrim behind the card, not a replacement for the card art. `:203,229` are button fallbacks only when sprites are absent.
- Mis-sized/layered: step copy/actions around `:200-233` need current layer capture; historical failures involved grace-date/Next spacing. No safe art swap made.

## Vein Relay

- Loaded: `Assets/Scripts/UI/VeinRelayPresenter.cs` (or the current relay presenter) should load `Backdrop_Hall_Clean`, `Pedestal_*_Idle/Charged`, progress bars, `Icon_Sun`, `Badge_Star_Compass` and timer pieces; the folder contains all of these families.
- Existing but not clearly loaded: `Pedestal_Blue/Gold/Violet_Charged`, `Icon_Sun`, `Badge_Star_Compass`, `Bar_Progress_Dots5`, `Icon_Hourglass`/timer art and Good Flow plate variants need direct presenter confirmation; historical captures showed white-square fallbacks, strongly indicating incorrect Resource paths.
- Flat/generated: historical Vein Relay code used generated dark lane/GOOD FLOW fills when sprites were null. Replace only the null paths with the exact existing kit stem, not with a new shape.
- Mis-sized/layered: lane labels must be above bars and the title/subtitle must remain inside the header plate; capture required.

## Safe changes made

No source change was made in this pass. The only unambiguous findings are already wired or owner-reserved paths; the remaining candidate changes affect shared/CR-owned presenters or require capture confirmation to distinguish a missing sprite from an intentional transparent overlay. This avoids replacing one approved piece with an unrelated panel.

## Art gaps / routing

No new art request is made. Route current-capture verification to CR for Battle and Shop, and to UX/GUI for any missing warm Supplies plate copy. CU should capture Lineup, Story, Command Circuit, Mail, Chat, Friends, Vanguard, Campaign, Delete Account and Vein Relay before accepting wiring changes.
NOTE: file and line numbers were read in the retired 7a00 worktree (b100781f5) and may be off in current code; confirm by name.

