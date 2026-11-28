using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

namespace MyriadOfDragons.Account
{
    /// <summary>What the player is told after a link, sign-in or unlink attempt. Never a raw exception.</summary>
    public enum AccountActionResult
    {
        Success,
        /// <summary>The provider identity already belongs to another player (AuthenticationErrorCodes.AccountAlreadyLinked): ask "use the other account" or "link anyway".</summary>
        AlreadyLinked,
        LinkLimit,
        Banned,
        InvalidProvider,
        NoConnection,
        NotConfigured,
        Cancelled,
        Failed
    }

    /// <summary>A token obtained from a provider SDK (Google ID token, Apple ID token, Facebook access token).</summary>
    public struct ProviderToken
    {
        public string value;
        public bool cancelled;
        public bool notConfigured;
        public static ProviderToken Ok(string v) => new ProviderToken { value = v };
        public static ProviderToken Cancelled() => new ProviderToken { cancelled = true };
        public static ProviderToken NotConfigured() => new ProviderToken { notConfigured = true };
    }

    /// <summary>Gets a token from a provider SDK. No SDK is integrated yet (needs the owner's client ids), so the default answers NotConfigured and no provider ever claims to work.</summary>
    public interface IProviderTokenSource
    {
        Task<ProviderToken> GetTokenAsync(AccountProvider provider);
    }

    public sealed class UnavailableProviderTokenSource : IProviderTokenSource
    {
        public Task<ProviderToken> GetTokenAsync(AccountProvider provider) => Task.FromResult(ProviderToken.NotConfigured());
    }

    /// <summary>The Unity Authentication calls the login flow needs, behind an interface so the flow is testable without the SDK.</summary>
    public interface IAccountAuthClient
    {
        Task LinkAsync(AccountProvider provider, string token, bool forceLink);
        Task SignInAsync(AccountProvider provider, string token);
        Task UnlinkAsync(AccountProvider provider);
        Task DeleteAccountAsync();
    }

    /// <summary>The real client: Unity Authentication 3.7.3. Email is not supported by the package (plan section 2), so it throws NotSupportedException and the service reports NotConfigured.</summary>
    public sealed class UnityAccountAuthClient : IAccountAuthClient
    {
        /// <summary>A link, sign-in, unlink or delete needs a signed-in player: create or restore the guest session first (the same gateway the social services use; fails closed when the network is off).</summary>
        private static Task EnsureSessionAsync()
            => new MyriadOfDragons.Social.UnityAuthenticationIdentityBootstrapGateway().BootstrapAsync(CancellationToken.None);

        public async Task LinkAsync(AccountProvider provider, string token, bool forceLink)
        {
            await EnsureSessionAsync();
            var options = new LinkOptions { ForceLink = forceLink };
            var auth = AuthenticationService.Instance;
            switch (provider)
            {
                case AccountProvider.Google: await auth.LinkWithGoogleAsync(token, options); return;
                case AccountProvider.Apple: await auth.LinkWithAppleAsync(token, options); return;
                case AccountProvider.Facebook: await auth.LinkWithFacebookAsync(token, options); return;
                default: throw new NotSupportedException("Provider " + provider + " cannot be linked by the Unity Authentication package.");
            }
        }

        public async Task SignInAsync(AccountProvider provider, string token)
        {
            await EnsureSessionAsync();
            var options = new SignInOptions { CreateAccount = false };
            var auth = AuthenticationService.Instance;
            switch (provider)
            {
                case AccountProvider.Google: await auth.SignInWithGoogleAsync(token, options); return;
                case AccountProvider.Apple: await auth.SignInWithAppleAsync(token, options); return;
                case AccountProvider.Facebook: await auth.SignInWithFacebookAsync(token, options); return;
                default: throw new NotSupportedException("Provider " + provider + " cannot sign in through the Unity Authentication package.");
            }
        }

        public async Task UnlinkAsync(AccountProvider provider)
        {
            await EnsureSessionAsync();
            var auth = AuthenticationService.Instance;
            switch (provider)
            {
                case AccountProvider.Google: await auth.UnlinkGoogleAsync(); return;
                case AccountProvider.Apple: await auth.UnlinkAppleAsync(); return;
                case AccountProvider.Facebook: await auth.UnlinkFacebookAsync(); return;
                default: throw new NotSupportedException("Provider " + provider + " cannot be unlinked through the Unity Authentication package.");
            }
        }

        public async Task DeleteAccountAsync()
        {
            await EnsureSessionAsync();
            await AuthenticationService.Instance.DeleteAccountAsync();
        }
    }

    /// <summary>Link, sign in and unlink with player-safe results. All logic is plain and injectable; MonoBehaviours only call it.</summary>
    public static class AccountLinkService
    {
        // The SDK's own codes, re-exposed so assemblies that do not reference Unity.Services.Authentication (the EditMode tests) can still name them.
        public static int CodeAlreadyLinked => AuthenticationErrorCodes.AccountAlreadyLinked;
        public static int CodeLinkLimit => AuthenticationErrorCodes.AccountLinkLimitExceeded;
        public static int CodeBanned => AuthenticationErrorCodes.BannedUser;
        public static int CodeInvalidProvider => AuthenticationErrorCodes.InvalidProvider;

        /// <summary>Maps a Unity Authentication error code (AuthenticationErrorCodes) to a result. Pure.</summary>
        public static AccountActionResult ResultForErrorCode(int errorCode)
        {
            if (errorCode == AuthenticationErrorCodes.AccountAlreadyLinked) return AccountActionResult.AlreadyLinked;
            if (errorCode == AuthenticationErrorCodes.AccountLinkLimitExceeded) return AccountActionResult.LinkLimit;
            if (errorCode == AuthenticationErrorCodes.BannedUser) return AccountActionResult.Banned;
            if (errorCode == AuthenticationErrorCodes.InvalidProvider) return AccountActionResult.InvalidProvider;
            if (errorCode == AuthenticationErrorCodes.InvalidParameters) return AccountActionResult.Failed;
            return AccountActionResult.Failed;
        }

        /// <summary>Maps any exception to a result: AuthenticationException by code, other network faults to NoConnection, NotSupported to NotConfigured.</summary>
        public static AccountActionResult ResultForException(Exception ex)
        {
            switch (ex)
            {
                case AuthenticationException ae: return ResultForErrorCode(ae.ErrorCode);
                case NotSupportedException _: return AccountActionResult.NotConfigured;
                case MyriadOfDragons.Social.IdentityBootstrapException _: return AccountActionResult.NoConnection;
                case RequestFailedException _: return AccountActionResult.NoConnection;
                case System.Net.WebException _: return AccountActionResult.NoConnection;
                default: return AccountActionResult.Failed;
            }
        }

        /// <summary>Link the current (guest) player to a provider. forceLink = the player chose "link this account to my progress" after an AlreadyLinked answer.</summary>
        public static async Task<AccountActionResult> LinkAsync(IAccountAuthClient client, IProviderTokenSource tokens, AccountProvider provider, bool forceLink)
        {
            if (client == null || tokens == null) return AccountActionResult.NotConfigured;
            ProviderToken t = await tokens.GetTokenAsync(provider);
            if (t.cancelled) return AccountActionResult.Cancelled;
            if (t.notConfigured || string.IsNullOrEmpty(t.value)) return AccountActionResult.NotConfigured;
            try { await client.LinkAsync(provider, t.value, forceLink); return AccountActionResult.Success; }
            catch (Exception ex) { return ResultForException(ex); }
        }

        /// <summary>Switch to the provider's existing player ("use the other account"). The guest's local progress is left on the device.</summary>
        public static async Task<AccountActionResult> SignInAsync(IAccountAuthClient client, IProviderTokenSource tokens, AccountProvider provider)
        {
            if (client == null || tokens == null) return AccountActionResult.NotConfigured;
            ProviderToken t = await tokens.GetTokenAsync(provider);
            if (t.cancelled) return AccountActionResult.Cancelled;
            if (t.notConfigured || string.IsNullOrEmpty(t.value)) return AccountActionResult.NotConfigured;
            try { await client.SignInAsync(provider, t.value); return AccountActionResult.Success; }
            catch (Exception ex) { return ResultForException(ex); }
        }

        /// <summary>Revoke the link from inside the app (App Store 5.1.1(v)).</summary>
        public static async Task<AccountActionResult> UnlinkAsync(IAccountAuthClient client, AccountProvider provider)
        {
            if (client == null) return AccountActionResult.NotConfigured;
            try { await client.UnlinkAsync(provider); return AccountActionResult.Success; }
            catch (Exception ex) { return ResultForException(ex); }
        }
    }
}
