using System;
using System.Collections.Generic;
using Unity.Services.Authentication;

namespace MyriadOfDragons.Account
{
    /// <summary>Which providers the current player has linked, read from Unity Authentication's PlayerInfo. Only the three providers this game links are reported; other identities
    /// (Game Center, Play Games, Steam, ...) are ignored because the game never links them.</summary>
    public static class AccountIdentities
    {
        /// <summary>Unity Authentication identity type ids for the linkable providers (verified in the package: "google.com", "apple.com", "facebook.com").</summary>
        public const string GoogleTypeId = "google.com", AppleTypeId = "apple.com", FacebookTypeId = "facebook.com";

        /// <summary>Pure: the provider for an identity type id, or false for one the game does not link.</summary>
        public static bool TryProviderForTypeId(string typeId, out AccountProvider provider)
        {
            switch (typeId)
            {
                case GoogleTypeId: provider = AccountProvider.Google; return true;
                case AppleTypeId: provider = AccountProvider.Apple; return true;
                case FacebookTypeId: provider = AccountProvider.Facebook; return true;
                default: provider = default(AccountProvider); return false;
            }
        }

        /// <summary>Pure: the linked providers among the given identity type ids, in a stable order (Apple, Google, Facebook), no duplicates.</summary>
        public static List<AccountProvider> FromTypeIds(IEnumerable<string> typeIds)
        {
            var found = new HashSet<AccountProvider>();
            if (typeIds != null)
                foreach (string id in typeIds)
                    if (TryProviderForTypeId(id, out AccountProvider p)) found.Add(p);
            var list = new List<AccountProvider>();
            foreach (AccountProvider p in new[] { AccountProvider.Apple, AccountProvider.Google, AccountProvider.Facebook })
                if (found.Contains(p)) list.Add(p);
            return list;
        }

        /// <summary>The providers linked to the signed-in player; empty for a guest, when signed out, or on any SDK error.</summary>
        public static List<AccountProvider> Linked()
        {
            try
            {
                var info = AuthenticationService.Instance.PlayerInfo;
                if (info == null || info.Identities == null) return new List<AccountProvider>();
                var ids = new List<string>();
                foreach (Identity i in info.Identities) ids.Add(i.TypeId);
                return FromTypeIds(ids);
            }
            catch (Exception) { return new List<AccountProvider>(); }
        }
    }
}
