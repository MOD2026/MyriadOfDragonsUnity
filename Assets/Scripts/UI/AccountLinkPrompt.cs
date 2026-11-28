using System;
using System.Collections.Generic;
using MyriadOfDragons.Account;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-53 / LOGIN-3 (UX83_LinkAccount on the LoginOnboarding3DV1 kit): the "link your account" prompt for a player who is playing as a guest. It offers only the providers
    /// <see cref="LoginProviderConfig.Offered"/> returns (configured AND integrated); with none it shows nothing at all (no screen, no "unavailable" text). A provider tap runs the real flow
    /// (age and terms if not yet answered, then the link, the Link Your Progress choice if that provider already belongs to another player). NOT NOW is always visible.
    /// Already-linked players see that state instead of the choices.</summary>
    public sealed class AccountLinkPrompt : MonoBehaviour
    {
        public static string NotNowLabel => StringTable.T("accountlinkprompt.continue_as_guest", "CONTINUE AS GUEST");
        public static string AlreadyLinkedCopy => StringTable.T("accountlinkprompt.account_already_linked", "Account already linked");
        public static string BenefitCopy => StringTable.T("accountlinkprompt.login_restores_your_identity_progres", "Login restores your identity; progress remains on this device for now.");
        public static string ContinueWithThisCopy => StringTable.T("accountlinkprompt.continue_with_this_account", "Continue with this account");
        public static string UseAnotherCopy => StringTable.T("accountlinkprompt.use_another_account", "Use another account");

        private GameObject _canvasObj;

        public GameObject CanvasObjectForTests => _canvasObj;

        public static bool IsAlreadyLinked()
        {
            try
            {
                var info = Unity.Services.Authentication.AuthenticationService.Instance.PlayerInfo;
                return info != null && info.Identities != null && info.Identities.Count > 0;
            }
            catch (Exception) { return false; }
        }

        /// <summary>Shows the prompt. <paramref name="providers"/> null = the real offered set. Returns null (and calls onClose) when there is nothing to offer and the player is not linked.</summary>
        public static AccountLinkPrompt Show(GameObject host, Action onClose, IReadOnlyList<AccountProvider> providers = null)
        {
            IReadOnlyList<AccountProvider> raw = providers ?? LoginProviderConfig.Offered();
            // WH-230: Facebook has no integrated SDK in this beta. Keep it out of the Clean v2
            // account-link surface even if stale config or a test provider advertises it.
            var filtered = new List<AccountProvider>();
            foreach (AccountProvider provider in raw) if (provider != AccountProvider.Facebook) filtered.Add(provider);
            IReadOnlyList<AccountProvider> offered = filtered;
            if ((offered.Count == 0 || !LoginFlow.AccountsAllowed) && !IsAlreadyLinked()) { onClose?.Invoke(); return null; }      // nothing to offer, or under the minimum age: no screen
            var p = host.AddComponent<AccountLinkPrompt>();
            p.Build(host, offered, onClose);
            return p;
        }

        private void Build(GameObject host, IReadOnlyList<AccountProvider> offered, Action onClose)
        {
            Canvas canvas = UISharedFoundation.CreateScreenCanvas("AccountLinkCanvas", new Vector2(1920, 1080));
            _canvasObj = canvas.gameObject;
            canvas.sortingOrder = 160;
            CinzelScreenSkin.Attach(_canvasObj);
            Image dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(_canvasObj.transform, false);
            UISharedFoundation.StretchFull(dim.rectTransform);
            dim.color = new Color(0f, 0f, 0f, 0.78f);

            Transform r = _canvasObj.transform;
            const float fx = 440f, fy = 40f, fw = 1040f, fh = 1000f;
            Login3D.Frame(r, "LinkPanel", fx, fy, fw, fh);
            Rect c = Login3D.Usable(fx, fy, fw, fh);
            Login3D.Label(r, "Title", StringTable.T("accountlinkprompt.link_your_account", "LINK YOUR ACCOUNT"), c.x, c.y, c.width, 50f, 32, Login3D.Gold, true);
            Login3D.Rule(r, "TitleRule", c.x + c.width * 0.3f, c.y + 54f, c.width * 0.4f);
            Login3D.Label(r, "Benefit", BenefitCopy, c.x, c.y + 96f, c.width, 60f, 22, Login3D.Ivory, false);      // R4: below the ornament rule (it crossed the subtitle)

            var client = new UnityAccountAuthClient();
            float y = c.y + 190f;
            if (IsAlreadyLinked())
            {
                // LOGIN-4: the linked providers, each with UNLINK (App Store 5.1.1(v): revoke a social login from inside the app), then Continue and, when there is room, Use another account.
                List<AccountProvider> linked = AccountIdentities.Linked();
                Login3D.Label(r, "Linked", AlreadyLinkedCopy, c.x, y, c.width, 44f, 28, Login3D.Gold, true);
                float ry = y + 52f;
                for (int i = 0; i < linked.Count; i++)
                {
                    AccountProvider lp = linked[i];
                    Login3D.Label(r, "Row_" + lp, LoginFlow.PlainNameFor(lp), c.x + 60f, ry, 300f, 44f, 26, Login3D.Ivory, false, TextAnchor.MiddleLeft);
                    Button ub = Guild3D.PieceButton(r, "Btn_Unlink_" + lp, Login3D.Kit, "Rule_Or", c.x + c.width - 260f, ry, 200f, 44f,
                        () => { Close(); LoginFlowController.BeginUnlink(host, lp, linked.Count == 1, client, onClose); });
                    UiHitArea.Ensure(ub);
                    ub.GetComponent<Image>().sprite = null; ub.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);
                    Login3D.Label(ub.transform, "Text", StringTable.T("accountlinkprompt.unlink", "UNLINK"), 0f, 0f, 200f, 44f, 22, Login3D.Red, true);
                    ry += 52f;
                }
                const float bw = 380f, bh = bw * 176f / 733f;
                float bx = c.x + (c.width - bw) * 0.5f;
                ry += 8f;
                Login3D.Primary(r, "Btn_" + ContinueWithThisCopy.Replace(" ", ""), ContinueWithThisCopy.ToUpperInvariant(), bx, ry, bw, () => { Close(); onClose?.Invoke(); });
                ry += bh + 8f;
                if (offered.Count > 0 && ry + bh <= c.y + 490f)
                    Login3D.Primary(r, "Btn_" + UseAnotherCopy.Replace(" ", ""), UseAnotherCopy.ToUpperInvariant(), bx, ry, bw,
                        () => { Close(); LoginFlowController.Begin(host, offered, client, LoginProviderConfig.TokenSource, onClose); });
            }
            else
            {
                const float pw = 560f, ph = pw * 131f / 713f;      // the Provider_Frame_* kit as on the Welcome screen: wide enough for the store wording on one line
                for (int i = 0; i < offered.Count; i++)
                {
                    AccountProvider provider = offered[i];
                    LoginWelcomePresenter.AddProviderButton(r, provider, c.x + (c.width - pw) * 0.5f, y, pw,
                        () => { Close(); LoginFlowController.BeginWith(host, provider, offered, client, LoginProviderConfig.TokenSource, onClose); });
                    y += ph + 4f;
                }
            }
            Button notNow = Guild3D.PieceButton(r, "Btn_" + NotNowLabel.Replace(" ", ""), Login3D.Kit, "Rule_Or", c.x + c.width * 0.5f - 180f, c.y + 520f, 360f, 40f, () => { Close(); onClose?.Invoke(); });
            UiHitArea.Ensure(notNow);
            notNow.GetComponent<Image>().sprite = null; notNow.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.004f);
            Login3D.Label(notNow.transform, "Text", NotNowLabel, 0f, 0f, 360f, 40f, 22, Login3D.Ivory, true);      // 360 px wide: CONTINUE AS GUEST on one line
        }

        private void Close()
        {
            if (_canvasObj != null) { _canvasObj.SetActive(false); if (Application.isPlaying) Destroy(_canvasObj); else DestroyImmediate(_canvasObj); _canvasObj = null; }
            Destroy(this);
        }
    }
}
