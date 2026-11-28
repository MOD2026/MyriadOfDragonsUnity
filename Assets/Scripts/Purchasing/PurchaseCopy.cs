using MyriadOfDragons.UI;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>MT-85: the player lines for a restore and for a purchase that is still being checked. Plain wording about what happened and what to do; never the words demo or unavailable.</summary>
    public static class PurchaseCopy
    {
        public static string RestoreLine(PurchaseOutcome outcome)
        {
            switch (outcome)
            {
                case PurchaseOutcome.Pending:
                    return StringTable.T("purchasecopy.restore_checking", "Some purchases are still being checked. They finish on their own once we can reach the store.");
                case PurchaseOutcome.Refunded:
                    return StringTable.T("purchasecopy.restore_refunded", "A refunded purchase was found and taken off your account.");
                case PurchaseOutcome.Failed:
                case PurchaseOutcome.Offline:
                    return StringTable.T("purchasecopy.restore_retry", "We could not restore your purchases. Check your connection and try again.");
                default:
                    return StringTable.T("purchasecopy.restore_done", "Your purchases are restored.");
            }
        }
    }
}
