using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Frontier;

namespace MyriadOfDragons.Tests
{
    /// <summary>Test double for the BE Frontier module seam (CC12-WH-CARGO-CORRECT-098). Answers with BE-shaped envelopes.</summary>
    public sealed class CargoFakeAuthority : ICc10ModuleGateway
    {
        public readonly List<(string Module, string Endpoint, Dictionary<string, object> Request)> Calls = new List<(string, string, Dictionary<string, object>)>();
        public Func<string, Dictionary<string, object>, object> Handler;

        public int Count(string endpoint) => Calls.Count(c => c.Endpoint == endpoint);

        public Task<T> CallModuleAsync<T>(string module, string endpoint, Dictionary<string, object> request, CancellationToken ct) where T : class
        {
            Calls.Add((module, endpoint, request));
            object r = Handler(endpoint, request);
            if (r is Exception ex) throw ex;
            if (r is Task<T> pending) return pending;
            return Task.FromResult((T)r);
        }

        public static Cc10CargoEligibilityEnvelope Eligible(string cargo = "cargo1", string army = "army1", string formation = "formation1", long version = 3, long generation = 1) =>
            new Cc10CargoEligibilityEnvelope
            {
                state = Cc10BeState.Success,
                data = new Cc10CargoArmyEligibilitySnapshotDto { cargoId = cargo, armyId = army, formationId = formation, state = Cc10CargoEligibilityState.Eligible, stateVersion = version, disableGeneration = generation, snapshotUtcMs = 1_000_000 },
            };

        public static Cc10CargoLockEnvelope Held(string requestId, string cargo = "cargo1", string army = "army1", string formation = "formation1", string owner = "me", long expires = 9_000_000_000L) =>
            new Cc10CargoLockEnvelope
            {
                state = Cc10BeState.Success,
                data = new Cc10CargoLockResultData
                {
                    requestId = requestId, receiptId = "R1", serverUtcMs = 1_000_001, stateVersion = 8, disableGeneration = 1,
                    @lock = new Cc10CargoParticipantLockDto { lockId = "L1", ownerAccountId = owner, cargoId = cargo, armyId = army, formationId = formation, state = Cc10ParticipantLockState.Held, expiresUtcMs = expires, stateVersion = 8 },
                },
            };

        public static Cc10CargoLockEnvelope Fail(string state, string code, string beReason = "None") =>
            new Cc10CargoLockEnvelope { state = state, errorCode = code, error = new Cc10BeErrorDto { reason = beReason, code = code } };
    }
}
