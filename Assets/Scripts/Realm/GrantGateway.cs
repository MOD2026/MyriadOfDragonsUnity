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
    /// <summary>One grant receipt from the server (BE-57): hotspot claim, guild donation or guild store purchase. Gold and Materials are client-held, so the receipt is the ONLY authority to change them: the client applies it once, by receipt id.
    /// <see cref="PayloadJson"/> carries { gold, materials, eventMedals, amount, goldToDeduct } (any subset; for kind Gold / Materials the amount field is the amount). <see cref="GoldToDeduct"/> is set on a donation.</summary>
    public sealed class GrantReceipt
    {
        public string ReceiptId, Kind, PayloadJson;
        public int GoldToDeduct;
        public long Contribution;
    }

    public sealed class GrantResult
    {
        public RealmCode Code;
        public GrantReceipt Receipt;
        public bool Replayed;
        public bool Ok => Code == RealmCode.Success && Receipt != null && !string.IsNullOrEmpty(Receipt.ReceiptId);
        public static GrantResult Of(RealmCode code) => new GrantResult { Code = code };
    }

    /// <summary>The grant routes (docs/REALM_CLIENT_ROUTES.md, BE-57): claim a hotspot march, donate, buy from the guild store, list the receipts the client has not acknowledged (crash recovery) and acknowledge one.</summary>
    public interface IGrantGateway
    {
        Task<GrantResult> ClaimHotspotAsync(string cargoId);
        Task<GrantResult> DonateAsync(string guildId, int amount);
        Task<GrantResult> StorePurchaseAsync(string guildId, string itemId);
        /// <summary>MT-71: one Vein Relay claim (100 Gold + 30 Materials), keyed by the finished session. Max 3 per UTC day; the over-cap answer is Conflict. A gateway that has no such route answers Unavailable.</summary>
        Task<GrantResult> ClaimVeinRelayAsync(string sessionId) => Task.FromResult(GrantResult.Of(RealmCode.Unavailable));
        /// <summary>Null when the call did not complete (offline); otherwise every receipt not yet acknowledged.</summary>
        Task<List<GrantReceipt>> ListUnackedAsync();
        Task<bool> AcknowledgeAsync(string receiptId);
    }

    /// <summary>The real gateway over the Realm Cloud Code module. Fails closed: any failure maps to Offline and nothing is granted. Function names equal the route names (unconfirmed); request ids are kept per intent so a retry replays the same receipt.</summary>
    public sealed class UnityGrantGateway : IGrantGateway
    {
        [Serializable] private sealed class GrantReply { public string code; public string receiptId; public string kind; public string payloadJson; public bool replayed; public int goldToDeduct; public long contribution; }
        [Serializable] private sealed class AckReply { public string code; public string receiptId; }
        [Serializable] private sealed class UnackedRow { public string receiptId; public string kind; public string payloadJson; public int goldToDeduct; }

        private static async Task<GrantResult> Call(string intent, string endpoint, Dictionary<string, object> body)
        {
            body["requestId"] = RealmRequestIds.Intent(intent);
            GrantReply r = await RealmCloudCode.CallRawAsync<GrantReply>(endpoint, body);
            if (r == null) return GrantResult.Of(RealmCode.Offline);
            RealmCode code = CodeOf(r.code);
            if (code != RealmCode.Offline && code != RealmCode.Unavailable && code != RealmCode.StorageFailure) RealmRequestIds.Done(intent);
            return new GrantResult { Code = code, Replayed = r.replayed, Receipt = string.IsNullOrEmpty(r.receiptId) ? null : new GrantReceipt { ReceiptId = r.receiptId, Kind = r.kind, PayloadJson = r.payloadJson, GoldToDeduct = r.goldToDeduct, Contribution = r.contribution } };
        }

        /// <summary>The BE-63 codes: Success; LIMIT_REACHED, ALREADY_CLAIMED and CONFLICT are Conflict (nothing more to grant today); NOT_ELIGIBLE, NOT_FOUND, FORBIDDEN, INVALID_AMOUNT, INVALID_ITEM and INSUFFICIENT_CONTRIBUTION are refusals (Locked); UNAVAILABLE is Unavailable.</summary>
        public static RealmCode CodeOf(string code)
        {
            string c = (code ?? string.Empty).Replace("_", string.Empty).ToUpperInvariant();
            switch (c)
            {
                case "LIMITREACHED": case "ALREADYCLAIMED": case "CONFLICT": return RealmCode.Conflict;
                case "NOTELIGIBLE": case "NOTFOUND": case "FORBIDDEN": case "INVALIDAMOUNT": case "INVALIDITEM": case "INSUFFICIENTCONTRIBUTION": return RealmCode.Locked;
                default: return RealmCloudCode.ParseCode(code);
            }
        }

        public Task<GrantResult> ClaimHotspotAsync(string cargoId) => Call("grant:claim:" + cargoId, "WorldMarchClaim", new Dictionary<string, object> { { "cargoId", cargoId } });
        public Task<GrantResult> DonateAsync(string guildId, int amount) => Call("grant:donate:" + guildId + ":" + amount, "GuildDonate", new Dictionary<string, object> { { "guildId", guildId }, { "amount", amount } });
        public Task<GrantResult> StorePurchaseAsync(string guildId, string itemId) => Call("grant:store:" + guildId + ":" + itemId, "GuildStorePurchase", new Dictionary<string, object> { { "guildId", guildId }, { "itemId", itemId } });

        public Task<GrantResult> ClaimVeinRelayAsync(string sessionId) => Call("grant:vein:" + sessionId, "VeinRelayClaim", new Dictionary<string, object> { { "sessionId", sessionId } });

        public async Task<List<GrantReceipt>> ListUnackedAsync()
        {
            UnackedRow[] rows = await RealmCloudCode.CallRawAsync<UnackedRow[]>("GrantUnacked", new Dictionary<string, object>());
            if (rows == null) return null;
            var list = new List<GrantReceipt>();
            foreach (UnackedRow r in rows) if (r != null && !string.IsNullOrEmpty(r.receiptId)) list.Add(new GrantReceipt { ReceiptId = r.receiptId, Kind = r.kind, PayloadJson = r.payloadJson, GoldToDeduct = r.goldToDeduct });
            return list;
        }

        public async Task<bool> AcknowledgeAsync(string receiptId)
        {
            AckReply r = await RealmCloudCode.CallRawAsync<AckReply>("GrantAck", new Dictionary<string, object> { { "receiptId", receiptId } });
            return r != null && RealmCloudCode.ParseCode(r.code) == RealmCode.Success;
        }
    }

    /// <summary>The review build's and the tests' grant server. Donations go through a <see cref="FakeGuildGateway"/> so the guild world (tiers, Contribution) stays one world; claims and store purchases are replay-safe by request id like the real routes.
    /// A receipt stays in the unacked list until acknowledged. <see cref="Fail"/> scripts an outage.</summary>
    public sealed class FakeGrantGateway : IGrantGateway
    {
        private readonly FakeGuildGateway _guild;
        private readonly Dictionary<string, GrantReceipt> _byRequest = new Dictionary<string, GrantReceipt>();
        private readonly List<GrantReceipt> _unacked = new List<GrantReceipt>();
        private int _n;
        public RealmCode Fail = RealmCode.Success;
        public int HotspotGold = 135, HotspotMaterials = 8;
        public readonly List<string> Acked = new List<string>();
        public IReadOnlyList<GrantReceipt> Unacked => _unacked;

        public FakeGrantGateway(FakeGuildGateway guild = null) { _guild = guild; }

        private GrantReceipt Issue(string requestKey, string kind, string payload, int goldToDeduct = 0)
        {
            if (_byRequest.TryGetValue(requestKey, out GrantReceipt old)) return old;
            var r = new GrantReceipt { ReceiptId = "grant-" + (++_n), Kind = kind, PayloadJson = payload, GoldToDeduct = goldToDeduct };
            _byRequest[requestKey] = r; _unacked.Add(r);
            return r;
        }

        private bool Down => Fail != RealmCode.Success;

        public Task<GrantResult> ClaimHotspotAsync(string cargoId)
        {
            if (Down) return Task.FromResult(GrantResult.Of(Fail));
            string key = RealmRequestIds.Intent("grant:claim:" + cargoId);
            bool replay = _byRequest.ContainsKey(key);
            GrantReceipt r = Issue(key, "Cargo", "{\"gold\":" + HotspotGold + ",\"materials\":" + HotspotMaterials + "}");
            RealmRequestIds.Done("grant:claim:" + cargoId);
            return Task.FromResult(new GrantResult { Code = RealmCode.Success, Receipt = r, Replayed = replay });
        }

        public async Task<GrantResult> DonateAsync(string guildId, int amount)
        {
            if (Down) return GrantResult.Of(Fail);
            if (_guild == null) return GrantResult.Of(RealmCode.Unavailable);
            RealmResult g = await new GuildClient(_guild).DonateAsync(guildId, amount);
            if (g.Code != RealmCode.Success || string.IsNullOrEmpty(g.ReceiptId)) return GrantResult.Of(g.Code);
            string key = "donate:" + g.ReceiptId;
            bool replay = _byRequest.ContainsKey(key);
            GrantReceipt r = Issue(key, "GuildDonation", "{\"goldToDeduct\":" + amount + "}", amount);
            return new GrantResult { Code = RealmCode.Success, Receipt = r, Replayed = replay || g.Replayed };
        }

        public Task<GrantResult> StorePurchaseAsync(string guildId, string itemId)
        {
            if (Down) return Task.FromResult(GrantResult.Of(Fail));
            string key = RealmRequestIds.Intent("grant:store:" + guildId + ":" + itemId);
            bool replay = _byRequest.ContainsKey(key);
            GrantReceipt r = Issue(key, "GuildStore", itemId == "gold_bundle" ? "{\"gold\":300}" : itemId == "materials_bundle" ? "{\"materials\":20}" : "{}");
            RealmRequestIds.Done("grant:store:" + guildId + ":" + itemId);
            return Task.FromResult(new GrantResult { Code = RealmCode.Success, Receipt = r, Replayed = replay });
        }

        /// <summary>MT-71: the claims per UTC day, counted the way the real route counts them. The clock is replaceable so a test can cross midnight.</summary>
        public Func<DateTime> UtcNow = () => DateTime.UtcNow;
        private readonly Dictionary<string, int> _veinClaimsByDay = new Dictionary<string, int>();

        public Task<GrantResult> ClaimVeinRelayAsync(string sessionId)
        {
            if (Down) return Task.FromResult(GrantResult.Of(Fail));
            string key = "vein:" + sessionId;
            if (_byRequest.TryGetValue(key, out GrantReceipt old)) return Task.FromResult(new GrantResult { Code = RealmCode.Success, Receipt = old, Replayed = true });
            string day = MyriadOfDragons.Frontier.VeinRelayRules.UtcDay(UtcNow());
            _veinClaimsByDay.TryGetValue(day, out int used);
            if (used >= MyriadOfDragons.Frontier.VeinRelayRules.MaxClaimsPerDay) return Task.FromResult(GrantResult.Of(RealmCode.Conflict));
            _veinClaimsByDay[day] = used + 1;
            GrantReceipt r = Issue(key, "VeinRelay", "{\"gold\":" + MyriadOfDragons.Frontier.VeinRelayRules.RewardGold + ",\"materials\":" + MyriadOfDragons.Frontier.VeinRelayRules.RewardMaterials + "}");
            return Task.FromResult(new GrantResult { Code = RealmCode.Success, Receipt = r });
        }

        public int VeinClaimsOn(DateTime utc) { _veinClaimsByDay.TryGetValue(MyriadOfDragons.Frontier.VeinRelayRules.UtcDay(utc), out int n); return n; }

        public Task<List<GrantReceipt>> ListUnackedAsync() => Task.FromResult(Down ? null : new List<GrantReceipt>(_unacked));

        public Task<bool> AcknowledgeAsync(string receiptId)
        {
            if (Down) return Task.FromResult(false);
            _unacked.RemoveAll(r => r.ReceiptId == receiptId); Acked.Add(receiptId);
            return Task.FromResult(true);
        }
    }

    /// <summary>The applied-receipt ids of the active slot (last 200), in a side file next to the save. A receipt whose id is here is never applied again.</summary>
    public sealed class AppliedGrantStore : IDonationReceiptStore
    {
        [Serializable] private class FileData { public List<string> ids = new List<string>(); }
        public const string FileName = "applied_grants.json";
        private const int Keep = 200;
        private FileData _data;
        private string _pathOverride;

        public AppliedGrantStore(string pathOverride = null) { _pathOverride = pathOverride; }
        private string Path_ => _pathOverride ?? ActiveSlotPaths.FileIn(FileName);

        private FileData Data()
        {
            string path = Path_;
            try { if (File.Exists(path)) return _data = JsonUtility.FromJson<FileData>(File.ReadAllText(path)) ?? new FileData(); } catch (Exception) { }
            return _data ?? (_data = new FileData());
        }

        public bool Has(string receiptId) => Data().ids.Contains(receiptId);

        public void Add(string receiptId)
        {
            FileData d = Data();
            if (d.ids.Contains(receiptId)) return;
            d.ids.Add(receiptId);
            if (d.ids.Count > Keep) d.ids.RemoveRange(0, d.ids.Count - Keep);
            string path = Path_;
            try { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(d)); } catch (Exception) { }
        }
    }

    /// <summary>Applies a grant receipt to the profile exactly once. Gold and Materials are added; Event Medals only while the event ledger is active; a donation's goldToDeduct is taken now, because its receipt has arrived (never more than the Gold held, never below zero).
    /// Wallet debt, Gems and VIP are not touched. The id is recorded BEFORE the profile is saved so a crash in between can only under-apply, never double-apply.</summary>
    public static class GrantApplier
    {
        [Serializable] private sealed class Payload { public int gold, materials, eventMedals, amount, goldToDeduct; }

        public sealed class Applied { public int Gold, Materials, EventMedals, GoldDeducted; public bool Already; }

        public static Func<bool> EventLedgerActive = () => MyriadOfDragons.Metagame.MemoryExpeditionService.EventLedgerActive;

        public static Applied Apply(PlayerProfile profile, GrantReceipt receipt, IDonationReceiptStore store)
        {
            var result = new Applied();
            if (profile == null || receipt == null || string.IsNullOrEmpty(receipt.ReceiptId) || store == null) return result;
            if (store.Has(receipt.ReceiptId)) { result.Already = true; return result; }
            Payload p = null;
            try { if (!string.IsNullOrEmpty(receipt.PayloadJson)) p = JsonUtility.FromJson<Payload>(receipt.PayloadJson); } catch (Exception) { }
            p = p ?? new Payload();
            string kind = receipt.Kind ?? string.Empty;
            int gold = Mathf.Max(0, p.gold + (kind == "Gold" ? p.amount : 0));
            int materials = Mathf.Max(0, p.materials + (kind == "Materials" ? p.amount : 0));
            int medals = EventLedgerActive() ? Mathf.Max(0, p.eventMedals + (kind.StartsWith("EventMedal") ? p.amount : 0)) : 0;
            int deduct = Mathf.Max(0, receipt.GoldToDeduct > 0 ? receipt.GoldToDeduct : p.goldToDeduct);
            deduct = Mathf.Min(deduct, Mathf.Max(0, profile.gold + gold));
            store.Add(receipt.ReceiptId);
            profile.gold += gold - deduct;
            profile.constructionMaterials = MyriadOfDragons.Empire.BuildingEffects.Granted(profile, materials);      // CR-1772: Storage cap (flag building_ladders_v2)
            if (medals > 0) profile.eventMedals += medals;
            SaveSystem.Save(profile);
            result.Gold = gold; result.Materials = materials; result.EventMedals = medals; result.GoldDeducted = deduct;
            return result;
        }
    }

    public static class GrantServices
    {
        private static IGrantGateway _override;
        private static IGrantGateway _review;

        public static void SetForTests(IGrantGateway g) { _override = g; }

        /// <summary>Review builds get the fake (its own review guild world); a real build gets the Cloud Code gateway.</summary>
        public static IGrantGateway Gateway()
        {
            if (_override != null) return _override;
            if (MyriadOfDragons.Metagame.ReviewBuild.IsOn || MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return _review ?? (_review = new FakeGrantGateway(GuildServices.Gateway() as FakeGuildGateway));
            return new UnityGrantGateway();
        }

        /// <summary>The grant gateway that belongs with a guild gateway: a fake guild gets a fake grant server on the same guild world, so donations stay one world.</summary>
        public static IGrantGateway ForGuild(IGuildGateway guild)
        {
            if (_override != null) return _override;
            if (guild is FakeGuildGateway fg) return new FakeGrantGateway(fg);
            return Gateway();
        }

        /// <summary>Crash safety: lists every receipt the server still holds unacknowledged, applies each one (a no-op for an id already applied) and acknowledges it. Returns how many receipts were newly applied; -1 when the list could not be read.</summary>
        public static async Task<int> RecoverAsync(IGrantGateway gateway, PlayerProfile profile, IDonationReceiptStore store)
        {
            if (gateway == null || profile == null || store == null) return -1;
            List<GrantReceipt> rows = await gateway.ListUnackedAsync();
            if (rows == null) return -1;
            int applied = 0;
            foreach (GrantReceipt r in rows)
            {
                if (!GrantApplier.Apply(profile, r, store).Already) applied++;
                await gateway.AcknowledgeAsync(r.ReceiptId);
            }
            return applied;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void LaunchRecover() { _ = RecoverIfReadyAsync(); }

        /// <summary>At launch and when the World Map or Guild screen opens: recovery with the live profile and gateway. Quiet on any failure.</summary>
        public static async Task RecoverIfReadyAsync()
        {
            try
            {
                PlayerProfile p = MyriadOfDragons.Data.SaveManager.SaveData;
                if (p == null || !Application.isPlaying) return;
                await RecoverAsync(Gateway(), p, new AppliedGrantStore());
            }
            catch (Exception) { }
        }
    }

    public enum GrantOutcome { Claimed, Offline, Failed }

    /// <summary>The player actions on the grant routes: the hotspot claim and a guild store purchase. Each applies the receipt once and then acknowledges it; an unreachable server grants nothing and shows the one neutral line.</summary>
    public static class GrantFlow
    {
        public static async Task<(GrantOutcome outcome, GrantApplier.Applied applied)> ClaimHotspotAsync(IGrantGateway grants, PlayerProfile profile, string cargoId, IDonationReceiptStore store)
            => await Finish(grants, profile, store, await grants.ClaimHotspotAsync(cargoId));

        public static async Task<(GrantOutcome outcome, GrantApplier.Applied applied)> StorePurchaseAsync(IGrantGateway grants, PlayerProfile profile, string guildId, string itemId, IDonationReceiptStore store)
            => await Finish(grants, profile, store, await grants.StorePurchaseAsync(guildId, itemId));

        /// <summary>MT-71: the Vein Relay claim. A Conflict (3 claims already today) is a Failed outcome, never a grant.</summary>
        public static async Task<(GrantOutcome outcome, GrantApplier.Applied applied)> ClaimVeinRelayAsync(IGrantGateway grants, PlayerProfile profile, string sessionId, IDonationReceiptStore store)
            => await Finish(grants, profile, store, await grants.ClaimVeinRelayAsync(sessionId));

        private static async Task<(GrantOutcome, GrantApplier.Applied)> Finish(IGrantGateway grants, PlayerProfile profile, IDonationReceiptStore store, GrantResult r)
        {
            if (r.Ok)
            {
                GrantApplier.Applied a = GrantApplier.Apply(profile, r.Receipt, store);
                await grants.AcknowledgeAsync(r.Receipt.ReceiptId);
                try { MyriadOfDragons.Notifications.LocalNotificationServices.Current.OnFirstRewardMoment(); } catch (Exception) { }
                return (GrantOutcome.Claimed, a);
            }
            return (r.Code == RealmCode.Offline || r.Code == RealmCode.Unavailable ? GrantOutcome.Offline : GrantOutcome.Failed, null);
        }

        public static string Copy(GrantOutcome o, GrantApplier.Applied a)
        {
            if (o != GrantOutcome.Claimed) return RealmCopy.Neutral;
            if (a == null || (a.Gold == 0 && a.Materials == 0 && a.EventMedals == 0)) return StringTable.T("grantflow.claimed", "Claimed.");
            return StringTable.F("grantflow.claimed_amounts", "Claimed: {0} Gold, {1} Materials", a.Gold.ToString("N0"), a.Materials.ToString("N0"));
        }
    }
}
