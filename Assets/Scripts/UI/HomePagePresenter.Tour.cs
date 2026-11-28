using System.Collections.Generic;
using MyriadOfDragons.Data;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.UI;
using UnityEngine;

/// <summary>
/// CR-597: the seam the dev-only auto-tour (<see cref="MyriadOfDragons.UI.ModTour"/>) uses. Every target opens through the SAME route a real tap uses: the Home chrome's route buttons (EmpireHomeRoutes.Invoke by name)
/// or the same Open___ call the hub button calls. Nothing here is reachable without the tour; it changes no gameplay and no visuals.
/// </summary>
public partial class HomePagePresenter
{
    /// <summary>The route names the Home chrome invokes (rail + bottom nav + identity), by tour target.</summary>
    private static readonly Dictionary<string, string> TourRoutes = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
    {
        { "Quests", "HomeRail_Quests" }, { "Shop", "HomeRail_Shop" }, { "Chat", "HomeRail_Chat" }, { "WorldMap", "HomeRail_WorldMap" }, { "GuildHall", "HomeRail_Guild" },
        { "Story", "Pillar_0_STORY" }, { "Cards", "Pillar_1_CARDS" }, { "Vanguard", "Pillar_3_ACTIVITIES" }, { "Spells", "HomeRail_Spells" }, { "Settings", "HomeRail_Menu" }, { "Avatar", "IdentityRoot" },
    };

    /// <summary>CR-597: opens a tour target. Returns false (with <paramref name="how"/> saying why) when the target has no route in this build.</summary>
    public bool TourOpen(string target, out string how)
    {
        how = string.Empty;
        if (string.IsNullOrEmpty(target)) { how = "no target"; return false; }
        if (string.Equals(target, "Home", System.StringComparison.OrdinalIgnoreCase)) { how = "already home"; return true; }
        if (TourRoutes.TryGetValue(target, out string route))
        {
            how = "route " + route;
            return MyriadOfDragons.UI.EmpireHomeRoutes.Invoke(route);
        }
        switch (target.ToLowerInvariant())
        {
            case "events": how = "OpenEvents"; OpenEvents(); return true;
            case "deck": how = "OpenDeckBuilder"; OpenDeckBuilder(); return true;
            case "formation": how = "OpenLineup"; OpenLineup(); return true;
            case "veinrelay": how = "OpenVeinRelay"; OpenVeinRelay(); return true;
            case "commandcircuit": how = "OpenCommandCircuit"; OpenCommandCircuit(); return true;
            case "warroom": how = "OpenWarRoom"; OpenWarRoom(); return true;
            case "expedition": how = "OpenCargo (Cargo board)"; OpenCargo(); return true;
            case "battlepass": how = "OpenBattlePass"; OpenBattlePass(); return true;
            case "tavern":
                how = "FrontierSectionLauncher.Open Tavern";
                if (homeCanvasObj != null) homeCanvasObj.SetActive(false);
                CampaignMapPresenter.CleanupStaleMetagameCanvases();
                FrontierSectionLauncher.Open(gameObject, Cc10SystemId.Tavern, LeaveToOpenerOrHome);
                return true;
            case "building_castle": return TourBuilding(MyriadOfDragons.Empire.EmpireBuildingKind.Castle, out how);
            case "building_barracks": return TourBuilding(MyriadOfDragons.Empire.EmpireBuildingKind.Barracks, out how);
            case "building_academy": return TourBuilding(MyriadOfDragons.Empire.EmpireBuildingKind.Academy, out how);
            case "building_gate": return TourBuilding(MyriadOfDragons.Empire.EmpireBuildingKind.Gate, out how);
        }
        how = "unknown target";
        return false;
    }

    private bool TourBuilding(MyriadOfDragons.Empire.EmpireBuildingKind kind, out string how)
    {
        EmpirePresenter e = GetComponent<EmpirePresenter>();
        how = "EmpirePresenter.OpenBuildingDetail " + kind;
        if (e == null || !e.IsBuilt) return false;
        e.OpenBuildingDetailForTests(kind);
        return true;
    }

    /// <summary>CR-616 (C5): the Empire answers input after a Back: its raycaster is on, its group interactable and no page gate is closed.</summary>
    public static bool TourEmpireInputsLive()
    {
        if (HomeInputGate.Shared.IsClosed) return false;
        UnityEngine.EventSystems.EventSystem es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null || !es.enabled) return false;
        foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c == null || c.name != "EmpireCanvas" || !c.gameObject.activeInHierarchy) continue;
            UnityEngine.UI.GraphicRaycaster gr = c.GetComponent<UnityEngine.UI.GraphicRaycaster>(); CanvasGroup g = c.GetComponent<CanvasGroup>();
            return (gr == null || gr.enabled) && (g == null || (g.interactable && g.blocksRaycasts && g.alpha >= 1f));
        }
        return false;
    }

    /// <summary>CR-597: the name of the open screen ("Home" when none), the same test the Home watchdog uses.</summary>
    public string TourOpenScreenName() => OpenLeafName() ?? "Home";

    /// <summary>CR-597: Home is intact: the Empire is built, carries its chrome (rail, top bar, bottom row), its canvas is active and no screen is open.</summary>
    public bool TourHomeChromeOk()
    {
        EmpirePresenter e = GetComponent<EmpirePresenter>();
        return e != null && e.IsBuilt && e.HasHomeChrome && e.CanvasObjectForTests.activeInHierarchy && OpenLeafName() == null;
    }

    /// <summary>CR-597: the last-resort recovery between targets (the same call the smoke route uses).</summary>
    public void TourRecoverHome() => ForceHomeForSmoke();

    /// <summary>CR-626: launches the first Command Circuit trial (Formation) through the same START entry the Circuit screen uses. Returns "Launched" or why not.</summary>
    public string TourLaunchCircuitTrial()
    {
        try { return StartCommandCircuitBattle(MyriadOfDragons.Empire.SoloCircuitTrial.Formation) ? "Launched" : "refused (no deck / config)"; }
        catch (System.Exception e) { return "failed: " + e.Message; }
    }

    /// <summary>CR-597: launches the first campaign stage with the saved deck through the normal launch gate (TryLaunchCampaignStage). Returns the outcome name.</summary>
    public string TourLaunchFirstStage()
    {
        IReadOnlyList<CampaignStageData> all = CampaignMapPresenter.GetAllStagesForTests();
        if (all == null || all.Count == 0) return "no stages";
        CampaignLaunchOutcome o = TryLaunchCampaignStage(all[0], null);
        return all[0].stageId + ": " + o;
    }
}
