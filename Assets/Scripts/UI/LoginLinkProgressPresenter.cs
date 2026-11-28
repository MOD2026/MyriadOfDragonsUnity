using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 5 "Link Your Progress": shown when the chosen provider already belongs to another player (AccountAlreadyLinked). Two choices: LINK THIS ACCOUNT TO MY PROGRESS
    /// (force-link: the provider moves to this player) or USE THE OTHER ACCOUNT (switch to that player; this guest's progress stays on the device). The note states that accounts are never merged.</summary>
    public sealed class LoginLinkProgressPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginLinkProgressCanvas";
        public static string TitleCopy => StringTable.T("loginlinkprogresspresenter.link_your_progress", "LINK YOUR PROGRESS");
        public static string BodyCopy => StringTable.T("loginlinkprogresspresenter.we_found_another_account_what_would", "We found another account. What would you like to do?");
        public static string LinkLabel => StringTable.T("loginlinkprogresspresenter.link_this_account_to_my_progress", "LINK THIS ACCOUNT TO MY PROGRESS");
        public static string LinkHint => StringTable.T("loginlinkprogresspresenter.keep_playing_with_my_existing_progre", "Keep playing with my existing progress.");
        public static string UseOtherLabel => StringTable.T("loginlinkprogresspresenter.use_the_other_account", "USE THE OTHER ACCOUNT");
        public static string UseOtherHint => StringTable.T("loginlinkprogresspresenter.start_fresh_with_this_account_instea", "Start fresh with this account instead.");
        public static string NoteCopy => StringTable.T("loginlinkprogresspresenter.progress_from_one_account_can_only_b", "Progress from one account can only be linked once. You won't be able to merge accounts later.");

        public static LoginLinkProgressPresenter Show(GameObject host, Action onLinkThis, Action onUseOther)
        {
            var p = host.AddComponent<LoginLinkProgressPresenter>();
            p.Build(onLinkThis, onUseOther);
            return p;
        }

        private void Build(Action onLinkThis, Action onUseOther)
        {
            BuildShell(CanvasName, SceneBridgeNight);
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Body", BodyCopy, Usable.x, y, Usable.width, 56f, 22, Login3D.Ivory, false);
            const float bw = 480f;
            float bx = Usable.x + (Usable.width - bw) * 0.5f;
            y += 60f;
            Login3D.Primary(Root, "Btn_LinkThis", LinkLabel, bx, y, bw, () => onLinkThis?.Invoke());
            Login3D.Label(Root, "LinkHint", LinkHint, Usable.x, y + 118f, Usable.width, 30f, 22, Login3D.Dim, false);
            y += 150f;
            Login3D.Primary(Root, "Btn_UseOther", UseOtherLabel, bx, y, bw, () => onUseOther?.Invoke());
            Login3D.Label(Root, "UseOtherHint", UseOtherHint, Usable.x, y + 118f, Usable.width, 30f, 22, Login3D.Dim, false);
            Login3D.Label(Root, "Note", NoteCopy, Usable.x - 40f, Usable.y + Usable.height - 50f, Usable.width + 80f, 50f, 22, Login3D.Dim, false);      // two lines, below the hint
        }
    }
}
