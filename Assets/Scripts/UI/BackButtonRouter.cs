using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    public enum BackScreenKind { Startup, Home, Leaf, Popup, Battle }
    public enum BackAction { None, CloseTopmost, ShowQuitConfirm, QuitNow, HideQuitConfirm }

    /// <summary>
    /// CR-398: the Android Back button (Escape on Android) as plain, testable rules. The screen state decides the action:
    /// startup landing / consent: nothing; Home: a small "Quit the game?" confirm, and a second Back within <see cref="QuitWindowSeconds"/> (or its YES button) quits;
    /// any leaf screen or popup: that screen's own Back / close control (the shared <see cref="UiBackButton"/>, so the opener stack the Home presenter keeps still returns to the opener);
    /// a battle: nothing here, because GameBootstrap.HandleBackKey already owns the "Leave battle?" confirm and its forfeit rules.
    /// No Unity objects.
    /// </summary>
    public sealed class BackButtonRouter
    {
        public const float QuitWindowSeconds = 2f;
        private float _armedAt = float.NegativeInfinity;

        /// <summary>True from the first Back on Home until the confirm is dismissed or the app quits.</summary>
        public bool QuitConfirmShowing { get; private set; }

        public BackAction Decide(BackScreenKind screen, float now)
        {
            if (screen != BackScreenKind.Home)
            {
                bool wasShowing = QuitConfirmShowing;
                QuitConfirmShowing = false;
                switch (screen)
                {
                    case BackScreenKind.Startup: return BackAction.None;
                    case BackScreenKind.Battle: return BackAction.None;      // GameBootstrap.HandleBackKey owns the Leave-battle confirm
                    default: return wasShowing ? BackAction.HideQuitConfirm : BackAction.CloseTopmost;
                }
            }
            if (QuitConfirmShowing)
            {
                if (now - _armedAt <= QuitWindowSeconds) { QuitConfirmShowing = false; return BackAction.QuitNow; }
                QuitConfirmShowing = false;      // too late: a Back after the window just dismisses the confirm
                return BackAction.HideQuitConfirm;
            }
            QuitConfirmShowing = true; _armedAt = now;
            return BackAction.ShowQuitConfirm;
        }

        /// <summary>The YES button of the confirm: always quits.</summary>
        public BackAction YesPressed() { QuitConfirmShowing = false; return BackAction.QuitNow; }

        /// <summary>The NO button (or a tap outside): dismisses the confirm.</summary>
        public BackAction NoPressed() { QuitConfirmShowing = false; return BackAction.HideQuitConfirm; }

        public void Reset() { QuitConfirmShowing = false; _armedAt = float.NegativeInfinity; }

        // ------------------------------------------------------------------ classifying the screen from canvas names (pure)
        public static readonly string[] StartupCanvasNames = { "StartupSoftLandingCanvas", "LoginWelcomeCanvas", "StartupConsentCanvas", "StartupConsentPopup" };
        public static readonly string[] HomeCanvasNames = { "EmpireCanvas", "HomePageCanvas" };
        public static readonly string[] BackButtonNames = { UiBackButton.DefaultName, "BackButton", "Btn_Close", "Btn_ExitPuzzles", "Btn_StoreBack", "Btn_Level2Back",
            // CR-574 (P574): back / close controls that the list missed, so Escape on those screens used to read as Home and arm the quit confirm: the Deck Builder / Formation / Cards rail Back, the building detail sheets' Btn_Return,
            // the Frontier world-map close, the Guild tile panel close and the Frontier minigame close
            "Btn_Back_Rail", "Btn_Return", "Btn_MapClose", "Btn_TilePanelClose", "Btn_CloseMinigamePlaySurface" };
        public const string QuitConfirmCanvasName = "QuitConfirmCanvas";

        public static bool IsBackButtonName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string n in BackButtonNames) if (n == name) return true;
            return false;
        }

        /// <summary>CR-400 guard: canvases whose presenter reads Escape itself (ChatSocialPresenter.Update). The router never acts on top of them, so one press is never handled twice even when the handler closes nothing the signature can see.</summary>
        public static readonly string[] SelfHandledEscapeCanvasNames = { "ChatSocialCanvas" };

        public static bool SelfHandlesEscape(string canvasName)
        {
            if (string.IsNullOrEmpty(canvasName)) return false;
            foreach (string n in SelfHandledEscapeCanvasNames) if (n == canvasName) return true;
            return false;
        }

        public static bool IsPopupName(string canvasName) =>
            !string.IsNullOrEmpty(canvasName) && (canvasName.Contains("Popup") || canvasName.Contains("Modal") || canvasName.Contains("Dialog") || canvasName.Contains("Confirm"));

        /// <summary>The screen kind of the topmost canvas that carries a Back/close control (or none): what the Back key should act on.</summary>
        public static BackScreenKind Classify(bool battleOnScreen, string topCanvasName, bool anyStartupUp, bool hasBackControl, bool modalWithoutControl = false)
        {
            if (battleOnScreen) return BackScreenKind.Battle;
            if (anyStartupUp) return BackScreenKind.Startup;
            if (modalWithoutControl) return BackScreenKind.Popup;      // CR-400 guard: a popup with no Back/close control swallows the key (a no-op), it never acts on the screen underneath or arms the quit confirm
            if (string.IsNullOrEmpty(topCanvasName)) return BackScreenKind.Home;
            foreach (string h in HomeCanvasNames) if (h == topCanvasName) return BackScreenKind.Home;
            if (!hasBackControl) return BackScreenKind.Home;
            return IsPopupName(topCanvasName) ? BackScreenKind.Popup : BackScreenKind.Leaf;
        }

        /// <summary>A change of this value between the start and the end of a frame in which Escape was pressed means another handler (chat, login modal, story, build mode) already acted, so the router must not act twice.</summary>
        public static int Signature(IEnumerable<int> activeCanvasIds, bool battleOnScreen)
        {
            unchecked
            {
                int h = battleOnScreen ? 17 : 13, n = 0;
                if (activeCanvasIds != null) foreach (int id in activeCanvasIds) { h = h * 31 + id; n++; }
                return h * 31 + n;
            }
        }
    }

    /// <summary>Runs first in the frame: remembers the canvas signature on the frame Escape goes down, before any other handler reacts.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class BackButtonEarlyProbe : MonoBehaviour
    {
        public int SignatureAtFrameStart; public int Frame = -1;
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) { SignatureAtFrameStart = BackButtonDriver.CurrentSignature(); Frame = Time.frameCount; }
        }
    }

    /// <summary>
    /// CR-398: the one global Back handler. It reads Escape (Android maps Back to it) LAST in the frame; the plain rules live in <see cref="BackButtonRouter"/>.
    /// Reuses what exists: the shared UiBackButton on every leaf screen (its click already pops the Home presenter's opener stack), the battle's own HandleBackKey,
    /// and the screens that read Escape themselves (the signature check stops a double action).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class BackButtonDriver : MonoBehaviour
    {
        public static BackButtonDriver Instance { get; private set; }
        public readonly BackButtonRouter Router = new BackButtonRouter();
        /// <summary>The quit itself (replaceable in tests).</summary>
        public static Action QuitAction = () => { Application.Quit(); };
        private BackButtonEarlyProbe _probe; private Canvas _confirm;

        public static void EnsureRunner()
        {
            if (!Application.isPlaying || Instance != null) return;
            var go = new GameObject("BackButtonDriver"); DontDestroyOnLoad(go);
            go.AddComponent<BackButtonDriver>();
        }

        private void Awake() { Instance = this; _probe = gameObject.AddComponent<BackButtonEarlyProbe>(); }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public static int CurrentSignature()
        {
            var ids = new List<int>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c != null && c.isActiveAndEnabled && c.gameObject.activeInHierarchy) ids.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(c.gameObject));
            ids.Sort();
            return BackButtonRouter.Signature(ids, GameBootstrap.Instance != null && GameBootstrap.Instance.IsBattleOnScreen);
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            if (_probe != null && _probe.Frame == Time.frameCount && _probe.SignatureAtFrameStart != CurrentSignature()) return;      // someone else already handled this press
            HandleBack();
        }

        /// <summary>One Back press (also the seam for a test or a hardware-back event).</summary>
        public BackAction HandleBack()
        {
            Button target = FindTopmostBackControl(out string canvasName, out bool modalWithoutControl);
            if (BackButtonRouter.SelfHandlesEscape(canvasName)) return BackAction.None;      // the screen reads Escape itself
            bool anyStartup = false;
            foreach (string n in BackButtonRouter.StartupCanvasNames) { GameObject g = GameObject.Find(n); if (g != null && g.activeInHierarchy) { anyStartup = true; break; } }
            if (StartupSoftLandingPresenter.IsUp) anyStartup = true;
            bool battle = GameBootstrap.Instance != null && GameBootstrap.Instance.IsBattleOnScreen;
            BackScreenKind kind = BackButtonRouter.Classify(battle, canvasName, anyStartup, target != null, modalWithoutControl);
            BackAction action = Router.Decide(kind, Time.unscaledTime);
            Apply(action, target);
            return action;
        }

        private void Apply(BackAction action, Button target)
        {
            switch (action)
            {
                case BackAction.CloseTopmost: if (target != null && target.interactable) target.onClick.Invoke(); break;
                case BackAction.ShowQuitConfirm: ShowConfirm(true); break;
                case BackAction.HideQuitConfirm: ShowConfirm(false); break;
                case BackAction.QuitNow: ShowConfirm(false); QuitAction?.Invoke(); break;
            }
        }

        /// <summary>The Back/close control of the topmost active canvas that has one (highest sorting order; the last such control in hierarchy order).</summary>
        public static Button FindTopmostBackControl(out string canvasName) => FindTopmostBackControl(out canvasName, out _);

        public static Button FindTopmostBackControl(out string canvasName, out bool modalWithoutControl)
        {
            canvasName = null; modalWithoutControl = false; Button best = null; int bestOrder = int.MinValue;
            int modalOrder = int.MinValue;      // the highest sorting order of an active popup/modal canvas that has no Back/close control
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (c == null || !c.gameObject.activeInHierarchy || c.name == BackButtonRouter.QuitConfirmCanvasName) continue;
                if (c.sortingOrder < bestOrder) continue;
                Button found = null;
                foreach (Button b in c.GetComponentsInChildren<Button>(false)) if (b != null && b.interactable && BackButtonRouter.IsBackButtonName(b.name)) found = b;
                bool isHome = Array.IndexOf(BackButtonRouter.HomeCanvasNames, c.name) >= 0;
                if (found == null && !isHome) { if (BackButtonRouter.IsPopupName(c.name) && c.sortingOrder > modalOrder) modalOrder = c.sortingOrder; continue; }
                if (c.sortingOrder == bestOrder && best != null && found == null) continue;
                best = found; bestOrder = c.sortingOrder; canvasName = c.name;
            }
            modalWithoutControl = modalOrder != int.MinValue && modalOrder >= bestOrder;
            return best;
        }

        // ------------------------------------------------------------------ the small confirm
        private void ShowConfirm(bool show)
        {
            if (!show) { if (_confirm != null) _confirm.gameObject.SetActive(false); return; }
            if (_confirm == null) BuildConfirm();
            _confirm.gameObject.SetActive(true); _confirm.transform.SetAsLastSibling();
        }

        private void BuildConfirm()
        {
            _confirm = UISharedFoundation.CreateScreenCanvas(BackButtonRouter.QuitConfirmCanvasName, new Vector2(1920f, 1080f));
            _confirm.sortingOrder = 900; DontDestroyOnLoad(_confirm.gameObject);
            Transform root = _confirm.transform;
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)); dim.transform.SetParent(root, false);
            Image dimImg = dim.GetComponent<Image>(); dimImg.color = new Color(0f, 0f, 0f, 0.6f);
            var dr = dim.GetComponent<RectTransform>(); dr.anchorMin = Vector2.zero; dr.anchorMax = Vector2.one; dr.offsetMin = dr.offsetMax = Vector2.zero;
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(root, false);
            panel.GetComponent<Image>().color = new Color(0.10f, 0.09f, 0.08f, 0.97f);
            var pr = panel.GetComponent<RectTransform>(); pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(760f, 360f);
            Text title = UISharedFoundation.CreateText(panel.transform, "Title", StringTable.T("backbutton.quit_title", "Quit the game?"), UITextRole.Title, TextAnchor.MiddleCenter, Color.white, true, new Vector2(700f, 90f));
            title.rectTransform.anchoredPosition = new Vector2(0f, 90f);
            Text hint = UISharedFoundation.CreateText(panel.transform, "Hint", StringTable.T("backbutton.quit_hint", "Press Back again to quit."), UITextRole.Body, TextAnchor.MiddleCenter, new Color(0.9f, 0.85f, 0.75f), true, new Vector2(700f, 50f));
            hint.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            Button yes = UISharedFoundation.CreateButton(panel.transform, "Btn_QuitYes", StringTable.T("backbutton.yes", "YES"), new Vector2(260f, 84f), UIFrozenTokens.ColorAccentEmerald, () => Apply(Router.YesPressed(), null), null, true);
            yes.GetComponent<RectTransform>().anchoredPosition = new Vector2(-160f, -100f);
            Button no = UISharedFoundation.CreateButton(panel.transform, "Btn_QuitNo", StringTable.T("backbutton.no", "NO"), new Vector2(260f, 84f), UIFrozenTokens.ColorHeader, () => Apply(Router.NoPressed(), null), null, true);
            no.GetComponent<RectTransform>().anchoredPosition = new Vector2(160f, -100f);
        }
    }
}
