using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyriadOfDragons.Account;
using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>LOGIN-2 (docs/LOGIN_PLAN_2026-10-18.md). Which sign-in providers are really available: a provider is offered only when BOTH its flag is true in
    /// Resources/Config/account_link.json ({"google":false,"apple":false,"facebook":false,"email":false}) AND a token source for it has been registered by an integrated SDK adapter.
    /// A missing file or a missing adapter means the provider is not offered at all: no button, no "unavailable" text. Same config file as <see cref="AccountLinkConfig"/> (it ignores the new field).</summary>
    public static class LoginProviderConfig
    {
        public const string ConfigResource = "Config/account_link";

        [Serializable]
        private sealed class Config { public bool google; public bool apple; public bool facebook; public bool email; public string google_web_client_id; public string facebook_app_id; public string apple_services_id; }

        private static readonly Dictionary<AccountProvider, IProviderTokenSource> Sources = new Dictionary<AccountProvider, IProviderTokenSource>();

        /// <summary>An SDK adapter (Google, Apple, Facebook) registers itself here when it is integrated. Nothing registers today.</summary>
        public static void RegisterTokenSource(AccountProvider provider, IProviderTokenSource source)
        {
            if (source == null) Sources.Remove(provider); else Sources[provider] = source;
        }

        public static bool HasTokenSource(AccountProvider provider) => Sources.ContainsKey(provider);

        /// <summary>MT-49: the console id for a provider (Google web client id, Facebook app id, Apple services id), read from Resources/Config/account_link.json: the one place they live, never in code. Null when the placeholder is still empty.</summary>
        public static string ClientId(AccountProvider provider)
        {
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            Config c = asset == null ? null : JsonUtility.FromJson<Config>(asset.text);
            if (c == null) return null;
            string id = provider == AccountProvider.Google ? c.google_web_client_id : provider == AccountProvider.Facebook ? c.facebook_app_id : provider == AccountProvider.Apple ? c.apple_services_id : null;
            return string.IsNullOrWhiteSpace(id) ? null : id.Trim();
        }

        public static void ClearTokenSourcesForTests() => Sources.Clear();

        /// <summary>Config flags only (what the owner switched on).</summary>
        public static ProviderAvailability Configured()
        {
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            if (asset == null) return default(ProviderAvailability);
            Config c = JsonUtility.FromJson<Config>(asset.text);
            if (c == null) return default(ProviderAvailability);
            return new ProviderAvailability { google = c.google, apple = c.apple, facebook = c.facebook, email = c.email };
        }

        /// <summary>Configured AND integrated. Email has no SDK in the package (plan section 2), so it needs a registered source from the Wave 2 email backend.</summary>
        public static ProviderAvailability Available()
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return default(ProviderAvailability);      // network off: nothing can be linked, so nothing is offered
            ProviderAvailability c = Configured();
            return new ProviderAvailability
            {
                google = c.google && HasTokenSource(AccountProvider.Google),
                apple = c.apple && HasTokenSource(AccountProvider.Apple),
                facebook = c.facebook && HasTokenSource(AccountProvider.Facebook),
                email = c.email && HasTokenSource(AccountProvider.Email)
            };
        }

        public static List<AccountProvider> Offered() => AccountProviderPolicy.Offered(Available());

        /// <summary>The registered token sources behind one <see cref="IProviderTokenSource"/>; a provider with no source answers NotConfigured.</summary>
        public static IProviderTokenSource TokenSource { get; } = new CompositeSource();

        private sealed class CompositeSource : IProviderTokenSource
        {
            public Task<ProviderToken> GetTokenAsync(AccountProvider provider)
                => Sources.TryGetValue(provider, out IProviderTokenSource s) ? s.GetTokenAsync(provider) : Task.FromResult(ProviderToken.NotConfigured());
        }
    }

    /// <summary>The pure decisions of the login flow, kept apart from any screen.</summary>
    public static class LoginFlow
    {
        /// <summary>The Welcome screen is shown only when at least one provider is offered, the player is not already linked, and this is not the review build (which keeps its single Continue).</summary>
        public static bool ShouldShowWelcome(IReadOnlyCollection<AccountProvider> offered, bool reviewBuildOn, bool alreadyLinked, bool accountsAllowed = true, bool guestChosen = false)
            => !reviewBuildOn && !alreadyLinked && !guestChosen && accountsAllowed && offered != null && offered.Count > 0;

        private const string GuestKey = "mod.login.guest.v1";

        /// <summary>MT-49: true once the player tapped Play as guest on the Welcome screen. A guest is not asked to sign in again on every launch; linking later is always available from Settings.</summary>
        public static bool GuestChosen
        {
            get { try { return PlayerPrefs.GetInt(GuestKey, 0) == 1; } catch (Exception) { return false; } }
        }

        public static void MarkGuestChosen() { try { PlayerPrefs.SetInt(GuestKey, 1); PlayerPrefs.Save(); } catch (Exception) { } }
        public static void ClearGuestChosenForTests() { try { PlayerPrefs.DeleteKey(GuestKey); } catch (Exception) { } }

        /// <summary>False once the date of birth put the player under the minimum age: no account can be created or linked (the Restricted screen is shown if they try), guest play continues.</summary>
        public static bool AccountsAllowed => !AgeGate.IsUnder13;

        public static string LabelFor(AccountProvider provider)
        {
            switch (provider)
            {
                case AccountProvider.Apple: return "SIGN IN WITH APPLE";
                case AccountProvider.Google: return "CONTINUE WITH GOOGLE";
                case AccountProvider.Facebook: return "CONTINUE WITH FACEBOOK";
                default: return "CONTINUE WITH EMAIL";
            }
        }

        private static readonly string Break = ((char)10).ToString();

        /// <summary>The label broken onto two lines for the narrow provider plates (the store wording is unchanged; only the break differs: the plate's label window is narrow and text never goes below 22 px).</summary>
        public static string TwoLineLabelFor(AccountProvider provider)
        {
            switch (provider)
            {
                case AccountProvider.Apple: return "SIGN IN WITH" + Break + "APPLE";
                case AccountProvider.Google: return "CONTINUE WITH" + Break + "GOOGLE";
                case AccountProvider.Facebook: return "CONTINUE WITH" + Break + "FACEBOOK";
                default: return "CONTINUE WITH" + Break + "EMAIL";
            }
        }

        public static string PlainNameFor(AccountProvider provider)
        {
            switch (provider)
            {
                case AccountProvider.Apple: return "Apple";
                case AccountProvider.Google: return "Google";
                case AccountProvider.Facebook: return "Facebook";
                default: return "Email";
            }
        }

        /// <summary>The short line shown under a failed attempt. NotConfigured is never shown (the provider would not have been offered); Cancelled is silent.</summary>
        public static string FailureCopy(AccountActionResult result)
        {
            switch (result)
            {
                case AccountActionResult.NoConnection: return "No connection. Check your network and try again.";
                case AccountActionResult.Banned: return "This account cannot be used.";
                case AccountActionResult.LinkLimit: return "This account cannot be linked to more sign-ins.";
                case AccountActionResult.Cancelled:
                case AccountActionResult.NotConfigured:
                case AccountActionResult.Success: return string.Empty;
                default: return "Something went wrong. Please try again.";
            }
        }
    }
}
