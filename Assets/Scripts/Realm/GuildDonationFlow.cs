using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MyriadOfDragons.Economy;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using UnityEngine;

namespace MyriadOfDragons.Realm
{
    public enum DonateOutcome { Donated, AlreadyToday, NotEnoughGold, Offline, Failed }

    /// <summary>The donation receipts whose Gold has already been taken, so a replayed receipt (a retry after a lost answer) never takes the Gold twice. One small file per save slot.</summary>
    public interface IDonationReceiptStore
    {
        bool Has(string receiptId);
        void Add(string receiptId);
    }

    public sealed class MemoryDonationReceiptStore : IDonationReceiptStore
    {
        private readonly HashSet<string> _ids = new HashSet<string>();
        public bool Has(string receiptId) => _ids.Contains(receiptId);
        public void Add(string receiptId) { _ids.Add(receiptId); }
    }

    public sealed class FileDonationReceiptStore : IDonationReceiptStore
    {
        [Serializable] private class FileData { public List<string> ids = new List<string>(); }
        private const int Keep = 200;
        private readonly string _path;
        private FileData _data;

        public FileDonationReceiptStore(string slotKey)
        {
            _path = Path.Combine(SaveSystem.RootDirectory, "guild_donation_receipts_" + (string.IsNullOrEmpty(slotKey) ? "guest" : slotKey) + ".json");
        }

        private FileData Data()
        {
            if (_data != null) return _data;
            try { if (File.Exists(_path)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(_path)); } catch (Exception) { }
            return _data ?? (_data = new FileData());
        }

        public bool Has(string receiptId) => Data().ids.Contains(receiptId);

        public void Add(string receiptId)
        {
            FileData d = Data();
            d.ids.Add(receiptId);
            if (d.ids.Count > Keep) d.ids.RemoveRange(0, d.ids.Count - Keep);
            try { Directory.CreateDirectory(Path.GetDirectoryName(_path)); File.WriteAllText(_path, JsonUtility.ToJson(d)); } catch (Exception) { }
        }
    }

    /// <summary>One guild donation end to end. The Gold is taken ONLY when the server's grant receipt arrives: no receipt, no deduction. A replayed receipt that was already applied takes nothing again. Not enough Gold asks nothing of the
    /// server. One of each amount per UTC day: the server answers Conflict for a tier already given today.</summary>
    public static class GuildDonationFlow
    {
        public static async Task<DonateOutcome> DonateAsync(IGrantGateway grants, PlayerProfile profile, string guildId, int tier, IDonationReceiptStore receipts)
        {
            if (grants == null || profile == null || tier < 0 || tier >= FakeGuildWorld.DonationTiers.Length || string.IsNullOrEmpty(guildId)) return DonateOutcome.Failed;
            int amount = FakeGuildWorld.DonationTiers[tier];
            if (profile.gold < amount) return DonateOutcome.NotEnoughGold;
            GrantResult r = await grants.DonateAsync(guildId, amount);
            if (r.Ok)
            {
                GrantApplier.Apply(profile, r.Receipt, receipts);      // goldToDeduct, once, now that the receipt is here
                await grants.AcknowledgeAsync(r.Receipt.ReceiptId);
                return DonateOutcome.Donated;
            }
            if (r.Code == RealmCode.Success) return DonateOutcome.Failed;      // an answer without a receipt grants nothing
            if (r.Code == RealmCode.Conflict) return DonateOutcome.AlreadyToday;
            return r.Code == RealmCode.Offline || r.Code == RealmCode.Unavailable ? DonateOutcome.Offline : DonateOutcome.Failed;
        }

        public static string Copy(DonateOutcome o)
        {
            switch (o)
            {
                case DonateOutcome.Donated: return StringTable.T("guilddonation.thank_you", "Thank you. Your guild received the donation.");
                case DonateOutcome.AlreadyToday: return StringTable.T("guilddonation.already_today", "You already gave this one today.");
                case DonateOutcome.NotEnoughGold: return StringTable.T("guilddonation.not_enough_gold", "Not enough Gold");
                default: return RealmCopy.Neutral;
            }
        }
    }
}
