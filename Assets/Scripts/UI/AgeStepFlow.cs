using System;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>Runs the date-of-birth step (the Create Account screen) on its own, for a player who tried to buy without ever giving a date of birth. Answered and old enough: onAnswered. Under the minimum age: the Account
    /// Restricted screen, no purchase. BACK closes with nothing stored.</summary>
    public static class AgeStepFlow
    {
        public static void Show(GameObject host, Action onAnswered)
        {
            LoginCreateAccountPresenter create = null;
            create = LoginCreateAccountPresenter.Show(host, (month, year) =>
            {
                AgeGate.TryAnswer(month, year, AgeGate.TrustedNowUtc());
                MyriadOfDragons.UI.StartupConsent.Set(true);
                create.Close();
                if (AgeGate.IsUnder13)
                {
                    LoginRestrictedPresenter restricted = null;
                    restricted = LoginRestrictedPresenter.Show(host, () => restricted.Close());
                }
                else onAnswered?.Invoke();
            }, () => create.Close());
        }
    }
}
