using System;
using MyriadOfDragons.Social;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>MT-45: the community rules, shown once per account before the first chat post. I AGREE records the acceptance (<see cref="CommunityRulesGate"/>); NOT NOW closes it and leaves chat read-only.</summary>
    public sealed class CommunityRulesModal : StepModalBase
    {
        public const string CanvasName = "CommunityRulesCanvas";
        public static string TitleCopy => StringTable.T("communityrules.title", "COMMUNITY RULES");
        public static string RulesCopy => StringTable.T("communityrules.rules", "Be respectful: no harassment, hate or threats.\nNo spam, ads or scams.\nDo not share personal information.\nNo cheating or selling accounts.\nReport problems instead of retaliating.\nBreaking these rules can mute or ban your account.");
        public static string AgreeCopy => StringTable.T("communityrules.agree", "I AGREE");
        public static string DeclineCopy => StringTable.T("communityrules.decline", "NOT NOW");
        public static string ReadOnlyCopy => StringTable.T("communityrules.read_only", "Chat is read-only until you accept the community rules.");

        private Action _onAccepted, _onDeclined;

        public static CommunityRulesModal Show(GameObject host, Action onAccepted, Action onDeclined)
        {
            var m = host.AddComponent<CommunityRulesModal>();
            m._onAccepted = onAccepted; m._onDeclined = onDeclined;
            m.Begin(CanvasName, LoginModalBase.SceneHeroSunrise);
            m.Draw();
            return m;
        }

        private void Draw()
        {
            Reset();
            float y = Title(TitleCopy);
            Login3D.Label(Root, "Rules", RulesCopy, Usable.x, y + 6f, Usable.width, 300f, 22, Login3D.Ivory, false, TextAnchor.UpperLeft);
            float by = y + 330f;
            const float bw = 300f;
            Primary("Btn_Agree", AgreeCopy, by, bw, () => { CommunityRulesGate.Accept(); Action a = _onAccepted; Close(); a?.Invoke(); }, true, Usable.x + Usable.width * 0.5f - bw - 10f);
            Primary("Btn_Decline", DeclineCopy, by, bw, () => { CommunityRulesGate.Decline(); Action d = _onDeclined; Close(); d?.Invoke(); }, true, Usable.x + Usable.width * 0.5f + 10f);
        }
    }
}
