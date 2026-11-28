using System;
using System.Collections.Generic;
using MyriadOfDragons.Account;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 1 "Welcome". One button per OFFERED provider, in policy order (Apple, Google, Facebook, Email), then PLAY AS GUEST (guest first, link later) and the Terms and
    /// Privacy line. A provider that is not configured has no button and no text anywhere. Copy follows the approved mock; ST wording is pending.</summary>
    public sealed class LoginWelcomePresenter : LoginModalBase
    {
        public const string CanvasName = "LoginWelcomeCanvas";
        public static string TitleCopy => StringTable.T("loginwelcomepresenter.welcome", "WELCOME");
        public static string SubtitleCopy => StringTable.T("loginwelcomepresenter.sign_in_to_continue", "SIGN IN TO CONTINUE");
        public static string GuestLabel => StringTable.T("loginwelcomepresenter.play_as_guest", "PLAY AS GUEST");
        public static string TermsCopy => StringTable.T("loginwelcomepresenter.by_continuing_you_agree_to_our_terms", "By continuing, you agree to our Terms of Service and Privacy Policy.");

        private Action<AccountProvider> _onProvider;
        private Action _onGuest;
        private Text _status;

        public static LoginWelcomePresenter Show(GameObject host, IReadOnlyList<AccountProvider> offered, Action<AccountProvider> onProvider, Action onGuest)
        {
            var p = host.AddComponent<LoginWelcomePresenter>();
            p._onProvider = onProvider; p._onGuest = onGuest;
            p.Build(offered);
            return p;
        }

        /// <summary>One provider button on the kit plate for its type (Facebook, Email, otherwise the "Third" plate with a letter glyph). Shared with the link prompt.</summary>
        public static Button AddProviderButton(Transform root, AccountProvider provider, float x, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            // GUI-172: Apple, Google and Facebook have their own frames (the logo window stays EMPTY until the owner supplies the official logos); text in text_window, store wording, one line.
            // Email has no frame in the cut (Wave 2): it keeps the kit's Email plate.
            if (provider == AccountProvider.Email)
            {
                Button eb = Login3D.Provider(root, "Btn_" + provider, "Button_Provider_Email_Normal", LoginFlow.LabelFor(provider), x, y, w, onClick);
                return eb;
            }
            string piece = "Provider_Frame_" + provider;
            Button b = Guild3D.PieceButton(root, "Btn_" + provider, Login3D.Kit, piece, x, y, w, w * 131f / 713f, onClick);
            bool dark = provider != AccountProvider.Facebook;      // Apple (cream) and Google (white) frames take dark text; Facebook (blue) takes light
            Text label = Guild3D.Field(b.GetComponent<Image>(), Login3D.Kit, piece, "text_window", LoginFlow.LabelFor(provider), 22, dark ? new Color(0.13f, 0.10f, 0.07f) : Login3D.Ivory, true, TextAnchor.MiddleCenter, "Text");
            label.resizeTextForBestFit = false; label.fontSize = 22; label.horizontalOverflow = HorizontalWrapMode.Overflow; label.verticalOverflow = VerticalWrapMode.Overflow;
            // R4: the logo disc was an empty circle. Until the official logos are supplied it carries the provider's initial (a plain letter, not a brand mark).
            string glyph = provider == AccountProvider.Google ? "G" : provider == AccountProvider.Facebook ? "f" : provider == AccountProvider.Apple ? "A" : string.Empty;
            if (glyph.Length > 0)
            {
                Text gt = Guild3D.Field(b.GetComponent<Image>(), Login3D.Kit, piece, "logo_window", glyph, 40, dark ? new Color(0.13f, 0.10f, 0.07f) : Login3D.Ivory, true, TextAnchor.MiddleCenter, "LogoGlyph");
                gt.resizeTextForBestFit = false; gt.fontSize = 40; gt.raycastTarget = false;
            }
            return b;
        }

        /// <summary>The line under the buttons after a failed attempt (empty clears it).</summary>
        public void SetStatus(string text)
        {
            if (_status == null) return;
            bool has = !string.IsNullOrEmpty(text);
            _status.text = has ? text : TermsCopy;
            _status.color = has ? Login3D.Red : Login3D.Dim;
        }

        private void Build(IReadOnlyList<AccountProvider> offered)
        {
            BuildShell(CanvasName, SceneCastleMoon);
            float y = Title(TitleCopy, SubtitleCopy) + 4f;
            float pw = 560f, ph = pw * 131f / 713f;      // the plate's label window is a fixed share of its width, so a wide plate holds the full store wording on two lines
            for (int i = 0; i < offered.Count; i++)
            {
                AccountProvider provider = offered[i];
                AddProviderButton(Root, provider, Usable.x + (Usable.width - pw) * 0.5f, y, pw, () => _onProvider?.Invoke(provider));
                y += ph + 4f;
            }
            TextAction("Btn_PlayAsGuest", GuestLabel, Usable.x + Usable.width * 0.5f, y + 2f, 260f, () => _onGuest?.Invoke());
            // one footer line: the Terms and Privacy sentence, replaced by a red status line after a failed attempt
            // 18 px (the one sub-22 line, owner/CC13 MT-7), two centred lines inside the scrim: the scrim spans Usable.x-36 .. +72, so 40 px side margins
            _status = Guild3D.Label(Root, "Footer", TermsCopy, Usable.x - 36f + 40f, Usable.y + Usable.height - 46f, Usable.width + 72f - 80f, 46f, 18, Login3D.Dim, false);
            _status.resizeTextForBestFit = false; _status.fontSize = 18; _status.horizontalOverflow = HorizontalWrapMode.Wrap; _status.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }
}
