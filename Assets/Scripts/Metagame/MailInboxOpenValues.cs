namespace MyriadOfDragons.Metagame
{
    /// <summary>
    /// MAIL art-shell copy/layout constants only. MS-CC11-053/068: the real interaction (row
    /// select, detail fetch, mark-read) is wired directly in MailInboxPresenter against the real
    /// beta Mail client (MyriadOfDragons.Frontier.MailClient) - this class no longer owns a
    /// refuse-everything action seam. Attachments/rewards remain excluded, per the approved
    /// three-endpoint contract, not because anything here still refuses.
    /// </summary>
    public static class MailInboxOpenValues
    {
        public static string RuntimePlaceholder => "[runtime]";
        /// <summary>Short, player-facing default status copy for the shell's StatusLine before a
        /// real inbox has loaded, or once it has loaded with nothing unread. Carries no design
        /// numbers - a shell line must not become a second source for live values.</summary>
        public static string PlayerStatus => "No mail yet.";

        public const int VisibleRowCount = 6;
    }
}
