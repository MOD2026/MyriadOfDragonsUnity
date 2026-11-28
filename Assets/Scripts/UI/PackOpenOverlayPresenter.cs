using System;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>Post-purchase pack reveal overlay for Shop gem SKUs.</summary>
    public static class PackOpenOverlayPresenter
    {
        public const string OverlayRootName = "PackOpenOverlay";
        public const string ChestName = "PackOpenChest";
        public const string SkipButtonName = "BtnSkip";

        /// <summary>Soft next-step after CONTINUE — Collection, not auto-navigate.</summary>
        public static string CollectionNextStepCopy =>
            StringTable.T("packopenoverlaypresenter.cards_added_to_collection_open_colle", "Cards added to Collection — open Collection to view them.");

        /// <summary>Reveal-in-progress hint (Soft #3 clarity — tap advances multi-card packs).</summary>
        public static string RevealTapHintCopy => StringTable.T("packopenoverlaypresenter.tap_to_reveal_next", "Tap to reveal next");

        /// <summary>Last dismiss guidance left on Shop (survives overlay teardown for Soft UI).</summary>
        public static string LastDismissStatusForTests { get; private set; }

        public static GameObject Show(Transform shopCanvasRoot, PackReceiptResult result, Action onDismiss,
            Action onOpenCollection = null, PlayerProfile ownershipProfile = null, Action onDrawAgain = null, int drawAgainGems = 0, string drawAgainBlockedReason = null)
        {
            if (shopCanvasRoot == null || result == null) return null;

            Dismiss(shopCanvasRoot);
            LastDismissStatusForTests = null;

            GameObject overlayRoot = new GameObject(OverlayRootName, typeof(RectTransform));
            overlayRoot.transform.SetParent(shopCanvasRoot, false);
            UISharedFoundation.StretchFull(overlayRoot.GetComponent<RectTransform>());
            RewardEffectDriver rewardEffects = overlayRoot.AddComponent<RewardEffectDriver>();
            rewardEffects.Initialize();
            rewardEffects.OnPackOpen();

            RectTransform panel = UISharedFoundation.CreateModalShell(
                overlayRoot.transform,
                "PackOpenDim",
                new Color(0f, 0f, 0f, 0.72f),
                Color.clear,
                new Vector2(920f, 760f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero);
            // PackOpenKitView owns the single approved reveal frame; the former full-panel
            // ShopV1 frame remained behind it and produced a doubled border.

            // CC12-MS-PACK-REVEAL-FEEDBACK-270: the title used to always read "X OPENED" (via
            // FormatPackTitle) even when result.Success is false - a success-looking headline
            // directly above the subtitle's own correct failure message. Not reachable from the
            // real AttemptPurchase call site today (it only calls Show when _pendingPackReceipt.
            // Success is true), but this is a public method and the failure branch exists right
            // below for a reason - fixed so neither branch can show a false success state.
            string packTitle = result.Success ? FormatPackTitle(result.SkuId) : StringTable.T("packopenoverlaypresenter.pack_not_opened", "PACK NOT OPENED");
            RectTransform titleRect = UISharedFoundation.CreateText(
                panel, "Title", packTitle, UITextRole.Display, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.92f, 0.82f), false,
                new Vector2(800f, 50f)).GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -24f);

            // Soft #3 Soft-contract subtitle must keep CollectionNextStepCopy (existing EditMode assert).
            string subtitle = result.Success
                ? string.Empty      // P2366: the reveal owns the card count; no ghost sentence behind the popup
                : StringTable.T("packopenoverlaypresenter.pack_could_not_be_opened_no_cards_gr", "Pack could not be opened — no cards granted.");
            RectTransform subRect = UISharedFoundation.CreateText(
                panel, "Subtitle", subtitle, UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.85f, 0.82f, 0.7f),
                false, new Vector2(860f, 56f)).GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0.5f, 1f);
            subRect.anchorMax = new Vector2(0.5f, 1f);
            subRect.pivot = new Vector2(0.5f, 1f);
            subRect.anchoredPosition = new Vector2(0f, -72f);

            Text progressText = UISharedFoundation.CreateText(
                panel, "RevealProgress", "", UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.72f, 0.86f, 0.78f), false, new Vector2(860f, 36f));
            progressText.fontSize = 18;
            RectTransform progressRect = progressText.GetComponent<RectTransform>();
            progressRect.anchorMin = new Vector2(0.5f, 1f);
            progressRect.anchorMax = new Vector2(0.5f, 1f);
            progressRect.pivot = new Vector2(0.5f, 1f);
            progressRect.anchoredPosition = new Vector2(0f, -118f);

            BuildDrawScroll(panel, result, ownershipProfile);

            Transform drawContentForRunner = DrawContentForTests(shopCanvasRoot);

            bool showCollectionCta = result.Success && onOpenCollection != null;
            string continueLabel = StringTable.T("packopenoverlaypresenter.continue", "CONTINUE"); // MS-35 DUP-8: the button only dismisses; OPEN COLLECTION is the other control
            Button continueBtn = UISharedFoundation.CreateButton(
                panel, "BtnContinue", continueLabel, new Vector2(360f, 64f), new Color(0.2f, 0.45f, 0.32f),
                () =>
                {
                    if (result.Success)
                    {
                        LastDismissStatusForTests = CollectionNextStepCopy;
                        EnsureShopDismissStatus(shopCanvasRoot, CollectionNextStepCopy);
                    }

                    Dismiss(shopCanvasRoot);
                    onDismiss?.Invoke();
                });
            ApplyHomeV3ContinueButton(continueBtn);
            MakeButtonBackingTransparent(continueBtn);
            continueBtn.interactable = false;
            RectTransform btnRect = continueBtn.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0f);
            btnRect.anchorMax = new Vector2(0.5f, 0f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            // Shift left when OPEN COLLECTION sits beside it (Soft stay vs navigate).
            btnRect.anchoredPosition = new Vector2(showCollectionCta ? -190f : 0f, 28f);

            Button openCollectionBtn = null;
            if (showCollectionCta)
            {
                openCollectionBtn = UISharedFoundation.CreateButton(
                    panel, "BtnOpenCollection", StringTable.T("packopenoverlaypresenter.open_collection", "OPEN COLLECTION"), new Vector2(320f, 64f),
                    new Color(0.18f, 0.35f, 0.42f),
                    () =>
                    {
                        LastDismissStatusForTests = CollectionNextStepCopy;
                        Dismiss(shopCanvasRoot);
                        onOpenCollection.Invoke();
                    });
                ApplyHomeV3ContinueButton(openCollectionBtn);
                MakeButtonBackingTransparent(openCollectionBtn);
                openCollectionBtn.interactable = false;
                RectTransform openRect = openCollectionBtn.GetComponent<RectTransform>();
                openRect.anchorMin = new Vector2(0.5f, 0f);
                openRect.anchorMax = new Vector2(0.5f, 0f);
                openRect.pivot = new Vector2(0.5f, 0f);
                openRect.anchoredPosition = new Vector2(190f, 28f);
            }

            // P2665: DRAW AGAIN (the same pack; the price is on the button; disabled with its reason when it cannot be afforded)
            Button drawAgainBtn = null;
            if (result.Success && onDrawAgain != null)
            {
                drawAgainBtn = UISharedFoundation.CreateButton(
                    panel, "BtnDrawAgain", StringTable.F("packopenoverlaypresenter.draw_again", "DRAW AGAIN · {0}", drawAgainGems), new Vector2(320f, 64f), new Color(0.35f, 0.26f, 0.08f),
                    () => { Dismiss(shopCanvasRoot); onDrawAgain.Invoke(); });
                ApplyHomeV3ContinueButton(drawAgainBtn);
                MakeButtonBackingTransparent(drawAgainBtn);
                drawAgainBtn.interactable = false;
                RectTransform drawRect = drawAgainBtn.GetComponent<RectTransform>();
                drawRect.anchorMin = new Vector2(0.5f, 0f); drawRect.anchorMax = new Vector2(0.5f, 0f); drawRect.pivot = new Vector2(0.5f, 0f); drawRect.anchoredPosition = new Vector2(-380f, 28f);
            }

            PackOpenRevealRunner runner = overlayRoot.AddComponent<PackOpenRevealRunner>();

            // Tap anywhere on the draw area to advance — avoids dead-wait on multi-card packs.
            Button tapAdvance = CreateTapAdvanceLayer(panel, runner);

            // Opening visual: the pack's existing approved product art wobbles and bursts before the
            // cards reveal. Decoration only - never raycastable, so it can never intercept a control.
            CreateChest(panel, result.SkuId, out RectTransform chestRect, out CanvasGroup chestGroup,
                out Image chestImage, out PackOpenRevealRunner.ChestSprites chestSprites);

            // Skip: jump to the final reveal state (also what reduced motion does automatically).
            Button skipBtn = UISharedFoundation.CreateButton(
                panel, SkipButtonName, StringTable.T("packopenoverlaypresenter.skip", "SKIP"), new Vector2(200f, 64f), new Color(0.3f, 0.3f, 0.38f),
                () => runner.Skip());
            ApplyHomeV3ContinueButton(skipBtn);
            RectTransform skipRect = skipBtn.GetComponent<RectTransform>();
            skipRect.anchorMin = new Vector2(1f, 0f);
            skipRect.anchorMax = new Vector2(1f, 0f);
            skipRect.pivot = new Vector2(1f, 0f);
            skipRect.anchoredPosition = new Vector2(-48f, 28f);

            // Measured bounds (UI_BETA_WIDE_COHESION_HANDOFF): the pack sprite letterboxes inside the reveal well, runtime
            // state text sits in the state band, and the existing action / Skip controls take the shared action and
            // Close/Back slots - all >= 56 px high on the real screen. Geometry is identical in Reduced Motion.
            PackOpenGeometry geo = PackOpenGeometry.ForCurrentScreen();
            PackOpenGeometry.Place(chestRect, panel, geo.RevealWell);
            PackOpenGeometry.Place(titleRect, panel, new Rect(geo.StateBand.x, geo.StateBand.y, geo.StateBand.width, 56f));
            PackOpenGeometry.Place(subRect, panel, new Rect(geo.StateBand.x, geo.StateBand.y + 60f, geo.StateBand.width, 72f));
            PackOpenGeometry.Place(progressRect, panel, new Rect(geo.StateBand.x, 104f, geo.StateBand.width, 36f));
            Rect slot = geo.PrimaryAction;
            if (showCollectionCta)
            {
                float half = (slot.width - 16f) * 0.5f;
                PackOpenGeometry.Place(btnRect, panel, new Rect(slot.x, slot.y, half, slot.height));
                PackOpenGeometry.Place((RectTransform)openCollectionBtn.transform, panel, new Rect(slot.x + half + 16f, slot.y, half, slot.height));
            }
            else PackOpenGeometry.Place(btnRect, panel, slot);
            PackOpenGeometry.Place(skipRect, panel, geo.CloseBack);

            int revealRarity = 0;
            for (int i = 0; i < result.Draws.Count; i++) revealRarity = Mathf.Max(revealRarity, result.Draws[i].Rarity);
            runner.Initialize(
                CollectRevealTiles(drawContentForRunner),
                onAllRevealed: () =>
                {
                    continueBtn.interactable = true;
                    if (openCollectionBtn != null) openCollectionBtn.interactable = true;
                    if (drawAgainBtn != null) drawAgainBtn.interactable = string.IsNullOrEmpty(drawAgainBlockedReason);
                    if (tapAdvance != null) tapAdvance.gameObject.SetActive(false);
                    if (skipBtn != null) skipBtn.gameObject.SetActive(false);
                    // Reduced motion keeps the packaged static marker settled behind the cards.
                    if (chestRect != null && !MotionPolicy.ReduceMotion) chestRect.gameObject.SetActive(false);
                    if (progressText != null)
                        progressText.text = FormatRevealComplete(result.Draws.Count);
                },
                onRevealProgress: (revealed, total) =>
                {
                    if (progressText == null) return;
                    progressText.text = FormatRevealProgress(revealed, total);
                    int drawIndex = revealed - 1;
                    if (drawIndex >= 0 && drawIndex < result.Draws.Count)
                    {
                        rewardEffects.OnCardReveal(result.Draws[drawIndex].Rarity);
                        if (revealRarity < 6) AudioService.PlayReveal(result.Draws[drawIndex].Rarity);      // premium sting is timed at the premium flip
                    }
                },
                chestRect, chestGroup, chestImage, chestSprites, revealRarity);

            // The dim + modal panel are the overlay's one intentional input blocker (nothing beneath may be tapped
            // mid-reveal); chest/atlas art and text never take taps - only Skip, tap-advance, Continue and Open Collection do.
            // MS-34: the approved Pack Open kit restyles the result stage (timings, Skip, Reduced Motion and every grant are untouched).
            PackOpenKitView.Bind(overlayRoot, panel, result, CardDatabase.Instance, runner,
                titleRect != null ? titleRect.GetComponent<Text>() : null, subRect != null ? subRect.GetComponent<Text>() : null, progressText,
                continueBtn, openCollectionBtn, skipBtn, drawAgainBtn, drawAgainBlockedReason);

            ScreenInputGuard.ApplyRaycastOwnership(overlayRoot, "PackOpenDim", "ModalPanel");
            return overlayRoot;
        }

        public static Button SkipButtonForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find($"{OverlayRootName}/PackOpenDim/ModalPanel/{SkipButtonName}")?.GetComponent<Button>();

        public static Transform ChestForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find($"{OverlayRootName}/PackOpenDim/ModalPanel/{ChestName}");

        public static PackOpenRevealRunner RevealRunnerForTests(Transform shopCanvasRoot)
        {
            Transform overlay = shopCanvasRoot?.Find(OverlayRootName);
            return overlay != null ? overlay.GetComponent<PackOpenRevealRunner>() : null;
        }

        private static PackOpenRevealRunner.RevealTile[] CollectRevealTiles(Transform drawContent)
        {
            if (drawContent == null) return Array.Empty<PackOpenRevealRunner.RevealTile>();

            var tiles = new PackOpenRevealRunner.RevealTile[drawContent.childCount];
            for (int i = 0; i < drawContent.childCount; i++)
            {
                Transform child = drawContent.GetChild(i);
                tiles[i] = new PackOpenRevealRunner.RevealTile
                {
                    Group = child.GetComponent<CanvasGroup>(),
                    Rect = child.GetComponent<RectTransform>(),
                };
            }

            return tiles;
        }

        // Shop V1 pack-open frame — pack-agnostic; runtime owns title/progress/cards/actions.
        private static void ApplyHomeV3PanelFrame(RectTransform panel)
        {
            Image panelImage = panel.GetComponent<Image>();
            if (panelImage == null) return;

            Sprite frame = ShopV1UiLibrary.Load(ShopV1UiLibrary.PackOpenFrameName);
            if (frame != null)
            {
                // Frame art is full-screen; expand the modal panel and leave centre transparent.
                panelImage.sprite = frame;
                panelImage.type = Image.Type.Simple;
                panelImage.preserveAspect = false;
                panelImage.color = Color.white;
                panel.anchorMin = Vector2.zero;
                panel.anchorMax = Vector2.one;
                panel.offsetMin = Vector2.zero;
                panel.offsetMax = Vector2.zero;
                panel.sizeDelta = Vector2.zero;
                panel.anchoredPosition = Vector2.zero;

                Image dim = panel.parent != null ? panel.parent.GetComponent<Image>() : null;
                if (dim != null)
                {
                    dim.color = new Color(0f, 0f, 0f, 0.35f);
                    // CR-345: a scene plate behind the reveal (an existing hall backdrop darkened to 55 percent) instead of flat black
                    Sprite scene = Resources.Load<Sprite>("UI/Backdrops/Celestial_Palace");
                    if (scene != null && dim.transform.Find("PackOpenScene") == null)
                    {
                        var sg = new GameObject("PackOpenScene", typeof(RectTransform), typeof(Image)); sg.transform.SetParent(dim.transform, false); sg.transform.SetAsFirstSibling();
                        UISharedFoundation.StretchFull((RectTransform)sg.transform);
                        Image si = sg.GetComponent<Image>(); si.sprite = scene; si.preserveAspect = false; si.color = new Color(0.55f, 0.55f, 0.55f, 1f); si.raycastTarget = false;
                    }
                }
            }
            else
            {
                panelImage.sprite = null;
                panelImage.type = Image.Type.Simple;
                panelImage.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);
            }
        }

        private static void ApplyHomeV3ContinueButton(Button button)
        {
            if (button == null) return;

            Image graphic = button.GetComponent<Image>();
            HomeV3UiLibrary.ApplyNeutralActionButton(button, graphic);
        }

        private static void MakeButtonBackingTransparent(Button button)
        {
            if (button == null) return;
            Image graphic = button.GetComponent<Image>();
            if (graphic == null) return;
            graphic.sprite = null;
            graphic.color = Color.clear;
            graphic.raycastTarget = true;
        }

        private static void ApplyHomeV3TileFrame(Image tileImage)
        {
            if (tileImage == null) return;

            tileImage.sprite = null;
            tileImage.type = Image.Type.Simple;
            tileImage.color = new Color(0.16f, 0.18f, 0.22f, 0.92f);
        }

        public static void Dismiss(Transform shopCanvasRoot)
        {
            if (shopCanvasRoot == null) return;
            Transform existing = shopCanvasRoot.Find(OverlayRootName);
            if (existing == null) return;

            // Play Mode Destroy is deferred to end of frame; a replay/reopen in the same frame would
            // otherwise Find() the dying shell by name and stack a duplicate. Retire it first.
            existing.gameObject.SetActive(false);
            existing.gameObject.name = OverlayRootName + "_Closed";
            if (Application.isPlaying) UnityEngine.Object.Destroy(existing.gameObject);
            else UnityEngine.Object.DestroyImmediate(existing.gameObject);
        }

        public static Transform DrawContentForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find($"{OverlayRootName}/PackOpenDim/ModalPanel/DrawScroll/Viewport/DrawContent");

        public static Text SubtitleForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find($"{OverlayRootName}/PackOpenDim/ModalPanel/Subtitle")?.GetComponent<Text>();

        public static Text ContinueLabelForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find($"{OverlayRootName}/PackOpenDim/ModalPanel/BtnContinue")?.GetComponentInChildren<Text>();

        public static Text ShopDismissStatusForTests(Transform shopCanvasRoot) =>
            shopCanvasRoot?.Find("PackOpenDismissStatus")?.GetComponent<Text>();

        private static void EnsureShopDismissStatus(Transform shopCanvasRoot, string message)
        {
            if (shopCanvasRoot == null || string.IsNullOrEmpty(message)) return;

            Transform existing = shopCanvasRoot.Find("PackOpenDismissStatus");
            Text status;
            if (existing != null)
            {
                status = existing.GetComponent<Text>();
            }
            else
            {
                status = UISharedFoundation.CreateText(
                    shopCanvasRoot, "PackOpenDismissStatus", message, UITextRole.Body, TextAnchor.MiddleCenter,
                    new Color(0.9f, 0.86f, 0.7f), false, new Vector2(900f, 48f));
                RectTransform rect = status.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 36f);
            }

            if (status != null) status.text = message;
        }

        private static Transform BuildDrawScroll(RectTransform panel, PackReceiptResult result,
            PlayerProfile ownershipProfile)
        {
            GameObject scrollRoot = new GameObject("DrawScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollRoot.transform.SetParent(panel, false);
            RectTransform scrollRect = scrollRoot.GetComponent<RectTransform>();
            // Leave room for RevealProgress under the subtitle.
            scrollRect.anchorMin = new Vector2(0.05f, 0.14f);
            scrollRect.anchorMax = new Vector2(0.95f, 0.72f);
            scrollRect.offsetMin = Vector2.zero;
            scrollRect.offsetMax = Vector2.zero;
            scrollRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.12f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Mask), typeof(Image));
            viewport.transform.SetParent(scrollRoot.transform, false);
            RectTransform viewportRect = viewport.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.02f);

            GameObject content = new GameObject("DrawContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;

            GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(160f, 210f);
            grid.spacing = new Vector2(16f, 16f);
            grid.padding = new RectOffset(12, 12, 12, 12);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = result.Draws.Count >= 10 ? 4 : result.Draws.Count >= 5 ? 3 : 2;

            ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollRoot.GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = viewportRect;
            scroll.content = contentRect;

            CardDatabase db = CardDatabase.Instance;
            int index = 0;
            foreach (ResolvedPackDraw draw in result.Draws)
            {
                int inPack = 0, before = 0; for (int q = 0; q < result.Draws.Count; q++) if (result.Draws[q].CardId == draw.CardId) inPack++;
                for (int q = 0; q < index; q++) if (result.Draws[q].CardId == draw.CardId) before++;
                bool dup = before > 0 || OwnedCopyCount(ownershipProfile, draw.CardId) - inPack > 0;      // P2665: EXTRA COPY only for a card already owned before this pack, or one an earlier draw of this pack already gave
                CreateDrawTile(content.transform, draw, db, index++, ownershipProfile, dup);
            }

            return content.transform;
        }

        private static void CreateDrawTile(Transform parent, ResolvedPackDraw draw, CardDatabase db, int index,
            PlayerProfile ownershipProfile, bool isDuplicate = false)
        {
            GameObject tile = new GameObject($"Draw_{index}_{draw.CardId}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            tile.transform.SetParent(parent, false);
            Image tileImage = tile.GetComponent<Image>();
            // CC12-MS-PACK-REVEAL-FEEDBACK-270: existing registered rarity-frame authority
            // (HomeV3UiLibrary.LoadCardFrameForRarity - the same Common/Rare/Epic/Legendary frames
            // CollectionPresenter already uses as its own "Approved authority", not the unused
            // CardTileView class) replaces the flat ApplyHomeV3TileFrame fill. Only real rarity data
            // (draw.Rarity, already resolved by CollectionPackReceiptService) selects the frame - no
            // new tier, effect or art invented. Falls back to the prior flat color if a frame sprite
            // is ever missing, same as Collection's own fallback.
            Sprite rarityFrame = HomeV3UiLibrary.LoadCardFrameForRarity(draw.Rarity);
            if (rarityFrame != null)
            {
                tileImage.sprite = rarityFrame;
                tileImage.type = Image.Type.Simple;
                tileImage.preserveAspect = true;
                tileImage.color = Color.white;
            }
            else
            {
                ApplyHomeV3TileFrame(tileImage);
            }

            Card card = db != null ? db.GetCard(draw.CardId) : null;
            string displayName = card != null ? card.DisplayName : draw.CardId;
            Sprite art = db != null && card != null ? db.GetArt(card) : null;

            GameObject artObj = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artObj.transform.SetParent(tile.transform, false);
            Image artImg = artObj.GetComponent<Image>();
            artImg.sprite = art;
            artImg.preserveAspect = true;
            artImg.raycastTarget = false;
            if (art != null) MyriadOfDragons.UI.FigureMotionRig.Attach(artImg, draw.CardId);      // CR-355
            artImg.color = art != null ? Color.white : new Color(0.35f, 0.38f, 0.45f);
            RectTransform artRect = artObj.GetComponent<RectTransform>();
            artRect.anchorMin = new Vector2(0.5f, 0.55f);
            artRect.anchorMax = new Vector2(0.5f, 0.55f);
            artRect.sizeDelta = new Vector2(120f, 120f);

            var nameText = UISharedFoundation.CreateText(
                tile.transform, "Name", displayName, UITextRole.Body, TextAnchor.MiddleCenter, Color.white, false,
                new Vector2(150f, 40f));
            nameText.raycastTarget = false;
            RectTransform nameRect = nameText.GetComponent<RectTransform>();
            nameRect.anchorMin = new Vector2(0.5f, 0.22f);
            nameRect.anchorMax = new Vector2(0.5f, 0.22f);

            string stars = new string('★', Mathf.Clamp(draw.Rarity, 1, 7));
            string drawKindLabel = FormatDrawKind(draw.DrawKind);
            var meta = UISharedFoundation.CreateText(
                tile.transform, "Meta", $"{stars}\n{drawKindLabel}", UITextRole.Body, TextAnchor.MiddleCenter,
                new Color(0.9f, 0.82f, 0.55f), false, new Vector2(150f, 44f));
            meta.raycastTarget = false;
            meta.fontSize = 14;
            RectTransform metaRect = meta.GetComponent<RectTransform>();
            metaRect.anchorMin = new Vector2(0.5f, 0.02f);
            metaRect.anchorMax = new Vector2(0.5f, 0.02f);

            // Ownership after receipt apply — NEW vs EXTRA COPY answers "why it matters".
            int copies = OwnedCopyCount(ownershipProfile, draw.CardId);
            string ownershipTag = !isDuplicate ? StringTable.T("packopenoverlaypresenter.new", "NEW") : StringTable.T("packopenoverlaypresenter.extra_copy", "EXTRA COPY");
            Color ownershipColor = !isDuplicate
                ? new Color(0.45f, 0.92f, 0.62f)
                : new Color(0.85f, 0.78f, 0.55f);
            var ownership = UISharedFoundation.CreateText(
                tile.transform, "Ownership", ownershipTag, UITextRole.Body, TextAnchor.UpperLeft,
                ownershipColor, false, new Vector2(120f, 24f));
            ownership.fontSize = 14;
            ownership.fontStyle = FontStyle.Bold;
            RectTransform ownershipRect = ownership.GetComponent<RectTransform>();
            ownershipRect.anchorMin = new Vector2(0f, 1f);
            ownershipRect.anchorMax = new Vector2(0f, 1f);
            ownershipRect.pivot = new Vector2(0f, 1f);
            ownershipRect.anchoredPosition = new Vector2(8f, -6f);

            if (draw.WasPityForced || draw.WasFloorReroll)
            {
                string tag = draw.WasPityForced ? StringTable.T("packopenoverlaypresenter.pity_save", "PITY SAVE") : StringTable.T("packopenoverlaypresenter.floor_lift", "FLOOR LIFT");
                var tagText = UISharedFoundation.CreateText(
                    tile.transform, "Tag", tag, UITextRole.Body, TextAnchor.UpperRight, new Color(1f, 0.75f, 0.35f),
                    false, new Vector2(100f, 24f));
                tagText.fontSize = 12;
                tagText.horizontalOverflow = HorizontalWrapMode.Wrap; tagText.verticalOverflow = VerticalWrapMode.Overflow;      // MT-111: a long translation wraps downward instead of being clipped in the 100 x 24 box
                RectTransform tagRect = tagText.GetComponent<RectTransform>();
                tagRect.anchorMin = new Vector2(1f, 1f);
                tagRect.anchorMax = new Vector2(1f, 1f);
                tagRect.pivot = new Vector2(1f, 1f);
                tagRect.anchoredPosition = new Vector2(-6f, -6f);
            }
        }

        public const string ChestClosedPath = "UI/PackOpen/PackOpen_ClosedChest";
        public const string ChestOpeningPath = "UI/PackOpen/PackOpen_Opening";
        public const string ChestBurstPath = "UI/PackOpen/PackOpen_BurstReveal";
        public const string ChestStaticPath = "UI/PackOpen/PackOpen_Opening";      // CR-293: the reduced static marker was byte-identical to the opening frame
        public const string ChestFallbackPath = "UI/PackOpen/PackOpen_Fallback_NoArt";

        private static void CreateChest(RectTransform panel, string skuId, out RectTransform chestRect,
            out CanvasGroup chestGroup, out Image chestImage, out PackOpenRevealRunner.ChestSprites sprites)
        {
            chestRect = null;
            chestGroup = null;
            chestImage = null;
            sprites = default;
            if (panel == null) return;

            // Packaged runtime frames (UI_BETA PackOpen_Runtime_Assets). No baked text/rewards/prices.
            sprites = new PackOpenRevealRunner.ChestSprites
            {
                Closed = Resources.Load<Sprite>(ChestClosedPath),
                Opening = Resources.Load<Sprite>(ChestOpeningPath),
                Burst = Resources.Load<Sprite>(ChestBurstPath),
                Static = Resources.Load<Sprite>(ChestStaticPath),
            };

            // Fallback chain: packaged closed frame -> the pack's existing product art -> the packaged
            // fully-transparent no-art frame. Never an invented pack/reward graphic; controls stay usable.
            Sprite initial = sprites.Closed;
            if (initial == null && !string.IsNullOrEmpty(skuId))
                initial = Resources.Load<Sprite>($"UI/ShopV1/product_art_{skuId}");
            if (initial == null)
                initial = Resources.Load<Sprite>(ChestFallbackPath);
            if (initial == null) return;

            GameObject chestObj = new GameObject(ChestName, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            chestObj.transform.SetParent(panel, false);
            // Behind the draw scroll: the reduced-motion marker must never cover a revealed card.
            Transform scroll = panel.Find("DrawScroll");
            if (scroll != null) chestObj.transform.SetSiblingIndex(scroll.GetSiblingIndex());
            Image img = chestObj.GetComponent<Image>();
            img.sprite = initial;
            img.preserveAspect = true;
            img.raycastTarget = false;
            chestImage = img;
            chestRect = chestObj.GetComponent<RectTransform>();
            chestRect.anchorMin = new Vector2(0.5f, 0.5f);
            chestRect.anchorMax = new Vector2(0.5f, 0.5f);
            chestRect.pivot = new Vector2(0.5f, 0.5f);
            chestRect.sizeDelta = new Vector2(512f, 512f);
            chestRect.anchoredPosition = Vector2.zero;
            chestGroup = chestObj.GetComponent<CanvasGroup>();
            chestGroup.interactable = false;
            chestGroup.blocksRaycasts = false;
            chestGroup.alpha = 0f; // the runner owns visibility from here (hidden in EditMode)
        }

        private static Button CreateTapAdvanceLayer(RectTransform panel, PackOpenRevealRunner runner)
        {
            if (panel == null || runner == null) return null;

            GameObject tapObj = new GameObject("TapToRevealNext", typeof(RectTransform), typeof(Image), typeof(Button));
            tapObj.transform.SetParent(panel, false);
            Image tapImg = tapObj.GetComponent<Image>();
            tapImg.color = new Color(1f, 1f, 1f, 0f);      // WH: alpha 0 (was 0.01: a faint lighter box over the draw area); a Graphic still receives raycasts
            RectTransform tapRect = tapObj.GetComponent<RectTransform>();
            tapRect.anchorMin = new Vector2(0.05f, 0.14f);
            tapRect.anchorMax = new Vector2(0.95f, 0.72f);
            tapRect.offsetMin = Vector2.zero;
            tapRect.offsetMax = Vector2.zero;

            Button tapBtn = tapObj.GetComponent<Button>();
            tapBtn.targetGraphic = tapImg;
            tapBtn.transition = Selectable.Transition.None;
            tapBtn.onClick.AddListener(runner.RequestRevealNext);
            return tapBtn;
        }

        private static string FormatPackTitle(string skuId)
        {
            if (string.Equals(skuId, CollectionPackCatalog.SingleSigilSkuId, StringComparison.Ordinal))
                return StringTable.T("packopenoverlaypresenter.single_sigil_opened", "SINGLE SIGIL OPENED");
            if (string.Equals(skuId, CollectionPackCatalog.ScoutCacheSkuId, StringComparison.Ordinal))
                return StringTable.T("packopenoverlaypresenter.scout_cache_opened", "SCOUT CACHE OPENED");
            if (string.Equals(skuId, CollectionPackCatalog.WarbandCacheSkuId, StringComparison.Ordinal))
                return StringTable.T("packopenoverlaypresenter.warband_cache_opened", "WARBAND CACHE OPENED");
            if (string.Equals(skuId, CollectionPackCatalog.LegionCacheSkuId, StringComparison.Ordinal))
                return StringTable.T("packopenoverlaypresenter.legion_cache_opened", "LEGION CACHE OPENED");
            return StringTable.T("packopenoverlaypresenter.pack_opened", "PACK OPENED");
        }

        private static string FormatDrawKind(PackDrawKind kind) =>
            kind == PackDrawKind.High ? StringTable.T("packopenoverlaypresenter.high_pull", "High pull") : "Standard";

        private static string FormatRevealProgress(int revealed, int total)
        {
            if (total <= 0) return string.Empty;
            if (revealed >= total) return FormatRevealComplete(total);
            if (total == 1) return StringTable.T("packopenoverlaypresenter.card_revealed", "Card revealed");
            return $"Revealed {revealed} of {total} · {RevealTapHintCopy}";
        }

        private static string FormatRevealComplete(int total) =>
            total <= 1
                ? StringTable.T("packopenoverlaypresenter.card_locked_in_ready_for_collection", "Card locked in — ready for Collection")
                : $"All {total} cards revealed — ready for Collection";

        private static int OwnedCopyCount(PlayerProfile profile, string cardId)
        {
            if (profile == null || string.IsNullOrEmpty(cardId)) return 0;

            if (profile.UsesCollectionV1 && profile.cardProgression != null)
            {
                foreach (CardProgressionRecord record in profile.cardProgression)
                {
                    if (record != null && string.Equals(record.cardId, cardId, StringComparison.Ordinal))
                        return Mathf.Max(0, record.copyCount);
                }

                return 0;
            }

            if (profile.cardCollection == null) return 0;
            int count = 0;
            foreach (string id in profile.cardCollection)
            {
                if (string.Equals(id, cardId, StringComparison.Ordinal)) count++;
            }

            return count;
        }
    }
}
