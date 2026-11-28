using System.Threading.Tasks;

namespace MyriadOfDragons.Purchasing
{
    /// <summary>Pulls the server's PAID Gems balance into the wallet after a purchase. The paid bucket is separate from the profile's free Gems (the profile is never overwritten); the wallet pill and the Shop header show the sum.</summary>
    public static class WalletRefresh
    {
        public static async Task RefreshAsync()
        {
            try { await WalletServices.Wallet.RefreshAsync(); } catch (System.Exception) { }
        }
    }
}
