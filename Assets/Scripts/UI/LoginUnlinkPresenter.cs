using System;
using MyriadOfDragons.Account;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-4: the Unlink confirm (App Store 5.1.1(v): "a mechanism to revoke social network credentials and disable data access between the app and the social network from within the app").
    /// One provider at a time. It states what changes (that provider can no longer sign in; progress on this device stays; it can be linked again) and, when this is the player's ONLY linked sign-in,
    /// that losing the device then means losing the account. The screen only reports the choice; <see cref="LoginFlowController.BeginUnlink"/> runs the service call. Not in the UX91 mock: it reuses the
    /// Sign Out panel's layout on the same kit.</summary>
    public sealed class LoginUnlinkPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginUnlinkCanvas";
        public static string UnlinkLabel => StringTable.T("loginunlinkpresenter.unlink", "UNLINK");
        public static string CancelLabel => StringTable.T("loginunlinkpresenter.cancel", "CANCEL");

        public static string TitleCopy(AccountProvider p) => StringTable.F("loginunlinkpresenter.unlink_720", "UNLINK {0}", LoginFlow.PlainNameFor(p).ToUpperInvariant());
        public static string QuestionCopy(AccountProvider p) => StringTable.F("loginunlinkpresenter.unlink_your", "Unlink your {0} account?", LoginFlow.PlainNameFor(p));
        public static string BodyCopy(AccountProvider p) => StringTable.F("loginunlinkpresenter.you_will_no_longer_be_able_to_sign_i", "You will no longer be able to sign in with {0}. Progress on this device stays. You can link it again later.", LoginFlow.PlainNameFor(p));
        public static string OnlySignInCopy => StringTable.T("loginunlinkpresenter.this_is_your_only_linked_sign_in_if", "This is your only linked sign-in. If you lose this device you will not be able to restore this account.");

        private Text _status;

        public static LoginUnlinkPresenter Show(GameObject host, AccountProvider provider, bool isOnlyLinked, Action onUnlink, Action onCancel)
        {
            var p = host.AddComponent<LoginUnlinkPresenter>();
            p.Build(provider, isOnlyLinked, onUnlink, onCancel);
            return p;
        }

        /// <summary>The line under the buttons after a failed attempt.</summary>
        public void SetStatus(string text) { if (_status != null) _status.text = text ?? string.Empty; }

        private void Build(AccountProvider provider, bool isOnlyLinked, Action onUnlink, Action onCancel)
        {
            BuildShell(CanvasName);
            float y = Title(TitleCopy(provider));
            Login3D.Label(Root, "Question", QuestionCopy(provider), Usable.x, y, Usable.width, 44f, 28, Login3D.Ivory, true);
            Login3D.Label(Root, "Body", BodyCopy(provider), Usable.x, y + 50f, Usable.width, 96f, 22, Login3D.Dim, false);
            if (isOnlyLinked) Login3D.Label(Root, "OnlySignIn", OnlySignInCopy, Usable.x, y + 150f, Usable.width, 84f, 22, Login3D.Red, false);
            _status = Login3D.Label(Root, "Status", string.Empty, Usable.x, y + 236f, Usable.width, 28f, 22, Login3D.Red, false);
            Login3D.Primary(Root, "Btn_Unlink", UnlinkLabel, Usable.x + 100f, y + 270f, Usable.width - 200f, () => onUnlink?.Invoke());
            TextAction("Btn_Cancel", CancelLabel, Usable.x + Usable.width * 0.5f, y + 392f, 220f, () => { Close(); onCancel?.Invoke(); });
        }
    }
}
