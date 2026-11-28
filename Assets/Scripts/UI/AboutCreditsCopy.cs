using MyriadOfDragons.Account;

namespace MyriadOfDragons.UI
{
    public static class AboutCreditsCopy
    {
        public static string Build(string gameName, string version, string notices)
        {
            string ai = StringTable.T("about.ai_generated_content", "Some art and 3D models in this game were created with AI tools (including Tencent Hunyuan 3D) and are labelled as AI-generated.");
            string thirdParty = StringTable.T("about.third_party_notices", "Third-party notices");
            string fonts = StringTable.T("about.fonts", "Fonts: Noto Sans, Cinzel Decorative, Inter and Lilita One. All are open-licence fonts; their OFL text files ship in Resources/Fonts.");
            string support = StringTable.F("about.support_email", "Support: {0}", PrivacyUrls.SupportEmail);
            return gameName + "\n" + StringTable.F("settings.version", "Version {0}", version) + "\n\n" + ai + "\n\n" + thirdParty + "\n" + (notices ?? string.Empty) + "\n\n" + fonts + "\n\n" + support;
        }
    }
}
