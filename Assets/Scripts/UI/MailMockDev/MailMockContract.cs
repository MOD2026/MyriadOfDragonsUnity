#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;

namespace MyriadOfDragons.UI.MailMockDev
{
    /// <summary>
    /// CC12-MS-MAIL-MOCK-CONTRACT-PROTOTYPE-216 / CC12-MS-UI-GAP-CLOSURE-218 part C.
    ///
    /// DEV/MOCK ONLY - entirely isolated from the real, production Mail contract
    /// (Assets/Scripts/Frontier/MailContracts.cs, MailClient.cs, MailGateway.cs, BE module
    /// "Mail"). Nothing in this namespace is referenced by, or calls into, any production
    /// script - this whole folder can be deleted without touching the real inbox flow in any
    /// way. Compiled out of every production/release player build by the #if above: this type
    /// does not exist at all outside the Editor or a Development Build.
    ///
    /// Exists only so the composer/Send surface this package prototypes (which the real,
    /// approved Mail contract deliberately does not have - see MailContracts.cs's own "player-
    /// to-player mail... deliberately absent" note) can be inspected against a deterministic,
    /// in-memory, local mock - never a real network call, never real player data, never a real
    /// reward or currency effect.
    /// </summary>
    [Serializable]
    public sealed class MailMockMessageDto
    {
        public string messageId = string.Empty;
        public string senderDisplayName = string.Empty;
        public string subject = string.Empty;
        public string body = string.Empty;
        public bool read;

        /// <summary>Optional - empty string means no attachment. Mock preview text only, never a
        /// real reward/currency grant (the real contract has no attachments at all).</summary>
        public string attachmentPreview = string.Empty;
    }

    [Serializable]
    public sealed class MailMockSendResult
    {
        public bool success;
        public string messageId = string.Empty;
        public string statusMessage = string.Empty;
    }

    /// <summary>Deterministic, in-memory, local-only mock inbox + Send. No I/O, no randomness,
    /// no persistence beyond this object's own lifetime - a fresh instance always starts from the
    /// same seeded inbox, and Send always produces the same next deterministic id for a given
    /// call count, so the prototype is reproducible run to run.</summary>
    public sealed class MailMockService
    {
        private readonly List<MailMockMessageDto> _messages;
        private int _sendCounter;

        public MailMockService()
        {
            _messages = new List<MailMockMessageDto>
            {
                new MailMockMessageDto
                {
                    messageId = "mock-msg-001",
                    senderDisplayName = "Guild Herald",
                    subject = "Welcome to the Guild Hall",
                    body = "This is mock inbox text for UI inspection only - not a real message.",
                    read = false,
                    attachmentPreview = string.Empty,
                },
                new MailMockMessageDto
                {
                    messageId = "mock-msg-002",
                    senderDisplayName = "Quartermaster",
                    subject = "Supply Manifest Attached",
                    body = "Mock body text with a mock attachment preview below, for layout inspection only.",
                    read = false,
                    attachmentPreview = "Attachment: Supply_Manifest.txt (mock, not a real file)",
                },
                new MailMockMessageDto
                {
                    messageId = "mock-msg-003",
                    senderDisplayName = "System",
                    subject = "Read Receipt Example",
                    body = "This mock message starts already marked read, to preview the read-state treatment.",
                    read = true,
                    attachmentPreview = string.Empty,
                },
            };
        }

        public IReadOnlyList<MailMockMessageDto> GetInbox() => _messages;

        public MailMockMessageDto GetDetail(string messageId)
        {
            foreach (MailMockMessageDto m in _messages)
                if (string.Equals(m.messageId, messageId, StringComparison.Ordinal)) return m;
            return null;
        }

        public void MarkRead(string messageId)
        {
            MailMockMessageDto m = GetDetail(messageId);
            if (m != null) m.read = true;
        }

        /// <summary>Deterministic mock Send - never a real network call. Rejects an empty subject
        /// exactly like a real contract would reject a malformed request, so the prototype also
        /// shows a believable failure state without fabricating a success.</summary>
        public MailMockSendResult Send(string toDisplayName, string subject, string body)
        {
            if (string.IsNullOrEmpty(subject))
            {
                return new MailMockSendResult
                {
                    success = false,
                    messageId = string.Empty,
                    statusMessage = "MOCK: subject is required.",
                };
            }

            _sendCounter++;
            string id = "mock-sent-" + _sendCounter.ToString("000");
            return new MailMockSendResult
            {
                success = true,
                messageId = id,
                statusMessage = "MOCK: queued (not sent) as " + id,
            };
        }
    }
}
#endif
