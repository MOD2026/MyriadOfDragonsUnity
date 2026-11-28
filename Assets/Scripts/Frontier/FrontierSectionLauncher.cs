using System;
using UnityEngine;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Opens the Frontier shell directly on one section that is NOT a Frontier tab (D60): the Activities hub uses it for Cargo and
    /// Vein Relay. Creates its own client (demo gateway in the review build, the live one otherwise), selects the section, and on Back removes the
    /// shell and calls <paramref name="onBack"/> (the caller reopens its hub).</summary>
    public static class FrontierSectionLauncher
    {
        public static Cc10FrontierPresenter Open(GameObject host, string section, Action onBack)
        {
            if (host == null) return null;
            if (section == Cc10SystemId.Tavern) section = Cc10SystemId.Missions;      // P2536 (D79 / D87): the Tavern is the strip on top of Missions: every Tavern entry (Empire marker, Home tour, activities) opens the poster scene with the three mission cards (owner screenshot 15), not the flat four-row list that the bare Tavern section draws
            if (section == Cc10SystemId.Minigame && !MyriadOfDragons.Metagame.ReleaseFlags.VeinRelayVisible) { onBack?.Invoke(); return null; }      // MT-59: Vein Relay is hidden in the beta
            if (!MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled && !MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled) { onBack?.Invoke(); return null; }
            Cc10FrontierPresenter shell = host.GetComponent<Cc10FrontierPresenter>();
            if (shell == null) shell = host.AddComponent<Cc10FrontierPresenter>();
#if MOD_DEMO_DATA
            var client = new Cc10FrontierClient(new DemoCc10FrontierGateway());
#else
            var client = MyriadOfDragons.Metagame.ReleaseFlags.ClosedTestSandboxEnabled
                ? new Cc10FrontierClient(new DemoCc10FrontierGateway())
                : new Cc10FrontierClient(new UnityCloudCodeCc10FrontierGateway());
#endif
            shell.Initialize(onBack: () =>
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(shell); else UnityEngine.Object.DestroyImmediate(shell);
                onBack?.Invoke();
            }, client: client, guildId: () => client.GuildId);
            _ = client.RefreshGuildIdentityAsync();
            _ = client.RefreshAsync();
            shell.SelectSection(section);
            return shell;
        }

        /// <summary>D87: Missions is the sole jobs catalogue; the VANGUARD hub opens it here (the Frontier shell on its Missions tab).</summary>
        public static Cc10FrontierPresenter OpenMissions(GameObject host, Action onBack) => Open(host, Cc10SystemId.Missions, onBack);
        public static Cc10FrontierPresenter OpenCargo(GameObject host, Action onBack) => Open(host, Cc10SystemId.Cargo, onBack);
        public static Cc10FrontierPresenter OpenRankings(GameObject host, Action onBack) => Open(host, Cc10SystemId.IndividualRankings, onBack);      // MT-83
        public static Cc10FrontierPresenter OpenVeinRelay(GameObject host, Action onBack) => Open(host, Cc10SystemId.Minigame, onBack);
    }
}
