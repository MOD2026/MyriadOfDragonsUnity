using System;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 / UX91 panel 4 "Returning Player": the name of the account last played on this device, CONTINUE AS that name, or SWITCH ACCOUNT. No avatar medallion is drawn (the mock's
    /// medallion is painted art outside the LoginOnboarding3DV1 kit); the name is shown as text. The name is passed in; this screen never reads or writes the save.</summary>
    public sealed class LoginReturningPresenter : LoginModalBase
    {
        public const string CanvasName = "LoginReturningCanvas";
        public static string TitleCopy => StringTable.T("loginreturningpresenter.returning_player", "RETURNING PLAYER");
        public static string SubtitleCopy => StringTable.T("loginreturningpresenter.welcome_back", "WELCOME BACK");
        public static string LastPlayedCopy => StringTable.T("loginreturningpresenter.last_played_on_this_device", "LAST PLAYED ON THIS DEVICE");
        public static string SwitchLabel => StringTable.T("loginreturningpresenter.switch_account", "SWITCH ACCOUNT");

        public const int MaxNameChars = 14;

        /// <summary>CONTINUE AS plus the name in capitals; a name longer than <see cref="MaxNameChars"/> is cut and ends with an ellipsis so the label stays on one line.</summary>
        public static string ContinueLabel(string name)
        {
            string n = string.IsNullOrWhiteSpace(name) ? StringTable.T("loginreturningpresenter.player", "PLAYER") : name.Trim().ToUpperInvariant();
            if (n.Length > MaxNameChars) n = n.Substring(0, MaxNameChars - 1).TrimEnd() + "…";
            return StringTable.F("loginreturningpresenter.continue_as", "CONTINUE AS {0}", n);
        }

        public static string LoadProgressLabel => StringTable.T("loginreturningpresenter.load_my_progress", "LOAD MY PROGRESS");

        /// <summary>onLoadProgress: when given, a LOAD MY PROGRESS action is drawn under SWITCH ACCOUNT (the cloud holds progress this device does not). Not wired yet: the Returning screen is not in the login flow.</summary>
        public static LoginReturningPresenter Show(GameObject host, string displayName, Action onContinue, Action onSwitch, Action onLoadProgress = null)
        {
            var p = host.AddComponent<LoginReturningPresenter>();
            p.Build(displayName, onContinue, onSwitch, onLoadProgress);
            return p;
        }

        private void Build(string displayName, Action onContinue, Action onSwitch, Action onLoadProgress)
        {
            BuildShell(CanvasName, SceneHeroCloak);
            float y = Title(TitleCopy, SubtitleCopy) + 2f;
            string name = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName.Trim();
            const float mw = 120f;
            AddMedallion("Medallion", Usable.x + (Usable.width - mw) * 0.5f, y, mw);
            float y2 = y + mw * 451f / 432f + 4f;
            Login3D.Label(Root, "PlayerName", name, Usable.x, y2, Usable.width, 52f, 36, Login3D.Gold, true);
            Login3D.Label(Root, "LastPlayed", LastPlayedCopy, Usable.x, y2 + 52f, Usable.width, 30f, 22, Login3D.Dim, false);
            const float bw = 600f, bh = bw * 176f / 733f;      // wide enough for the longest label on one line
            Button cont = Login3D.Primary(Root, "Btn_Continue", ContinueLabel(name), Usable.x + (Usable.width - bw) * 0.5f, y2 + 84f, bw, () => onContinue?.Invoke());
            Text cl = cont.GetComponentInChildren<Text>();
            if (cl != null) { cl.resizeTextForBestFit = false; cl.fontSize = 26; cl.horizontalOverflow = HorizontalWrapMode.Overflow; cl.verticalOverflow = VerticalWrapMode.Overflow; }
            TextAction("Btn_Switch", SwitchLabel, Usable.x + Usable.width * 0.5f, y2 + 84f + bh + 8f, 300f, () => onSwitch?.Invoke());
            if (onLoadProgress != null) TextAction("Btn_LoadProgress", LoadProgressLabel, Usable.x + Usable.width * 0.5f, y2 + 84f + bh + 56f, 360f, () => onLoadProgress());
        }
    }
}
