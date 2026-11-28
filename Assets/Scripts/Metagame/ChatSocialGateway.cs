using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;

namespace MyriadOfDragons.Metagame
{
    [Serializable]
    public sealed class PostChatMessageGatewayResult
    {
        public bool success;
        public string messageId;
        public string errorCode;
    }

    [Serializable]
    public sealed class ChatMessageDto
    {
        public string id;
        public string senderAccountId;
        /// <summary>The sender's public display name when the gateway supplies one; empty means the screen shows its neutral id-free marker.</summary>
        public string senderAlias;
        public string text;
        public long sentUtcMs;
        /// <summary>The language the message was written in (a code such as "ja" or "pt-BR") when the server knows it; empty = unknown, which the language filter always shows.</summary>
        public string lang;
    }

    [Serializable]
    public sealed class FetchChatHistoryGatewayResult
    {
        public bool success;
        public List<ChatMessageDto> messages;
        public string errorCode;
    }

    /// <summary>Real client gateway for the live, deployed Chat CloudCode module
    /// (nonprod-validation, see docs/LOCKED_DECISIONS_REGISTER.md "Beta social screens: OPTION B
    /// LOCKED"). Mirrors IBazaarGateway's own shape exactly.</summary>
    public interface IChatSocialGateway
    {
        Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken cancellationToken);
        Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken cancellationToken);
    }

    public sealed class UnityCloudCodeChatSocialGateway : IChatSocialGateway
    {
        private const string ModuleName = "Chat";

        public async Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(channelId) || string.IsNullOrWhiteSpace(text))
                return new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" };

            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat)) return new PostChatMessageGatewayResult { errorCode = MyriadOfDragons.Metagame.ReleaseFlags.UnavailableCode };
            PostChatMessageGatewayResult reply = await MyriadOfDragons.Realm.NetworkTimeout.Run(CallAsync<PostChatMessageGatewayResult>("PostChatMessage", new Dictionary<string, object> { { "channelId", channelId }, { "text", text } }, cancellationToken)).ConfigureAwait(false);      // MT-49: at most 8 s
            return reply ?? new PostChatMessageGatewayResult { errorCode = "OFFLINE" };
        }

        public async Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(channelId))
                return new FetchChatHistoryGatewayResult { errorCode = "INVALID_REQUEST" };

            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat)) return new FetchChatHistoryGatewayResult { errorCode = MyriadOfDragons.Metagame.ReleaseFlags.UnavailableCode };
            FetchChatHistoryGatewayResult reply = await MyriadOfDragons.Realm.NetworkTimeout.Run(CallAsync<FetchChatHistoryGatewayResult>("FetchChatHistory", new Dictionary<string, object> { { "channelId", channelId }, { "limit", limit } }, cancellationToken)).ConfigureAwait(false);      // MT-49: at most 8 s
            return reply ?? new FetchChatHistoryGatewayResult { errorCode = "OFFLINE" };
        }

        private static async Task<T> CallAsync<T>(string function, Dictionary<string, object> request, CancellationToken cancellationToken)
        {
            await EnsureSignedInAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(ModuleName, function, new Dictionary<string, object> { { "request", request } }).ConfigureAwait(false);
        }

        private static async Task EnsureSignedInAsync(CancellationToken cancellationToken)
        {
            if (!MyriadOfDragons.Metagame.ReleaseFlags.ModuleEnabled(MyriadOfDragons.Metagame.ReleaseFlags.Module.Chat)) throw new System.InvalidOperationException("Social/network disabled in this build.");
            await UnityServices.InitializeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync().ConfigureAwait(false);
            }
        }
    }
}
