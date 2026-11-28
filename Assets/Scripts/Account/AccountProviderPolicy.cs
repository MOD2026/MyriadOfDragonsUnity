using System;
using System.Collections.Generic;

namespace MyriadOfDragons.Account
{
    /// <summary>LOGIN-1 (docs/LOGIN_PLAN_2026-10-18.md). Sign-in providers a player can LINK to the guest account. Guest is not listed: it is always available.</summary>
    public enum AccountProvider { Google, Apple, Facebook, Email }

    public enum AccountPlatform { Android, Ios, Other }

    /// <summary>Which providers are actually configured and integrated (client ids present, SDK in the build). Everything defaults to false: nothing is offered that is not set up.</summary>
    [Serializable]
    public struct ProviderAvailability
    {
        public bool google;
        public bool apple;
        public bool facebook;
        public bool email;
    }

    /// <summary>Decides which provider buttons a platform may show. Plain logic, no engine state: EditMode-testable.
    /// Rules (plan section 1): Android never offers Apple; iOS offers Apple, and offers Facebook or Google only when Apple is also offered (App Store guideline 4.8:
    /// a third-party login needs an equivalent privacy-preserving login beside it); iOS does not offer Google in the beta; Email is the company's own account system
    /// and is offered only when configured. Order: Apple, Google, Facebook, Email.</summary>
    public static class AccountProviderPolicy
    {
        public static AccountPlatform CurrentPlatform
        {
            get
            {
#if UNITY_IOS
                return AccountPlatform.Ios;
#elif UNITY_ANDROID
                return AccountPlatform.Android;
#else
                return AccountPlatform.Other;
#endif
            }
        }

        public static List<AccountProvider> Offered(AccountPlatform platform, ProviderAvailability available)
        {
            var list = new List<AccountProvider>();
            switch (platform)
            {
                case AccountPlatform.Ios:
                    if (available.apple) list.Add(AccountProvider.Apple);
                    if (available.apple && available.facebook) list.Add(AccountProvider.Facebook);
                    break;
                case AccountPlatform.Android:
                    if (available.google) list.Add(AccountProvider.Google);
                    if (available.facebook) list.Add(AccountProvider.Facebook);
                    break;
                default:
                    if (available.apple) list.Add(AccountProvider.Apple);
                    if (available.google) list.Add(AccountProvider.Google);
                    if (available.facebook) list.Add(AccountProvider.Facebook);
                    break;
            }
            if (available.email) list.Add(AccountProvider.Email);
            return list;
        }

        public static List<AccountProvider> Offered(ProviderAvailability available) => Offered(CurrentPlatform, available);

        /// <summary>True when the offered set contains a third-party login on iOS without Sign in with Apple. Never true for the sets Offered() returns; a guard for callers that build their own list.</summary>
        public static bool ViolatesAppleEquivalence(AccountPlatform platform, IReadOnlyCollection<AccountProvider> offered)
        {
            if (platform != AccountPlatform.Ios || offered == null) return false;
            bool apple = false, third = false;
            foreach (AccountProvider p in offered)
            {
                if (p == AccountProvider.Apple) apple = true;
                if (p == AccountProvider.Google || p == AccountProvider.Facebook) third = true;
            }
            return third && !apple;
        }
    }
}
