using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace MyriadOfDragons.Realm
{
    /// <summary>Guild membership, offices, the relocation writ and donations through the Realm service (docs/REALM_CLIENT_ROUTES.md: GuildCreate, GuildJoin, GuildLeave, GuildKick, GuildRole, GuildTransfer, GuildRelocationWrit, GuildDonation). Every mutation carries a
    /// request id; a repeat of the same request replays its receipt.</summary>
    /// <summary>One member of the player's guild as the Members screen shows it.</summary>
    public sealed class GuildMemberView { public string AccountId, Name, Rank; public bool Online; }

    /// <summary>The player's guild: members, own rank, own Contribution and which of today's three donation tiers were already given (bit 0 = the smallest). The BE routes in docs/REALM_CLIENT_ROUTES.md have NO read: GetMyGuildAsync and
    /// ListGuildsAsync are the reads the screens need (BE to add); until then the real gateway answers null and the screens show their empty state.</summary>
    public sealed class GuildView
    {
        public string GuildId, Name, MyRank, MyAccountId;
        public int MemberCap = 50;
        public long Contribution;
        public int DonatedTodayMask;
        public System.Collections.Generic.List<GuildMemberView> Members = new System.Collections.Generic.List<GuildMemberView>();
    }

    public enum GuildReadStatus { Ok, Offline }

    public sealed class GuildRowView { public string GuildId, Name, Leader; public int Members, Cap = 50; }

    public interface IGuildGateway
    {
        /// <summary>The player's guild, or null when they are in none (or the read is unavailable).</summary>
        Task<GuildView> GetMyGuildAsync();
        /// <summary>The outcome of the newest read: Offline when the server could not be reached (a null guild then means "unknown", not "no guild").</summary>
        GuildReadStatus LastReadStatus { get; }
        /// <summary>Guilds to join, filtered by a name search (empty = all).</summary>
        Task<System.Collections.Generic.List<GuildRowView>> ListGuildsAsync(string search);
        Task<RealmResult> CreateAsync(string name, bool linked, string requestId);
        Task<RealmResult> JoinAsync(string guildId, string requestId);
        Task<RealmResult> LeaveAsync(string guildId, string requestId);
        Task<RealmResult> KickAsync(string guildId, string targetAccountId, string requestId);
        /// <summary>Sets an office R1 to R4 (R5 is the leader and moves only by <see cref="TransferLeadershipAsync"/>).</summary>
        Task<RealmResult> SetRoleAsync(string guildId, string targetAccountId, string role, string requestId);
        Task<RealmResult> TransferLeadershipAsync(string guildId, string targetAccountId, string requestId);
        /// <summary>Buys a relocation writ with Guild Contribution (1500, once per rolling 7 days).</summary>
        Task<RealmResult> PurchaseRelocationWritAsync(string guildId, string requestId);
        /// <summary>Donates to the guild (GuildDonation { guildId, amount, requestId }): idempotent by request id; the same id with a different amount is Conflict.</summary>
        Task<RealmResult> DonateAsync(string guildId, long amount, string requestId);
    }

    /// <summary>The shared world behind the fakes: every <see cref="FakeGuildGateway"/> built on one world is a different account talking to the same guilds. Mirrors GuildAuthority's rules: a guild holds at most 50, an account is in
    /// one guild, one R5, a leader cannot leave, kick and role rules by rank, writ = 1500 contribution once per 7 days, replay by (account, request id) with a payload check.</summary>
    public sealed class FakeGuildWorld
    {
        public const int MaxMembers = 50, WritCost = 1500, WritDays = 7;
        /// <summary>The three donations a member can give each UTC day, one of each (450 / 1,300 / 2,500 Gold, register 2c10449e), and the Contribution each gives (10 / 25 / 50).</summary>
        public static readonly int[] DonationTiers = { 450, 1300, 2500 };
        public static readonly int[] DonationContribution = { 10, 25, 50 };
        public readonly Dictionary<string, string> Names = new Dictionary<string, string>();      // account id -> display name
        public readonly Dictionary<string, int> DonatedToday = new Dictionary<string, int>();      // guildId|accountId -> tier bitmask for DonatedDay
        public DateTime DonatedDay = DateTime.MinValue;

        public sealed class Guild { public string Id, Name, Leader; public Dictionary<string, string> Ranks = new Dictionary<string, string>(); }

        public readonly Dictionary<string, Guild> Guilds = new Dictionary<string, Guild>();
        public readonly Dictionary<string, long> Contribution = new Dictionary<string, long>();      // guildId|accountId
        public readonly Dictionary<string, DateTime> LastWrit = new Dictionary<string, DateTime>();
        public Func<DateTime> Clock = () => DateTime.UtcNow;
        public readonly Dictionary<string, (string payload, string receipt)> Receipts = new Dictionary<string, (string, string)>();
        private int _n;

        internal string NextId(string prefix) => prefix + (++_n);

        public static int Rank(string r) => r == "R5" ? 5 : r == "R4" ? 4 : r == "R3" ? 3 : r == "R2" ? 2 : 1;
        public string RankOf(string guildId, string account) => Guilds.TryGetValue(guildId, out Guild g) && g.Ranks.TryGetValue(account, out string r) ? r : null;
    }

    public sealed class FakeGuildGateway : IGuildGateway
    {
        private readonly FakeGuildWorld _w;
        private readonly string _me;
        public RealmCode Fail = RealmCode.Success;      // Offline or Unavailable to simulate a failure

        public FakeGuildGateway(FakeGuildWorld world, string accountId) { _w = world; _me = accountId; }

        private Task<RealmResult> Mutate(string requestId, string payload, Func<bool> op)
        {
            if (Fail != RealmCode.Success) return Task.FromResult(RealmResult.Of(Fail));
            string key = _me + "|" + requestId;
            if (_w.Receipts.TryGetValue(key, out var prior))
                return Task.FromResult(prior.payload == payload ? RealmResult.Success(prior.receipt, true) : RealmResult.Of(RealmCode.Conflict));
            if (!op()) return Task.FromResult(RealmResult.Of(RealmCode.Conflict));
            string receipt = _w.NextId("gr");
            _w.Receipts[key] = (payload, receipt);
            return Task.FromResult(RealmResult.Success(receipt));
        }

        public Task<RealmResult> CreateAsync(string name, bool linked, string requestId) => Mutate(requestId, "create:" + name, () =>
        {
            if (!linked || _w.Guilds.Values.Any(g => g.Name == name)) return false;
            var g = new FakeGuildWorld.Guild { Id = _w.NextId("g"), Name = name, Leader = _me };
            g.Ranks[_me] = "R5";
            _w.Guilds[g.Id] = g;
            return true;
        });

        public Task<RealmResult> JoinAsync(string guildId, string requestId) => Mutate(requestId, "join:" + guildId, () =>
        {
            if (!_w.Guilds.TryGetValue(guildId, out var g) || g.Ranks.Count >= FakeGuildWorld.MaxMembers || _w.Guilds.Values.Any(x => x.Ranks.ContainsKey(_me))) return false;
            g.Ranks[_me] = "R1";
            return true;
        });

        public Task<RealmResult> LeaveAsync(string guildId, string requestId) => Mutate(requestId, "leave:" + guildId, () =>
        {
            string r = _w.RankOf(guildId, _me);
            if (r == null || r == "R5") return false;
            _w.Guilds[guildId].Ranks.Remove(_me);
            return true;
        });

        public Task<RealmResult> KickAsync(string guildId, string targetAccountId, string requestId) => Mutate(requestId, "kick:" + guildId + ":" + targetAccountId, () =>
        {
            string a = _w.RankOf(guildId, _me), t = _w.RankOf(guildId, targetAccountId);
            if (!(a == "R4" || a == "R5") || t == null || t == "R5" || FakeGuildWorld.Rank(a) <= FakeGuildWorld.Rank(t)) return false;
            _w.Guilds[guildId].Ranks.Remove(targetAccountId);
            return true;
        });

        public Task<RealmResult> SetRoleAsync(string guildId, string targetAccountId, string role, string requestId) => Mutate(requestId, "role:" + guildId + ":" + targetAccountId + ":" + role, () =>
        {
            string a = _w.RankOf(guildId, _me), t = _w.RankOf(guildId, targetAccountId);
            if (role != "R1" && role != "R2" && role != "R3" && role != "R4") return false;
            bool allowed = (a == "R5" && t != null && t != "R5") || (a == "R4" && t != null && t != "R5" && FakeGuildWorld.Rank(role) <= 3);
            if (!allowed) return false;
            _w.Guilds[guildId].Ranks[targetAccountId] = role;
            return true;
        });

        public Task<RealmResult> TransferLeadershipAsync(string guildId, string targetAccountId, string requestId) => Mutate(requestId, "transfer:" + guildId + ":" + targetAccountId, () =>
        {
            string a = _w.RankOf(guildId, _me), t = _w.RankOf(guildId, targetAccountId);
            if (a != "R5" || t == null || targetAccountId == _me) return false;
            FakeGuildWorld.Guild g = _w.Guilds[guildId];
            g.Ranks[_me] = "R4"; g.Ranks[targetAccountId] = "R5"; g.Leader = targetAccountId;
            return true;
        });

        public GuildReadStatus LastReadStatus { get; private set; }

        public Task<GuildView> GetMyGuildAsync()
        {
            LastReadStatus = Fail != RealmCode.Success ? GuildReadStatus.Offline : GuildReadStatus.Ok;
            if (Fail != RealmCode.Success) return Task.FromResult<GuildView>(null);
            foreach (FakeGuildWorld.Guild g in _w.Guilds.Values)
            {
                if (!g.Ranks.ContainsKey(_me)) continue;
                var v = new GuildView { GuildId = g.Id, Name = g.Name, MyRank = g.Ranks[_me], MyAccountId = _me, MemberCap = FakeGuildWorld.MaxMembers };
                foreach (var kv in g.Ranks.OrderByDescending(x => FakeGuildWorld.Rank(x.Value)).ThenBy(x => x.Key))
                    v.Members.Add(new GuildMemberView { AccountId = kv.Key, Name = _w.Names.TryGetValue(kv.Key, out string n) ? n : kv.Key, Rank = kv.Value, Online = kv.Key == _me });
                _w.Contribution.TryGetValue(g.Id + "|" + _me, out long c);
                v.Contribution = c;
                v.DonatedTodayMask = _w.DonatedDay.Date == _w.Clock().Date && _w.DonatedToday.TryGetValue(g.Id + "|" + _me, out int m) ? m : 0;
                return Task.FromResult(v);
            }
            return Task.FromResult<GuildView>(null);
        }

        public Task<List<GuildRowView>> ListGuildsAsync(string search)
        {
            var rows = new List<GuildRowView>();
            LastReadStatus = Fail != RealmCode.Success ? GuildReadStatus.Offline : GuildReadStatus.Ok;
            if (Fail != RealmCode.Success) return Task.FromResult(rows);
            foreach (FakeGuildWorld.Guild g in _w.Guilds.Values)
                if (string.IsNullOrEmpty(search) || g.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    rows.Add(new GuildRowView { GuildId = g.Id, Name = g.Name, Leader = _w.Names.TryGetValue(g.Leader, out string n) ? n : g.Leader, Members = g.Ranks.Count });
            return Task.FromResult(rows);
        }

        /// <summary>A donation is one of the three fixed amounts, once each per UTC day; it adds that tier's Contribution (10 / 25 / 50). The receipt is the only proof the client gets that the Gold may be taken.</summary>
        public Task<RealmResult> DonateAsync(string guildId, long amount, string requestId) => Mutate(requestId, "donate:" + guildId + ":" + amount, () =>
        {
            int tier = Array.IndexOf(FakeGuildWorld.DonationTiers, (int)amount);
            if (tier < 0 || _w.RankOf(guildId, _me) == null) return false;
            DateTime today = _w.Clock().Date;
            if (_w.DonatedDay.Date != today) { _w.DonatedToday.Clear(); _w.DonatedDay = today; }
            string key = guildId + "|" + _me;
            _w.DonatedToday.TryGetValue(key, out int mask);
            if ((mask & (1 << tier)) != 0) return false;      // that tier was already given today
            _w.DonatedToday[key] = mask | (1 << tier);
            _w.Contribution.TryGetValue(key, out long balance);
            _w.Contribution[key] = balance + FakeGuildWorld.DonationContribution[tier];
            return true;
        });

        public Task<RealmResult> PurchaseRelocationWritAsync(string guildId, string requestId) => Mutate(requestId, "writ:" + guildId, () =>
        {
            string key = guildId + "|" + _me;
            _w.Contribution.TryGetValue(key, out long balance);
            DateTime now = _w.Clock();
            if (balance < FakeGuildWorld.WritCost) return false;
            if (_w.LastWrit.TryGetValue(key, out DateTime last) && now.Date <= last.Date.AddDays(FakeGuildWorld.WritDays - 1)) return false;
            _w.Contribution[key] = balance - FakeGuildWorld.WritCost;
            _w.LastWrit[key] = now;
            return true;
        });
    }

    /// <summary>The real service through Cloud Code (docs/REALM_CLIENT_ROUTES.md: module Realm, the Guild* functions with camelCase arguments).</summary>
    public sealed class UnityGuildGateway : IGuildGateway
    {
        [Serializable] private sealed class MineMember { public string accountId, rank; }
        [Serializable] private sealed class MineGuild { public string guildId, nameKey, leaderAccountId, myRank; public long contribution; }
        [Serializable] private sealed class MineReply { public string code; public MineGuild guild; public MineMember[] members; }
        [Serializable] private sealed class ListRow { public string guildId, nameKey, leaderAccountId; public int memberCount; }
        [Serializable] private sealed class ListReply { public string code; public ListRow[] guilds; }

        public GuildReadStatus LastReadStatus { get; private set; }

        private static string MyAccountId()
        {
            try { return Unity.Services.Authentication.AuthenticationService.Instance.PlayerId ?? string.Empty; } catch (Exception) { return string.Empty; }
        }

        /// <summary>GuildGetMine (docs/REALM_CLIENT_ROUTES.md, Guild reads). Members come with account ids and ranks only, so they are shown by the neutral id-free marker. The donation mask is not in the reply: the server answers Conflict for a tier already given today.</summary>
        public async Task<GuildView> GetMyGuildAsync()
        {
            MineReply r = await RealmCloudCode.CallRawAsync<MineReply>("GuildGetMine", new Dictionary<string, object>());
            if (r == null || RealmCloudCode.ParseCode(r.code) != RealmCode.Success) { LastReadStatus = GuildReadStatus.Offline; return null; }
            LastReadStatus = GuildReadStatus.Ok;
            if (r.guild == null) return null;
            var v = new GuildView { GuildId = r.guild.guildId, Name = r.guild.nameKey, MyRank = r.guild.myRank, MyAccountId = MyAccountId(), Contribution = r.guild.contribution };
            if (r.members != null)
                foreach (MineMember m in r.members) if (m != null) v.Members.Add(new GuildMemberView { AccountId = m.accountId, Name = MyriadOfDragons.UI.ChatSocialPresenter.AliasForSender(m.accountId), Rank = m.rank });
            v.Members.Sort((a, b) => FakeGuildWorld.Rank(b.Rank).CompareTo(FakeGuildWorld.Rank(a.Rank)));
            return v;
        }

        public async Task<System.Collections.Generic.List<GuildRowView>> ListGuildsAsync(string search)
        {
            var rows = new System.Collections.Generic.List<GuildRowView>();
            ListReply r = await RealmCloudCode.CallRawAsync<ListReply>("GuildList", new Dictionary<string, object> { { "page", 1 }, { "pageSize", 20 }, { "query", search ?? string.Empty } });
            if (r == null || RealmCloudCode.ParseCode(r.code) != RealmCode.Success) { LastReadStatus = GuildReadStatus.Offline; return rows; }
            LastReadStatus = GuildReadStatus.Ok;
            if (r.guilds != null)
                foreach (ListRow g in r.guilds) if (g != null) rows.Add(new GuildRowView { GuildId = g.guildId, Name = g.nameKey, Leader = MyriadOfDragons.UI.ChatSocialPresenter.AliasForSender(g.leaderAccountId), Members = g.memberCount });
            return rows;
        }

        public Task<RealmResult> CreateAsync(string name, bool linked, string requestId) => RealmCloudCode.CallAsync("GuildCreate", new Dictionary<string, object> { { "name", name }, { "requestId", requestId }, { "linked", linked } });
        public Task<RealmResult> JoinAsync(string guildId, string requestId) => RealmCloudCode.CallAsync("GuildJoin", new Dictionary<string, object> { { "guildId", guildId }, { "requestId", requestId } });
        public Task<RealmResult> LeaveAsync(string guildId, string requestId) => RealmCloudCode.CallAsync("GuildLeave", new Dictionary<string, object> { { "guildId", guildId }, { "requestId", requestId } });
        public Task<RealmResult> KickAsync(string guildId, string targetAccountId, string requestId) => RealmCloudCode.CallAsync("GuildKick", new Dictionary<string, object> { { "guildId", guildId }, { "targetAccountId", targetAccountId }, { "requestId", requestId } });
        public Task<RealmResult> SetRoleAsync(string guildId, string targetAccountId, string role, string requestId) => RealmCloudCode.CallAsync("GuildRole", new Dictionary<string, object> { { "guildId", guildId }, { "targetAccountId", targetAccountId }, { "role", role }, { "requestId", requestId } });
        public Task<RealmResult> TransferLeadershipAsync(string guildId, string targetAccountId, string requestId) => RealmCloudCode.CallAsync("GuildTransfer", new Dictionary<string, object> { { "guildId", guildId }, { "targetAccountId", targetAccountId }, { "requestId", requestId } });
        public Task<RealmResult> PurchaseRelocationWritAsync(string guildId, string requestId) => RealmCloudCode.CallAsync("GuildRelocationWrit", new Dictionary<string, object> { { "guildId", guildId }, { "requestId", requestId } });
        public Task<RealmResult> DonateAsync(string guildId, long amount, string requestId) => RealmCloudCode.CallAsync("GuildDonation", new Dictionary<string, object> { { "guildId", guildId }, { "amount", amount }, { "requestId", requestId } });
    }

    /// <summary>Guild actions with stable request ids: each action keeps ONE id until the server has answered (a definitive answer, success or refusal), so a tap that is retried after a dropped answer replays instead of repeating. An
    /// offline or unavailable answer keeps the id. <see cref="RealmCopy.For"/> gives the neutral line for a failure.</summary>
    public sealed class GuildClient
    {
        private readonly IGuildGateway _gateway;
        public GuildClient(IGuildGateway gateway) { _gateway = gateway; }

        private static async Task<RealmResult> Run(string intent, Func<string, Task<RealmResult>> call)
        {
            RealmResult r = await call(RealmRequestIds.Intent(intent));
            if (r.Code != RealmCode.Offline && r.Code != RealmCode.Unavailable && r.Code != RealmCode.StorageFailure) RealmRequestIds.Done(intent);
            return r;
        }

        public GuildReadStatus LastReadStatus => _gateway.LastReadStatus;
        public Task<GuildView> GetMyGuildAsync() => _gateway.GetMyGuildAsync();
        public Task<System.Collections.Generic.List<GuildRowView>> ListGuildsAsync(string search) => _gateway.ListGuildsAsync(search);
        public Task<RealmResult> CreateAsync(string name, bool linked) => Run("guild:create:" + name, id => _gateway.CreateAsync(name, linked, id));
        public Task<RealmResult> JoinAsync(string guildId) => Run("guild:join:" + guildId, id => _gateway.JoinAsync(guildId, id));
        public Task<RealmResult> LeaveAsync(string guildId) => Run("guild:leave:" + guildId, id => _gateway.LeaveAsync(guildId, id));
        public Task<RealmResult> KickAsync(string guildId, string target) => Run("guild:kick:" + guildId + ":" + target, id => _gateway.KickAsync(guildId, target, id));
        public Task<RealmResult> SetRoleAsync(string guildId, string target, string role) => Run("guild:role:" + guildId + ":" + target + ":" + role, id => _gateway.SetRoleAsync(guildId, target, role, id));
        public Task<RealmResult> TransferLeadershipAsync(string guildId, string target) => Run("guild:transfer:" + guildId + ":" + target, id => _gateway.TransferLeadershipAsync(guildId, target, id));
        public Task<RealmResult> PurchaseRelocationWritAsync(string guildId) => Run("guild:writ:" + guildId, id => _gateway.PurchaseRelocationWritAsync(guildId, id));
        public Task<RealmResult> DonateAsync(string guildId, long amount) => Run("guild:donate:" + guildId + ":" + amount, id => _gateway.DonateAsync(guildId, amount, id));
    }

    public static class GuildServices
    {
        private static readonly FakeGuildWorld ReviewWorld = new FakeGuildWorld();

        public const string ReviewAccount = "review-player";
        private static bool _seeded;

        /// <summary>The review build's guild world: Knights of Avalor with a few members (this player is an R2), and two other guilds to join. These members exist ONLY here, in the fake: no screen carries them.</summary>
        public static FakeGuildWorld SeedReviewWorld(FakeGuildWorld w, string playerName = "Rorik")
        {
            void Guild(string id, string name, string leader, string leaderName, int fillers)
            {
                var g = new FakeGuildWorld.Guild { Id = id, Name = name, Leader = leader };
                g.Ranks[leader] = "R5"; w.Names[leader] = leaderName; w.Guilds[id] = g;
                for (int i = 0; i < fillers; i++) g.Ranks[id + "-m" + i] = "R1";
            }
            Guild("g-avalor", "Knights of Avalor", "m-thorne", "Thorne", 0);
            FakeGuildWorld.Guild a = w.Guilds["g-avalor"];
            a.Ranks["m-kaelith"] = "R4"; w.Names["m-kaelith"] = "Kaelith";
            a.Ranks["m-elena"] = "R3"; w.Names["m-elena"] = "Elena";
            a.Ranks[ReviewAccount] = "R2"; w.Names[ReviewAccount] = playerName;
            a.Ranks["m-brann"] = "R1"; w.Names["m-brann"] = "Brann";
            a.Ranks["m-mira"] = "R1"; w.Names["m-mira"] = "Mira";
            Guild("g-ember", "Ember Vanguard", "m-vaela", "Vaela", 21);
            Guild("g-oath", "Silent Oath", "m-maro", "Maro", 13);
            return w;
        }

        public static IGuildGateway Gateway()
        {
            if (!MyriadOfDragons.Metagame.ReviewBuild.IsOn && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) return new UnityGuildGateway();
            if (!_seeded) { SeedReviewWorld(ReviewWorld); _seeded = true; }
            return new FakeGuildGateway(ReviewWorld, ReviewAccount);
        }
        public static GuildClient Client() => new GuildClient(Gateway());
    }
}
