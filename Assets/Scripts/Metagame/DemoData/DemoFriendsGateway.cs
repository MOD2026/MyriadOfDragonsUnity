using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>In-memory fake friends list: twelve named riders (eleven accepted, one incoming request), each with a fixed online state (see <see cref="IsOnline"/>). Sending the daily gift
    /// succeeds locally only: it flips canGiftToday on this object and credits nothing. No network, no real ids.</summary>
    public sealed class DemoFriendsGateway : IFriendsGateway
        , IDemoDataSource
    {
        private readonly List<FriendSummaryDto> _friends = new List<FriendSummaryDto>();

        /// <summary>The names shown on the Friends screen (review build): ordinary names, no placeholder wording.</summary>
        public static readonly string[] Names = { "Aldric", "Brenna", "Cassian", "Dorian", "Elowen", "Fenwick", "Gwyn", "Isolde", "Torvan", "Maro", "Vaela", "Kaelith" };

        /// <summary>Fixed, deterministic online state per entry of <see cref="Names"/> (the friend DTO carries no presence field, so a screen asks here by name).</summary>
        private static readonly bool[] OnlineByIndex = { true, true, false, true, false, true, false, true, true, false, true, false };

        public static bool IsOnline(string name)
        {
            int i = System.Array.IndexOf(Names, name);
            return i >= 0 && OnlineByIndex[i];
        }

        /// <param name="empty">True for a player with no friends yet (the empty state).</param>
        public DemoFriendsGateway(bool empty = false)
        {
            for (int i = 1; i <= (empty ? 0 : 40); i++)
                _friends.Add(new FriendSummaryDto
                {
                    counterpartAliasId = Names[(i - 1) % Names.Length] + " " + (((i - 1) / Names.Length) + 1),
                    status = i == 40 ? "Pending" : "Accepted",
                    isOutgoingRequest = false,
                    canGiftToday = i != 40 && i % 3 != 0,
                    createdUtcMs = 1790812800000L + i * 3600000L,
                });
        }

        private FriendSummaryDto Find(string id) => _friends.Find(f => f.counterpartAliasId == id);

        public Task<ListFriendsGatewayResult> ListFriendsAsync(CancellationToken cancellationToken)
        {
            var copy = new List<FriendSummaryDto>();
            foreach (FriendSummaryDto f in _friends)
                copy.Add(new FriendSummaryDto
                {
                    counterpartAliasId = f.counterpartAliasId, status = f.status, isOutgoingRequest = f.isOutgoingRequest,
                    canGiftToday = f.canGiftToday, createdUtcMs = f.createdUtcMs,
                });
            return Task.FromResult(new ListFriendsGatewayResult { success = true, friends = copy });
        }

        public Task<GiftGatewayResult> SendDailyGiftAsync(string targetAccountId, CancellationToken cancellationToken)
        {
            FriendSummaryDto f = string.IsNullOrWhiteSpace(targetAccountId) ? null : Find(targetAccountId);
            if (f == null || f.status != "Accepted") return Task.FromResult(new GiftGatewayResult { errorCode = "INVALID_REQUEST" });
            if (!f.canGiftToday) return Task.FromResult(new GiftGatewayResult { errorCode = "ALREADY_GIFTED" });
            f.canGiftToday = false; // local only; nothing is credited anywhere
            return Task.FromResult(new GiftGatewayResult { success = true });
        }

        /// <summary>A request to a new name: recorded as an outgoing pending request (it never becomes a friend on its own). A name already in the list is refused.</summary>
        public Task<FriendGatewayResult> AddFriendAsync(string targetAccountId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(targetAccountId) || Find(targetAccountId) != null) return Task.FromResult(new FriendGatewayResult { errorCode = "INVALID_REQUEST" });
            _friends.Add(new FriendSummaryDto { counterpartAliasId = targetAccountId, status = "Pending", isOutgoingRequest = true, canGiftToday = false, createdUtcMs = 1790812800000L });
            return Task.FromResult(new FriendGatewayResult { success = true, status = "Pending" });
        }

        public Task<FriendGatewayResult> AcceptFriendAsync(string targetAccountId, CancellationToken cancellationToken)
        {
            FriendSummaryDto f = Find(targetAccountId);
            if (f == null || f.status != "Pending") return Task.FromResult(new FriendGatewayResult { errorCode = "INVALID_REQUEST" });
            f.status = "Accepted";
            return Task.FromResult(new FriendGatewayResult { success = true, status = f.status });
        }

        public Task<FriendGatewayResult> DeclineFriendAsync(string targetAccountId, CancellationToken cancellationToken)
            => RemoveLocal(targetAccountId, "Declined");

        public Task<FriendGatewayResult> RemoveFriendAsync(string targetAccountId, CancellationToken cancellationToken)
            => RemoveLocal(targetAccountId, "Removed");

        private Task<FriendGatewayResult> RemoveLocal(string id, string status)
        {
            FriendSummaryDto f = Find(id);
            if (f == null) return Task.FromResult(new FriendGatewayResult { errorCode = "INVALID_REQUEST" });
            _friends.Remove(f);
            return Task.FromResult(new FriendGatewayResult { success = true, status = status });
        }
    }
}
