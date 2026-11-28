namespace MyriadOfDragons.Account
{
    /// <summary>MT-43: the one place the privacy, terms, account-deletion and contact addresses live. The consent screen, the Settings and Legal pages and the delete-account and export entry points all read them through <see cref="MyriadOfDragons.UI.SettingsLinks"/>
    /// (which lets Resources/Config/settings_links.json override a value, for example a staging site) or directly from here. Nothing else in the game hardcodes a legal or contact address.</summary>
    public static class PrivacyUrls
    {
        // CR-512: the legal pages live on the free Google Site of the studio (no pages exist on thebridged.co); the e-mail addresses below stay @thebridged.co
        public const string Site = "https://sites.google.com/thebridged.co/myriad-of-dragons";
        public const string Privacy = Site + "/privacy";
        public const string Terms = Site + "/terms";
        public const string DeleteAccount = Site + "/delete-account";

        // MT-46 / CR-512: the Bahasa Malaysia links shown next to the English ones when the device region is Malaysia. Each Google Site page holds English and Malay, so they are the SAME address.
        public const string PrivacyMs = Privacy;
        public const string TermsMs = Terms;
        public const string DeleteAccountMs = DeleteAccount;
        public const string MalayLabel = "BAHASA MALAYSIA";

        /// <summary>True for the Malaysian region code (the device region from <see cref="ConsentRegions.DeviceRegion"/>).</summary>
        public static bool IsMalaysia(string regionCode) => string.Equals(regionCode, "MY", System.StringComparison.OrdinalIgnoreCase);
        public const string SupportEmail = "support@thebridged.co";
        public const string PrivacyEmail = "privacy@thebridged.co";
        public const string SupportLink = "mailto:" + SupportEmail;
        public const string PrivacyMailLink = "mailto:" + PrivacyEmail;

        /// <summary>Every web link above, for tests and the release gate.</summary>
        public static readonly string[] WebLinks = { Site, Privacy, Terms, DeleteAccount, PrivacyMs, TermsMs, DeleteAccountMs };
    }
}
