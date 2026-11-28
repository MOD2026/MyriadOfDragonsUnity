using System;
using System.Threading.Tasks;

namespace MyriadOfDragons.Account
{
    public enum AccountDeletionResult
    {
        Deleted,
        /// <summary>The server-side data deletion endpoint (BE-09) is not deployed: nothing was changed, nothing was called.</summary>
        NotAvailable,
        Failed
    }

    /// <summary>The client half of account deletion (docs/LOGIN_PLAN_2026-10-18.md section 6). AuthenticationService.DeleteAccountAsync removes only the Unity Authentication
    /// account; Cloud Save and feature records must be deleted by the BE endpoint first. Until that endpoint exists the service FAILS CLOSED: it calls nothing, so a player
    /// is never left with a half-deleted account. Flip ServerDataDeletionReady only when BE-09 is deployed and verified.</summary>
    public static class AccountDeletionService
    {
        public const bool ServerDataDeletionReady = false;

        /// <param name="client">Unity Authentication wrapper.</param>
        /// <param name="requestServerDataDeletion">Calls the BE deletion endpoint; must complete before the Authentication account is removed.</param>
        /// <param name="wipeLocalData">Clears the local save and consent after the server side succeeded.</param>
        public static Task<AccountDeletionResult> DeleteAsync(IAccountAuthClient client, Func<Task<bool>> requestServerDataDeletion, Action wipeLocalData)
            => DeleteAsync(ServerDataDeletionReady, client, requestServerDataDeletion, wipeLocalData);

        /// <summary>EditMode seam: the readiness flag is a parameter so tests can exercise both paths.</summary>
        public static async Task<AccountDeletionResult> DeleteAsync(bool serverReady, IAccountAuthClient client, Func<Task<bool>> requestServerDataDeletion, Action wipeLocalData)
        {
            if (!serverReady || client == null || requestServerDataDeletion == null) return AccountDeletionResult.NotAvailable;
            try
            {
                bool dataDeleted = await requestServerDataDeletion();
                if (!dataDeleted) return AccountDeletionResult.Failed;
                await client.DeleteAccountAsync();
                wipeLocalData?.Invoke();
                return AccountDeletionResult.Deleted;
            }
            catch (Exception) { return AccountDeletionResult.Failed; }
        }
    }
}
