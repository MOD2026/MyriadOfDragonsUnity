# Turkish uppercase sites for owner review

MT-124 audit only. These presenter/UI call sites use plain `ToUpperInvariant()` and may turn Turkish `i` into dotless `I`. No code was changed. The owner should route each to `UpperForUi` where the displayed text is Turkish.

| File:line | Code |
|---|---|
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:222` | `RingButton(plate.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), 10f, 74f, 140f, 44f, true, r.ActionEnabled, () => RunRow(captured));` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:419` | `string label = sel.ActionLabel.StartsWith("Start") ? "START" : sel.ActionLabel.ToUpperInvariant();` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:537` | `string label = sel.ActionLabel.StartsWith("Start") ? "START" : sel.ActionLabel.ToUpperInvariant();` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:641` | `RingButton(card.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), 24f, 520f, cw - 48f, 64f, true, r.ActionEnabled, () => RunRow(captured));` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:666` | `RingButton(card.transform, "Btn_Action", r.ActionLabel.ToUpperInvariant(), 190f + (cw - 214f - bw) * 0.5f, 196f, bw, 56f, true, r.ActionEnabled, () => RunRow(captured));` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:762` | `RingButton(strip.transform, "Btn_TavernUpgrade", tr.ActionLabel.ToUpperInvariant(), 860f, 18f, 280f, 60f, true, tr.ActionEnabled, () => RunRow(upgrade));` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:815` | `GuildKit.Label(card.transform, "Title", Cc10ViewModels.MissionTitle(rule.Type).ToUpperInvariant(), 12f, 96f, cardW - 24f, 50f, 32, TextAnchor.MiddleCenter, GuildKit.Gold, true);` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:1008` | `MvButton(pt, "Btn_TavernUpgrade", "MV2_Upgrade_Blue", 1127f, 109f, 1f, tr.ActionLabel.ToUpperInvariant(), tr.ActionEnabled, () => RunRow(upgrade));` |
| `Assets/Scripts/Frontier/Cc10FrontierBoards.cs:1043` | `MvText(pt, c + "title", Cc10ViewModels.MissionTitle(rule.Type).ToUpperInvariant(), 28, Ink, true, TextAnchor.MiddleLeft);` |
| `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:937` | `Guild3D.Field(foot, K, "Row_You_Green", "text", you.Title.ToUpperInvariant() + "  -  " + you.Detail, 22, Guild3D.Gold, true, TextAnchor.MiddleLeft, "Text");` |
| `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:1670` | `GuildKit.Label(card.transform, "Category", string.IsNullOrEmpty(captured) ? "GENERAL" : captured.ToUpperInvariant(), 116f, 24f, cardW - 134f, 28f, 18, TextAnchor.MiddleLeft, new Color(0.38f, 0.43f, 0.52f, 1f), true);` |
| `Assets/Scripts/Frontier/Cc10FrontierPresenter.cs:2084` | `GuildKit.Label(surface, "LaneLabel_" + li, lane.ToUpperInvariant(), x, timed ? 566f : 704f, 460f, 34f, 22, TextAnchor.MiddleCenter, GuildKit.Gold, true);` |
| `Assets/Scripts/Frontier/Cc10MissionsPopup.cs:98` | `string text = StringTable.T("missionspopup.lane_" + Cc10MissionSquad.LaneNames[lane].ToLowerInvariant(), Cc10MissionSquad.LaneNames[lane].ToUpperInvariant()) + ": " + CardNameOf(_missionSquad[lane]);` |
| `Assets/Scripts/Frontier/Cc10MissionsPopup.cs:118` | `GuildKit.Label(pr, "Name_" + i, Cc10ViewModels.MissionTitle(rule.Type).ToUpperInvariant(), 180f, y, 640f, 56f, 32, TextAnchor.MiddleLeft, new Color(0.12f, 0.15f, 0.20f, 1f), true);` |
| `Assets/Scripts/Frontier/VeinRelayRounds.cs:52` | `public static string LabelOf(int lane) => lane >= 0 && lane < 3 ? LaneNames[lane].ToUpperInvariant() : string.Empty;` |
| `Assets/Scripts/UI/AccountLinkPrompt.cs:91` | `Login3D.Primary(r, "Btn_" + ContinueWithThisCopy.Replace(" ", ""), ContinueWithThisCopy.ToUpperInvariant(), bx, ry, bw, () => { Close(); onClose?.Invoke(); });` |
| `Assets/Scripts/UI/AccountLinkPrompt.cs:94` | `Login3D.Primary(r, "Btn_" + UseAnotherCopy.Replace(" ", ""), UseAnotherCopy.ToUpperInvariant(), bx, ry, bw,` |
| `Assets/Scripts/UI/AvatarPresenter.cs:506` | `? StringTable.T("avatarpresenter.your_avatar", "YOUR AVATAR") : playerName.ToUpperInvariant();` |
| `Assets/Scripts/UI/BazaarPresenter.cs:221` | `Text t = MakeText(tab.transform, "Text", labels[i].ToUpperInvariant(), 26, TextAnchor.MiddleCenter, Cream);` |
| `Assets/Scripts/UI/ChatLanguageFilter.cs:39` | `return code.Length <= 2 ? code.ToUpperInvariant() : code.Substring(0, 2).ToUpperInvariant();` |
| `Assets/Scripts/UI/ComplianceModals.cs:178` | `Primary("Btn_Reauth", StringTable.F("compliancemodals.confirm_with", "CONFIRM WITH {0}", LoginFlow.PlainNameFor(p).ToUpperInvariant()), y + 220f, 500f, () => DoReauth(p));` |
| `Assets/Scripts/UI/DeckBuilderPresenter.cs:496` | `string laneName = lane == Lane.Back ? StringTable.T("deckbuilderpresenter.back", "BACK") : lane.ToString().ToUpperInvariant();` |
| `Assets/Scripts/UI/DeckBuilderPresenter.cs:536` | `Text pt = FormationText(root, "PlaqueText_" + lane2, lane2.ToString().ToUpperInvariant(), new Vector4(64f + pf.x0 * 136f, lead.center.y - 28f + pf.y0 * 56f, (pf.x1 - pf.x0) * 136f, (pf.y1 - pf.y0) * 56f), 24, TextAnchor.MiddleCenter, true);` |
| `Assets/Scripts/UI/DeckBuilderPresenter.cs:699` | `private static string SplitCamel(string s) => System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ").ToUpperInvariant();` |
| `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:538` | `AddText(panel, "BuildingName", def.DisplayName.ToUpperInvariant(), UITextRole.Display, TextAnchor.MiddleLeft,` |
| `Assets/Scripts/UI/EmpireBuildingDetailPresenter.cs:767` | `Text nameText = SheetField(panel, "BuildingName", def.DisplayName.ToUpperInvariant(), 34, KitIvory, TextAnchor.MiddleCenter, headerRect, "Header_BuildingName", "title");` |
| `Assets/Scripts/UI/EmpireExpeditionPresenter.cs:304` | `Text titleText = UISharedFoundation.CreateText(nodeObj.transform, "Title", stage.Title.ToUpperInvariant(), UITextRole.Display,` |
| `Assets/Scripts/UI/EmpireLivingSceneView.cs:961` | `_plateText.text = displayName.ToUpperInvariant();` |
| `Assets/Scripts/UI/EmpirePresenter.cs:888` | `_selectedTitleText.text = _selectedKind.ToString().ToUpperInvariant() + "\nLEVEL " + lvl;` |
| `Assets/Scripts/UI/EmpirePresenter.cs:927` | `kv.Value.text = kv.Key.ToString().ToUpperInvariant();` |
| `Assets/Scripts/UI/EmpirePresenter.cs:2508` | `default: return displayName.ToUpperInvariant();` |
| `Assets/Scripts/UI/EmpireWorldPilot.cs:473` | `TextMesh tm = label.AddComponent<TextMesh>(); tm.text = "PLACEHOLDER\n" + BuildingNames[i].ToUpperInvariant(); tm.anchor = TextAnchor.LowerCenter; tm.alignment = TextAlignment.Center;` |
| `Assets/Scripts/UI/EventsPresenter.cs:207` | `Guild3D.Label(r, "EventName", string.IsNullOrEmpty(eventName) ? StringTable.T("eventspresenter.moonlit_festival", "MOONLIT FESTIVAL") : eventName.ToUpperInvariant(), 680f, 52f, 660f, 80f, 52, gold, true);` |
| `Assets/Scripts/UI/EventsPresenter.cs:211` | `Guild3D.FieldIn(ends.transform, ew, "Timer", (countdown ?? string.Empty).ToUpperInvariant(), 24, ivory, true, TextAnchor.MiddleCenter);` |
| `Assets/Scripts/UI/FriendsPresenter.cs:290` | `Guild3D.Field(row.GetComponent<Image>(), K, RowPiece, "portrait", string.IsNullOrEmpty(id) ? "?" : id.Substring(0, 1).ToUpperInvariant(), 30, Guild3D.Gold, true, TextAnchor.MiddleCenter, "InitialBadge");` |
| `Assets/Scripts/UI/FriendsPresenter.cs:514` | `Guild3D.Field(ring, K, "Avatar_Large_Ring", "portrait", string.IsNullOrEmpty(identity) ? "?" : identity.Substring(0, 1).ToUpperInvariant(), 44, Guild3D.Gold, true, TextAnchor.MiddleCenter, "SelfInitial");` |
| `Assets/Scripts/UI/GameBootstrap.cs:4690` | `Text laneName = CreateText(slotGo.transform, lane.ToString().ToUpperInvariant(), 22, Color.white, font);` |
| `Assets/Scripts/UI/GameBootstrap.cs:5103` | `private static string LaneDisplayName(Lane lane) => BattleFormationV3Layout.LaneName(lane).ToUpperInvariant();` |
| `Assets/Scripts/UI/GameBootstrap.cs:5609` | `Text nameLabel = CreateText(parent, displayName.ToUpperInvariant(), 22,` |
| `Assets/Scripts/UI/GameBootstrap.cs:8956` | `_lanePickerTitle.text = $"{_pickerLane.ToString().ToUpperInvariant()} LANE   {LaneBonusLabel(_pickerLane)}" +` |
| `Assets/Scripts/UI/GameBootstrap.cs:11781` | `PlayFloatingText(host, spell.Name.ToUpperInvariant(), SpellFlashColor(spell.Effect), 1.0f,` |
| `Assets/Scripts/UI/GameBootstrap.cs:11838` | `Text label = CreateText(root.transform, spell.Name.ToUpperInvariant(), 22, SpellFlashColor(spell.Effect), GetDisplayFont());` |
| `Assets/Scripts/UI/GameBootstrap.cs:11867` | `$"{(friendlyTarget ? "YOUR" : "ENEMY")} {lane.ToString().ToUpperInvariant()}";` |
| `Assets/Scripts/UI/GuildHallManagementPresenter.cs:207` | `string n = (officeName ?? string.Empty).ToUpperInvariant();` |
| `Assets/Scripts/UI/GuildHallManagementPresenter.cs:292` | `string initial = m == null \|\| string.IsNullOrEmpty(m.displayName) ? "?" : m.displayName.Substring(0, 1).ToUpperInvariant();` |
| `Assets/Scripts/UI/GuildSocialActionsPresenter.cs:127` | `Fit(Guild3D.FieldIn(strip.transform, nm, "GuildName", _view.Name.ToUpperInvariant(), 40, Gold, true, TextAnchor.MiddleLeft), 40);` |
| `Assets/Scripts/UI/GuildSocialActionsPresenter.cs:253` | `Fit(Guild3D.Field(hdr, GM, "Header_Members", "text", _view.Name.ToUpperInvariant(), 30, Gold, true), 30);` |
| `Assets/Scripts/UI/GuildSocialActionsPresenter.cs:288` | `Guild3D.Label(r, "RoleTitle", sel.Name.ToUpperInvariant(), tw.x, tw.y, tw.width, tw.height, 24, Gold, true);` |
| `Assets/Scripts/UI/HomePagePresenter.cs:1603` | `bool active = b.name == "Dest_" + tab.ToString().ToUpperInvariant();` |
| `Assets/Scripts/UI/LoginReturningPresenter.cs:22` | `string n = string.IsNullOrWhiteSpace(name) ? StringTable.T("loginreturningpresenter.player", "PLAYER") : name.Trim().ToUpperInvariant();` |
| `Assets/Scripts/UI/LoginUnlinkPresenter.cs:18` | `public static string TitleCopy(AccountProvider p) => StringTable.F("loginunlinkpresenter.unlink_720", "UNLINK {0}", LoginFlow.PlainNameFor(p).ToUpperInvariant());` |
| `Assets/Scripts/UI/ShopOddsOverlay.cs:26` | `Guild3D.Label(r, "Title", StringTable.F("shopoddsoverlay.odds_contents", "{0}  -  ODDS & CONTENTS", packTitle.ToUpperInvariant()), X + 120f, Y + 92f, W - 240f, 54f, 34, Gold, true, TextAnchor.MiddleLeft);` |
| `Assets/Scripts/UI/ShopPackPopup.cs:32` | `Guild3D.Label(r, "Title", packTitle.ToUpperInvariant(), X + 40f, Y + 24f, W - 380f, 60f, 38, Gold, true, TextAnchor.MiddleLeft);` |
| `Assets/Scripts/UI/TacticalPuzzlePresenter.cs:687` | `slot.Label.ToUpperInvariant(), UITextRole.Title, TextAnchor.MiddleCenter,` |
| `Assets/Scripts/UI/TacticalPuzzlePresenter.cs:827` | `slot != null ? slot.Label.ToUpperInvariant() : TacticalPuzzleCopy.ScreenTitle,` |
| `Assets/Scripts/UI/TacticalPuzzlePresenter.cs:1208` | `if (state == null) return lane.ToString().ToUpperInvariant();` |
| `Assets/Scripts/UI/TacticalPuzzlePresenter.cs:1211` | `sb.Append(lane.ToString().ToUpperInvariant());` |
| `Assets/Scripts/UI/WorldMapReviewKit.cs:157` | `Text title = Guild3D.Label(r, "Title", _selected.ToUpperInvariant(), t.x, t.y, t.width, t.height, 24, Gold, true, TextAnchor.MiddleLeft);` |
| `Assets/Scripts/WorldMap/WorldMapRealmScreen.cs:262` | `Text bt = Guild3D.Label(b.transform, "Text", act.ToUpperInvariant(), bl.x0 * bw, bl.y0 * bh, (bl.x1 - bl.x0) * bw, (bl.y1 - bl.y0) * bh, 22, Ivory, true); bt.resizeTextForBestFit = true; bt.resizeTextMinSize = 14; bt.resizeTextMaxSize = 22;` |

Count: 59.
