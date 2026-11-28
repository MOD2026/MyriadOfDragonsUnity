using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 6 "Sign Out": the confirm before <see cref="AccountSessionService.TryLogout"/> (which saves first). The warning states what the player loses by signing out.
    /// The screen only reports the choice; it does not sign out itself.</summary>
    public sealed class LoginSignOutPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginSignOutCanvas";
        public static string TitleCopy => StringTable.T("loginsignoutpresenter.sign_out", "SIGN OUT");
        public static string QuestionCopy => StringTable.T("loginsignoutpresenter.are_you_sure_you_want_to_sign_out", "Are you sure you want to sign out?");
        public static string WarningCopy => StringTable.T("loginsignoutpresenter.your_progress_on_this_device_stays_o", "Your progress on this device stays on this device and won't be available on your other accounts.");
        public static string SignOutLabel => StringTable.T("loginsignoutpresenter.sign_out", "SIGN OUT");
        public static string CancelLabel => StringTable.T("loginsignoutpresenter.cancel", "CANCEL");

        public static LoginSignOutPresenter Show(GameObject host, Action onSignOut, Action onCancel)
        {
            var p = host.AddComponent<LoginSignOutPresenter>();
            p.Build(onSignOut, onCancel);
            return p;
        }

        private void Build(Action onSignOut, Action onCancel)
        {
            BuildShell(CanvasName);
            float y = Title(TitleCopy) + 14f;
            Login3D.Label(Root, "Question", QuestionCopy, Usable.x, y, Usable.width, 44f, 28, Login3D.Ivory, true);
            Login3D.Label(Root, "Warning", WarningCopy, Usable.x, y + 56f, Usable.width, 100f, 22, Login3D.Dim, false);
            Login3D.Primary(Root, "Btn_SignOut", SignOutLabel, Usable.x + 70f, y + 180f, Usable.width - 140f, () => { Close(); onSignOut?.Invoke(); });
            TextAction("Btn_Cancel", CancelLabel, Usable.x + Usable.width * 0.5f, y + 330f, 220f, () => { Close(); onCancel?.Invoke(); });
        }
    }
}
