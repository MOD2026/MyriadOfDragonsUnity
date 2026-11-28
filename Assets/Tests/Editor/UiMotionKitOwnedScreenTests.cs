using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public sealed class UiMotionKitOwnedScreenTests
    {
        private static void AssertBuiltScreen(GameObject canvas, params string[] primaryNames)
        {
            Assert.IsNotNull(canvas, "The real presenter did not build a canvas.");
            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            Assert.IsNotNull(canvasRect, "The real presenter canvas has no RectTransform.");
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            Button primary = canvas.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(button => primaryNames.Contains(button.name, StringComparer.Ordinal));
            Assert.IsNotNull(primary, "The real screen has no expected primary button: " + string.Join(", ", primaryNames));
            Assert.IsNotNull(primary.GetComponent<PressFeedback>(), primary.name + " lacks shared press feedback.");
            Assert.LessOrEqual(canvas.GetComponentsInChildren<GlowPulse>(true).Count(glow => glow.gameObject.activeInHierarchy), 2,
                "Only the primary action may glow.");
        }

        [Test] public void Shop_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302ShopHost");
            try { host.AddComponent<ShopPresenter>().Initialize(new PlayerProfile(), null); AssertBuiltScreen(GameObject.Find("ShopCanvas"), "Btn_Buy", "Btn_BuySlot"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Collection_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302CollectionHost");
            try { host.AddComponent<CollectionPresenter>().Initialize(null, null); AssertBuiltScreen(GameObject.Find("CollectionCanvas"), "Btn_Evolve"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Deck_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302DeckHost");
            try { host.AddComponent<DeckBuilderPresenter>().Initialize(null); AssertBuiltScreen(GameObject.Find("DeckBuilderCanvas"), "Btn_SaveFormation", "Btn_Confirm"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Events_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302EventsHost");
            try
            {
                host.AddComponent<EventsPresenter>().Initialize(null, (out string name, out string countdown) => { name = "EVENT"; countdown = "1d"; return true; }, null);
                AssertBuiltScreen(GameObject.Find("EventsCanvas"), "Btn_BattlePass", "Btn_RewardClaim_0");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Mail_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302MailHost");
            try { host.AddComponent<MailInboxPresenter>().Initialize(null); AssertBuiltScreen(GameObject.Find("MailInboxCanvas"), "Btn_MailClaim"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Social_BuildsPrimaryPressFeedbackWithoutGlow()
        {
            GameObject host = new GameObject("Wh302SocialHost");
            try { host.AddComponent<ChatSocialPresenter>().Initialize(null, null); AssertBuiltScreen(GameObject.Find("ChatSocialCanvas"), "Btn_Send", "Btn_ChatLang_all"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void Settings_BuildsPrimaryPressFeedbackWithoutGlow()
        {
            GameObject host = new GameObject("Wh302SettingsHost");
            try { host.AddComponent<SettingsPresenter>().Initialize(null); AssertBuiltScreen(GameObject.Find("SettingsCanvas"), "Btn_CopyDiagnostics", "Btn_ReplayTutorial"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test] public void BattlePass_BuildsPrimaryPressAndGlow()
        {
            GameObject host = new GameObject("Wh302BattlePassHost");
            try { host.AddComponent<BattlePassPresenter>().Initialize(null); AssertBuiltScreen(GameObject.Find("BattlePassCanvas"), "Btn_ClaimNext", "Btn_UnlockPremium"); }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
    }
}
