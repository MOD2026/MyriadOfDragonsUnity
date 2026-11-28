using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace MyriadOfDragons.Frontier
{
    /// <summary>CR-222 (BS-71, cargo merged into Tavern missions): the demo Missions and Cargo commands work against local state, so the review build shows the whole loop.
    /// Assign -> Active (10 s timer in the demo; the real rules are 30/60/120 min) -> Completed -> Claim; Cargo: Accepted -> Scout -> Dispatch (10 s) -> Deliver -> Claim.
    /// A claim pays Cc10Rules.MissionGoldReward Gold + MissionMaterialReward Materials once, Gold held to the shared Cc10Rules.GoldCapPerUtcDay for the day.
    /// Commands (endpoint, request keys): AssignMission {missionType, spotId}; SubmitMissionResult {missionId}; ClaimMission {missionId} or {cargoId};
    /// ScoutCargo / DispatchCargo / DeliverCargo {cargoId}. State: the snapshot's missions, cargo and gold (reads as before).</summary>
    public sealed partial class DemoCc10FrontierGateway
    {
        public const long DemoTimerMs = 10000L;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private List<Cc10MissionDto> _missions;
        private List<Cc10CargoDto> _cargo;
        private int _goldToday, _nextMission = 10, _version = 1;

        private long LiveNow => Now + _clock.ElapsedMilliseconds;

        private void EnsureLive()
        {
            if (_missions != null) return;
            long n = LiveNow;
            _missions = new List<Cc10MissionDto>
            {
                new Cc10MissionDto { missionId = "Convoy Run 1", type = Cc10MissionType.NpcPatrol, status = Cc10MissionStatus.Active, spotId = "Ridge Patrol 1", nodeId = "Watchpost 1", assignedUtcMs = n - 60000L, readyUtcMs = n + DemoTimerMs },
                new Cc10MissionDto { missionId = "Convoy Run 2", type = Cc10MissionType.RelicRescue, status = Cc10MissionStatus.Completed, spotId = "Ridge Patrol 2", nodeId = "Watchpost 2", assignedUtcMs = n - 3600000L, readyUtcMs = n - 1000L },
            };
            _cargo = new List<Cc10CargoDto>
            {
                new Cc10CargoDto { cargoId = "Supply Crate 1", missionId = "Convoy Run 1", status = Cc10CargoStatus.Accepted, acceptedUtcMs = n - 120000L, targetNodeId = "Watchpost 2" },
                new Cc10CargoDto { cargoId = "Supply Crate 2", missionId = "Convoy Run 2", status = Cc10CargoStatus.Scouting, acceptedUtcMs = n - 240000L, targetNodeId = "Watchpost 3", routeNodeIds = new[] { "Watchpost 1", "Watchpost 2", "Watchpost 3" } },
            };
        }

        private void ApplyLiveMissions(Cc10FrontierSnapshot snap)
        {
            EnsureLive();
            long n = LiveNow;
            foreach (Cc10MissionDto m in _missions)
                if (m.status == Cc10MissionStatus.Active && m.readyUtcMs <= n) m.status = Cc10MissionStatus.Completed;
            snap.missions = _missions.ToArray();
            snap.cargo = _cargo.ToArray();
            snap.tavern = new Cc10TavernDto { level = 1, activeMissionSlots = 3 };
            snap.gold = new Cc10GoldLedgerDto { dayKey = "Day One", cc10Gold = _goldToday, expeditionGold = 0, cap = Cc10Rules.GoldCapPerUtcDay, remaining = Cc10Rules.GoldCapPerUtcDay - _goldToday };
            snap.stateVersion = _version;
        }

        private static string Get(Dictionary<string, object> r, string k) => r != null && r.TryGetValue(k, out object v) ? v as string : null;

        private Cc10ResultBase MissionCommand(string endpoint, Dictionary<string, object> request)
        {
            EnsureLive();
            long n = LiveNow;
            var res = new Cc10CommandResult();
            Cc10ResultBase Fail(string code) { res.success = false; res.errorCode = code; return res; }
            Cc10ResultBase Ok(Cc10Receipt rc) { _version++; res.receipt = rc; return res; }
            Cc10Receipt Receipt(string id, int gold = 0, int mats = 0, int stamina = 0) => new Cc10Receipt
            {
                receiptId = endpoint + "-" + id + "-" + _version, requestId = Get(request, "requestId") ?? string.Empty, action = endpoint, entityId = id,
                serverUtcMs = n, stateVersionAfter = _version + 1, goldCredit = gold, materialsCredit = mats, staminaDebit = stamina,
            };
            string missionId = Get(request, "missionId"), cargoId = Get(request, "cargoId");
            Cc10MissionDto mission = missionId != null ? _missions.FirstOrDefault(m => m.missionId == missionId) : null;
            Cc10CargoDto cargo = cargoId != null ? _cargo.FirstOrDefault(c => c.cargoId == cargoId) : null;
            switch (endpoint)
            {
                case Cc10Endpoints.AssignMission:
                {
                    string type = Get(request, "missionType") ?? Cc10MissionType.NpcPatrol;
                    if (!Cc10Rules.TryGetMissionRule(type, out Cc10Rules.MissionRule rule)) return Fail(Cc10Errors.NotEligible);
                    if (_missions.Count(m => m.status == Cc10MissionStatus.Active) >= 3) return Fail(Cc10Errors.MissionSlotsFull);
                    var m2 = new Cc10MissionDto { missionId = "Convoy Run " + _nextMission++, type = type, status = Cc10MissionStatus.Active, spotId = Get(request, "spotId") ?? string.Empty, nodeId = rule.NodeId, assignedUtcMs = n, readyUtcMs = n + DemoTimerMs };
                    _missions.Add(m2);
                    res.mission = m2;
                    return Ok(Receipt(m2.missionId, stamina: Cc10Rules.MissionStaminaCost));
                }
                case Cc10Endpoints.SubmitMissionResult:
                    if (mission == null || mission.status != Cc10MissionStatus.Active) return Fail(Cc10Errors.Conflict);
                    mission.status = Cc10MissionStatus.Completed; mission.outcome = "Victory"; res.mission = mission;
                    return Ok(Receipt(mission.missionId));
                case Cc10Endpoints.ScoutCargo:
                    if (cargo == null || cargo.status != Cc10CargoStatus.Accepted) return Fail(Cc10Errors.Conflict);
                    cargo.status = Cc10CargoStatus.Scouting; cargo.scoutedUtcMs = n; cargo.routeNodeIds = new[] { "Watchpost 1", "Watchpost 2", cargo.targetNodeId };
                    res.cargo = cargo;
                    return Ok(Receipt(cargo.cargoId));
                case Cc10Endpoints.DispatchCargo:
                    if (cargo == null || cargo.status != Cc10CargoStatus.Scouting) return Fail(Cc10Errors.Conflict);
                    cargo.status = Cc10CargoStatus.Active; cargo.dispatchedUtcMs = n; cargo.arriveUtcMs = n + DemoTimerMs; cargo.encounterRequired = false;
                    cargo.haulGold = Cc10Rules.MissionGoldReward; cargo.haulMaterials = Cc10Rules.MissionMaterialReward;
                    res.cargo = cargo;
                    return Ok(Receipt(cargo.cargoId));
                case Cc10Endpoints.DeliverCargo:
                    if (cargo == null || cargo.status != Cc10CargoStatus.Active || cargo.arriveUtcMs > n) return Fail(Cc10Errors.Conflict);
                    cargo.status = Cc10CargoStatus.Delivered; res.cargo = cargo;
                    return Ok(Receipt(cargo.cargoId));
                default: // ClaimMission: a Completed mission, or a Delivered cargo (claim settles via its bound mission)
                {
                    if (cargo != null)
                    {
                        if (cargo.status != Cc10CargoStatus.Delivered) return Fail(Cc10Errors.AlreadyCommitted);
                        cargo.status = Cc10CargoStatus.Claimed; res.cargo = cargo;
                    }
                    else if (mission != null)
                    {
                        if (mission.status != Cc10MissionStatus.Completed) return Fail(Cc10Errors.AlreadyCommitted);
                        mission.status = Cc10MissionStatus.Claimed; res.mission = mission;
                    }
                    else return Fail(Cc10Errors.Conflict);
                    int gold = Math.Min(Cc10Rules.MissionGoldReward, Cc10Rules.GoldCapPerUtcDay - _goldToday);
                    _goldToday += gold;
                    return Ok(Receipt(cargo != null ? cargo.cargoId : mission.missionId, gold, Cc10Rules.MissionMaterialReward));
                }
            }
        }
    }
}
