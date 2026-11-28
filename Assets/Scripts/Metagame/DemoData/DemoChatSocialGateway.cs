using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyriadOfDragons.Metagame.DemoData
{
    /// <summary>In-memory fake chat for the closed test. Six channels (World/global, Guild, Party, System, Trade, Recruitment) plus Event are seeded with 80+ lines from named riders in several
    /// languages, spread over the last three days so the history, day separators, language chips and the test translator all have something to show; posting appends
    /// to this object only. No network, no account ids, nothing persisted. Channel ids are matched case-insensitively against
    /// the channel's own name, so it needs no knowledge of real channel ids; any other channel starts empty.</summary>
    public sealed class DemoChatSocialGateway : IChatSocialGateway
        , IDemoDataSource
    {
        public const string DemoSenderPrefix = "demo-rider-";
        public static readonly string[] SenderNames = { "Lyraelle", "Dorian", "Brenna", "Cassian", "Elowen", "Fenwick", "Gwyn", "Maro", "Vaela", "Kaelith" };
        public const string DemoOwnSenderId = "demo-self";

        /// <summary>Seed line language: a "xx|" prefix names the message language (en when absent).</summary>
        private static void SplitLang(string raw, out string lang, out string text)
        {
            int bar = raw.IndexOf('|');
            if (bar > 0 && bar <= 6) { lang = raw.Substring(0, bar); text = raw.Substring(bar + 1); }
            else { lang = "en"; text = raw; }
        }

        private readonly long _anchorUtcMs = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        private readonly Dictionary<string, List<ChatMessageDto>> _byChannel = new Dictionary<string, List<ChatMessageDto>>();
        private int _next = 1000;

        private static readonly string[] GlobalLines =
        {
            "Anyone running the Memory Expedition today?",
            "The new Frontier map looks great.",
            "Looking for a guild, I am a casual rider.",
            "Gift sent! Thanks Dorian.",
            "Welcome, riders. Please keep chat friendly.",
            "Good luck on the next Campaign stage!",
            "Just cleared chapter three on my first try.",
            "Which formation works best against the Ashen Lantern deck?",
            "Try keeping your tank in the front slot and spells for the clash.",
            "Anyone else seeing the dragon banner on the Home screen?",
            "I pulled a rare card from the daily chest, what a morning.",
            "Remember to claim your daily login reward.",
            "The Bazaar has some fair prices today.",
            "Does the Academy upgrade take long to finish?",
            "About an hour at the first level, then it grows.",
            "Thanks for the tip, Vaela.",
            "My squad keeps losing the clash round. Any advice?",
            "Raise your resource gain before you add more attackers.",
            "That helped a lot, thank you!",
            "Looking for two more riders for the Guild Expedition.",
            "I can join after my shift tonight.",
            "Good night, riders. See you tomorrow.",
            "ja|こんにちは、今日のイベントはいつからですか？",
            "ko|안녕하세요! 길드에 신규 가입했어요.",
            "pt-BR|Bom dia, pessoal! Alguém quer fazer uma expedição?",
            "es-419|¡Hola a todos! Estoy probando la prueba cerrada.",
            "de|Guten Abend! Wer hat Lust auf die Expedition?",
            "ms|Selamat petang semua! Ada sesiapa mahu berpasukan?",
            "en|Knights of Avalor are recruiting two riders for tonight's expedition.",
            "en|Guild recruitment is open tonight — two rider slots remain.",
        };

        private static readonly string[] GuildLines =
        {
            "Formation is ready for review.",
            "The Campaign map is open.",
            "I am checking the Academy screen.",
            "The War Room puzzle awaits another attempt.",
            "Deck Builder changes are ready to inspect.",
            "Returning to Empire after the match.",
            "Officers, please check the donation board.",
            "I donated twice today, the bar is almost full.",
            "Who is leading the Expedition run tonight?",
            "I can lead it, meet at the Guild Hall at eight.",
            "Please keep your chat polite, new riders are watching.",
            "Welcome to the guild, new members!",
            "Thank you, glad to be here.",
            "Research queue is empty, who picks the next upgrade?",
            "Banner Lore first, it helps everyone.",
            "Agreed, I will start it now.",
            "Embassy Help is open, tap it when you can.",
            "Well fought today, everyone.",
            "ko|오늘 길드 기부 감사합니다!",
            "de|Die Forschung ist fast fertig, danke an alle.",
        };

        private static readonly string[] TradingLines =
        {
            "Looking for a spare Iron Sigil.",
            "Swapping a Ruby Charm for anything useful.",
            "Anyone selling a Frost Rune?",
            "Prices are per item. Check twice before you trade.",
            "Thanks Brenna, trade done.",
            "pt-BR|Troco uma runa de gelo por um selo de ferro.",
            "es-419|Vendo un amuleto de rubí, precio justo.",
        };

        private static readonly string[] EventLines =
        {
            "The Guild Expedition week has started.",
            "Reminder: check the Events hub for rewards.",
            "Event tracks reset on Monday.",
            "Good luck everyone this week!",
            "Cassian finished the event track.",
        };

        private static readonly string[] SystemLines =
        {
            "Maintenance is planned for Sunday at 02:00 UTC.",
            "New season rewards are live.",
            "Please report anything that breaks the rules.",
            "This is a closed test build. Progress may be reset.",
        };

        private static readonly string[] PartyLines =
        {
            "Party formed. Ready when you are.",
            "I will take the front slot.",
            "Spells in the clash, please.",
            "ja|準備できました。",
            "Starting the stage in ten seconds.",
            "Nice clear, that went smoothly.",
            "pt-BR|Boa luta, pessoal!",
            "Same time tomorrow?",
            "Sounds good, see you then.",
        };

        private static readonly string[] RecruitmentLines =
        {
            "Knights of Avalor are recruiting active riders.",
            "Casual guild, daily donations only.",
            "Looking for a guild that plays at night.",
            "ko|길드원을 모집합니다. 환영해요!",
            "de|Wir suchen aktive Spieler für die Expedition.",
            "es-419|Buscamos jinetes nuevos, todos son bienvenidos.",
            "ms|Kami mencari ahli baharu yang aktif.",
        };

        private static string[] SeedFor(string key)
        {
            if (key.Contains("guild")) return GuildLines;
            if (key.Contains("global")) return GlobalLines;
            if (key.Contains("trad")) return TradingLines;
            if (key.Contains("event")) return EventLines;
            if (key.Contains("system") || key.Contains("broadcast")) return SystemLines;
            if (key.Contains("party")) return PartyLines;
            if (key.Contains("recruit")) return RecruitmentLines;
            return null;
        }

        private List<ChatMessageDto> Channel(string channelId)
        {
            string key = (channelId ?? string.Empty).ToLowerInvariant();
            if (_byChannel.TryGetValue(key, out List<ChatMessageDto> list)) return list;
            list = new List<ChatMessageDto>();
            string[] seed = SeedFor(key);
            if (seed != null)
            {
                const long ThreeDaysMs = 3L * 24 * 3600 * 1000;      // the lines span the last ~3 days, newest a few minutes ago
                long span = ThreeDaysMs - 3600000L, step = seed.Length > 1 ? span / (seed.Length - 1) : 0L;
                bool system = key.Contains("system") || key.Contains("broadcast");
                for (int i = 0; i < seed.Length; i++)
                {
                    SplitLang(seed[i], out string lang, out string text);
                    list.Add(new ChatMessageDto
                    {
                        id = "demo-msg-" + (_next++),
                        senderAccountId = DemoSenderPrefix + (i % SenderNames.Length + 1),
                        senderAlias = system ? "System" : SenderNames[i % SenderNames.Length],
                        text = text,
                        lang = lang,
                        sentUtcMs = _anchorUtcMs - 120000L - (seed.Length - 1 - i) * step,
                    });
                }
            }
            _byChannel[key] = list;
            return list;
        }

        public Task<PostChatMessageGatewayResult> PostMessageAsync(string channelId, string text, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(channelId) || string.IsNullOrWhiteSpace(text))
                return Task.FromResult(new PostChatMessageGatewayResult { errorCode = "INVALID_REQUEST" });
            List<ChatMessageDto> list = Channel(channelId);
            string id = "demo-msg-" + (_next++);
            list.Add(new ChatMessageDto
            {
                id = id,
                senderAccountId = DemoOwnSenderId,
                text = text,
                sentUtcMs = System.Math.Max(_anchorUtcMs, list.Count > 0 ? list[list.Count - 1].sentUtcMs + 1000L : _anchorUtcMs),
            });
            return Task.FromResult(new PostChatMessageGatewayResult { success = true, messageId = id });
        }

        /// <summary>Newest first, like the real gateway.</summary>
        public Task<FetchChatHistoryGatewayResult> FetchChannelHistoryAsync(string channelId, int limit, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(channelId))
                return Task.FromResult(new FetchChatHistoryGatewayResult { errorCode = "INVALID_REQUEST" });
            List<ChatMessageDto> list = Channel(channelId);
            var result = new List<ChatMessageDto>();
            for (int i = list.Count - 1; i >= 0 && (limit <= 0 || result.Count < limit); i--) result.Add(list[i]);
            return Task.FromResult(new FetchChatHistoryGatewayResult { success = true, messages = result });
        }
    }
}
