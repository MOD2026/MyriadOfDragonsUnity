using UnityEngine;

namespace MyriadOfDragons.UI
{
    /// <summary>MS-50: the Help and Legal links, read from config (Resources/Config/settings_links.json: {"terms":"","privacy":"","support":""}). A link with no URL is not
    /// shown at all (never a dead button). No file, or an empty value, means the link is hidden.</summary>
    public static class SettingsLinks
    {
        public const string ConfigResource = "Config/settings_links";

        [System.Serializable]
        private sealed class Config { public string terms; public string privacy_policy; public string privacy; public string support; public string deletion_request; public string licences; }

        public readonly struct Link
        {
            public readonly string Label, Url;
            public Link(string label, string url) { Label = label; Url = url; }
        }

        /// <summary>The links that have a URL, in display order.</summary>
        public static System.Collections.Generic.List<Link> Available() => AvailableFor(MyriadOfDragons.Account.ConsentRegions.DeviceRegion());

        /// <summary>The links for a device region: in Malaysia (MY) each legal page also has its Bahasa Malaysia version right after the English one (MT-46), unless it is the same address (CR-514).</summary>
        public static System.Collections.Generic.List<Link> AvailableFor(string region)
        {
            var list = new System.Collections.Generic.List<Link>();
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            Config c = asset == null ? null : JsonUtility.FromJson<Config>(asset.text);
            if (c == null) c = new Config();      // MT-43: no file still gives the constants in PrivacyUrls
            bool my = MyriadOfDragons.Account.PrivacyUrls.IsMalaysia(region);
            Add(list, "TERMS OF SERVICE", Effective(c.terms, MyriadOfDragons.Account.PrivacyUrls.Terms));
            if (my) AddMalay(list, "TERMS OF SERVICE - " + MyriadOfDragons.Account.PrivacyUrls.MalayLabel, MyriadOfDragons.Account.PrivacyUrls.TermsMs);
            Add(list, "PRIVACY POLICY", Effective(string.IsNullOrWhiteSpace(c.privacy_policy) ? c.privacy : c.privacy_policy, MyriadOfDragons.Account.PrivacyUrls.Privacy));
            if (my) AddMalay(list, "PRIVACY POLICY - " + MyriadOfDragons.Account.PrivacyUrls.MalayLabel, MyriadOfDragons.Account.PrivacyUrls.PrivacyMs);
            Add(list, "SUPPORT", Effective(c.support, MyriadOfDragons.Account.PrivacyUrls.SupportLink));
            Add(list, "LICENCES", c.licences);
            Add(list, "DELETE ACCOUNT", Effective(c.deletion_request, MyriadOfDragons.Account.PrivacyUrls.DeleteAccount));
            if (my) AddMalay(list, "DELETE ACCOUNT - " + MyriadOfDragons.Account.PrivacyUrls.MalayLabel, MyriadOfDragons.Account.PrivacyUrls.DeleteAccountMs);      // the web page for a deletion or data request (the in-app flow is in Settings)
            Add(list, "PRIVACY CONTACT", MyriadOfDragons.Account.PrivacyUrls.PrivacyMailLink);
            return list;
        }

        /// <summary>COMPLIANCE-4: true when the terms or privacy link has a real http(s) URL (the Settings buttons are hidden otherwise).</summary>
        public static bool HasHelpLink(string key)
        {
            Config c = Load() ?? new Config();
            if (key == "terms") return Valid(Effective(c.terms, MyriadOfDragons.Account.PrivacyUrls.Terms)) != null;
            if (key == "privacy") return Valid(Effective(string.IsNullOrWhiteSpace(c.privacy_policy) ? c.privacy : c.privacy_policy, MyriadOfDragons.Account.PrivacyUrls.Privacy)) != null;
            return false;
        }

        private static string Valid(string url) =>
            !string.IsNullOrWhiteSpace(url) && (url.StartsWith("https://") || url.StartsWith("http://") || url.StartsWith("mailto:")) ? url.Trim() : null;

        /// <summary>The config value when it is set, else the constant (MT-43).</summary>
        private static string Effective(string configValue, string constant) => string.IsNullOrWhiteSpace(configValue) ? constant : configValue;

        private static Config Load()
        {
            TextAsset asset = Resources.Load<TextAsset>(ConfigResource);
            return asset == null ? null : JsonUtility.FromJson<Config>(asset.text);
        }

        /// <summary>MS-56: the data-deletion request URL (key deletion_request); null when absent or not http(s).</summary>
        public static string DeletionRequestUrl() => Valid(Effective(Load()?.deletion_request, MyriadOfDragons.Account.PrivacyUrls.DeleteAccount)); // the deletion_request key, else the delete-account page; never a privacy/support fallback

        public static string PrivacyUrl() { Config c = Load() ?? new Config(); return Valid(Effective(string.IsNullOrWhiteSpace(c.privacy_policy) ? c.privacy : c.privacy_policy, MyriadOfDragons.Account.PrivacyUrls.Privacy)); }

        public static string TermsUrl() => Valid(Effective(Load()?.terms, MyriadOfDragons.Account.PrivacyUrls.Terms));
        public static string SupportUrl() => Valid(Effective(Load()?.support, MyriadOfDragons.Account.PrivacyUrls.SupportLink));

        /// <summary>MS-56: the release gate (FR) calls this and FAILS the build when it is false: both the deletion-request URL and the privacy URL must be configured.</summary>
        public static bool ReleaseLinksComplete() => ReleaseLinksComplete(out _);

        /// <summary>Same check, listing the missing keys (deletion_request, privacy_policy, support) for the gate's failure message.</summary>
        public static bool ReleaseLinksComplete(out System.Collections.Generic.List<string> missing)
        {
            missing = new System.Collections.Generic.List<string>();
            if (DeletionRequestUrl() == null) missing.Add("deletion_request");
            if (PrivacyUrl() == null) missing.Add("privacy_policy");
            if (SupportUrl() == null) missing.Add("support");
            return missing.Count == 0;
        }

        /// <summary>CR-514: the Bahasa Malaysia row only when its address differs from every row already listed (the English page and the Malay page are one address on the Google Site, so the Malay row would be a duplicate).</summary>
        private static void AddMalay(System.Collections.Generic.List<Link> list, string label, string url)
        {
            if (Valid(url) == null) return;
            string trimmed = url.Trim();
            foreach (Link l in list) if (l.Url == trimmed) return;
            list.Add(new Link(label, trimmed));
        }

        private static void Add(System.Collections.Generic.List<Link> list, string label, string url)
        {
            if (Valid(url) != null) list.Add(new Link(label, url.Trim()));
        }
    }
}
