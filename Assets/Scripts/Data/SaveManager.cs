using System;
using MyriadOfDragons.Save;

namespace MyriadOfDragons.Data
{
    /// <summary>
    /// Thin façade over <see cref="SaveSystem.CurrentProfile"/> for the metagame UI (home screen,
    /// shop, deck builder) - lets that code call SaveManager.Load()/Save() without depending on
    /// the Save namespace's naming directly. Bridges to CurrentProfile specifically, not a fresh
    /// PlayerProfile.LoadOrCreate() each time, so the metagame UI and the battle side
    /// (GameBootstrap.Initialize) are always looking at the same in-memory profile - see
    /// SaveSystem.CurrentProfile's own note on why two independently-loaded copies is the bug this
    /// exists to prevent.
    /// </summary>
    public static class SaveManager
    {
        public static PlayerProfile SaveData => SaveSystem.CurrentProfile;

        public static void Load()
        {
            _ = SaveSystem.CurrentProfile;
        }

        public static void Save()
        {
            SaveSystem.Save(SaveSystem.CurrentProfile);
        }

        // ---------- Per-account local slots (see AccountSaveSlots) ----------
        // The account id must be the stable authenticated id, never an email or token, and the
        // environment is the project environment name; both are required so a slot can never be
        // selected by guessing.

        /// <summary>Raised after the active slot changed and the cached profile was dropped. Anything
        /// holding a PlayerProfile must release it and re-read <see cref="SaveData"/>.</summary>
        public static event Action ActiveProfileChanged
        {
            add { AccountSaveSlots.ActiveProfileChanged += value; }
            remove { AccountSaveSlots.ActiveProfileChanged -= value; }
        }

        /// <summary>Empty string while the guest save is active.</summary>
        public static string ActiveAccountSlotKey => AccountSaveSlots.ActiveSlotKey;

        public static AccountActivationResult ActivateAccount(string accountId, string environment) =>
            AccountSaveSlots.ActivateForAccount(accountId, environment);

        public static AccountActivationResult ConfirmLinkGuestToAccount(string accountId, string environment) =>
            AccountSaveSlots.ConfirmLinkGuest(accountId, environment);

        public static AccountActivationResult StartFreshForAccount(string accountId, string environment) =>
            AccountSaveSlots.DeclineLinkStartFresh(accountId, environment);

        public static AccountActivationResult ResolveAccountConflict(
            string accountId, string environment, AccountConflictChoice choice) =>
            AccountSaveSlots.ResolveConflict(accountId, environment, choice);

        public static bool SignOutToGuest() => AccountSaveSlots.ReturnToGuest();

        public static bool DeleteAccountSlot(string accountId, string environment) =>
            AccountSaveSlots.DeleteAccountSlot(accountId, environment);
    }
}
