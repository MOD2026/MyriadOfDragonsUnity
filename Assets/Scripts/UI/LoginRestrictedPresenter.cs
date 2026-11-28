using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 7 "Account Restricted": shown when the date of birth is under the minimum age. OK returns the player to guest play with no account features. The copy does not
    /// state the threshold (neutral age gate).</summary>
    public sealed class LoginRestrictedPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginRestrictedCanvas";
        public static string TitleCopy => StringTable.T("loginrestrictedpresenter.account_restricted", "ACCOUNT RESTRICTED");
        public static string BodyCopy => StringTable.T("loginrestrictedpresenter.you_must_meet_the_minimum_age_requir", "You must meet the minimum age requirement to play this game.");
        public static string OkLabel => StringTable.T("loginrestrictedpresenter.ok", "OK");

        public static LoginRestrictedPresenter Show(GameObject host, Action onOk)
        {
            var p = host.AddComponent<LoginRestrictedPresenter>();
            p.Build(onOk);
            return p;
        }

        private void Build(Action onOk)
        {
            BuildShell(CanvasName);
            float y = Title(TitleCopy) + 40f;
            Login3D.Label(Root, "Body", BodyCopy, Usable.x, y, Usable.width, 110f, 28, Login3D.Ivory, false);
            Login3D.Primary(Root, "Btn_Ok", OkLabel, Usable.x + 150f, y + 170f, Usable.width - 300f, () => onOk?.Invoke());
        }
    }
}
