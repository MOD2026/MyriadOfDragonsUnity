using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;

namespace MyriadOfDragons.Frontier
{
    /// <summary>Transport seam for MyriadOfDragons.CloudCode.CC10Frontier.CC10FrontierModule. Tests
    /// substitute a fake; production calls the real, deployed module. Every request dictionary the
    /// client builds mirrors CC10Request's base fields (requestId, expectedStateVersion,
    /// expectedAuthorityGeneration, clientDisplayUtcMs - display-only, never read by a rule -
    /// offlineQueued) plus that endpoint's own fields.</summary>
    public interface ICc10FrontierGateway
    {
        Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : Cc10ResultBase;
    }

    public class UnityCloudCodeCc10FrontierGateway : ICc10FrontierGateway
    {
        /// <summary>DEPLOYMENT GATE for module "CC10Frontier": 14 client-called functions (GetCallerGuildIdentity,
        /// GetFrontierState, the World Map reads and Place/Relocate, Research/Academy, the Cargo selection catalog, Guild Hall
        /// management, the ranking season source, Tavern/mission/guild/territory/minigame commands, ...) are not registered in
        /// CloudCode/ and no dated deployment evidence exists, so each real call is a guaranteed 404 "Module could not be
        /// found" behind an auth round trip. While this is false CallAsync returns the existing fail-closed unavailable
        /// result (success=false, errorCode MODULE_NOT_DEPLOYED) BEFORE any initialization, sign-in or network call; every
        /// client path keeps its existing unavailable/offline handling. No call path is removed and nothing is faked (no id,
        /// catalog, reward, receipt or version). Flip to true (and delete this gate) once CC10Frontier is deployed and
        /// verified; see docs/CLOUD_CODE_MODULE_DEPLOYMENT_GATES.md.</summary>
        public static bool ModuleDeployed = false;

        public const string ModuleNotDeployedCode = "MODULE_NOT_DEPLOYED";

        /// <summary>CC12-MS-METAGAME-UI-GAPS-026: same unbounded-hang defect found and fixed in
        /// UnityCloudCodeMailGateway (Mail's stuck "Loading..." screenshot) - this gateway has the
        /// identical shape (InitializeAsync/SignInAnonymouslyAsync/CallModuleEndpointAsync, none of
        /// which honor an external CancellationToken), and backs every real World Map/Empire-
        /// Research/Guild Hall/Cargo screen built on Cc10FrontierClient. Same fix: race the real
        /// call against a timer so a hang can never leave those screens stuck indefinitely either.</summary>
        private const int TimeoutMs = 15000;

        /// <summary>The real Cloud Code round trip (initialize, sign in, call the module). Virtual only so a test can observe
        /// whether the gate let a call through; production never overrides it.</summary>
        protected virtual async Task<T> InvokeCloudCodeAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : Cc10ResultBase
        {
            await UnityServices.InitializeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var args = new Dictionary<string, object>();
            if (request != null && request.Count > 0) args["request"] = request;
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(
                Cc10Endpoints.ModuleName, endpoint, args).ConfigureAwait(false);
        }

        public async Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : Cc10ResultBase
        {
            if (!ModuleDeployed || !MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled)
            {
                T unavailable = Activator.CreateInstance<T>();
                unavailable.success = false;
                unavailable.errorCode = ModuleNotDeployedCode;
                return unavailable;
            }

            Task<T> call = InvokeCloudCodeAsync<T>(endpoint, request, cancellationToken);
            Task winner = await Task.WhenAny(call, Task.Delay(TimeoutMs, cancellationToken)).ConfigureAwait(false);
            if (winner != call)
                throw new TimeoutException($"{endpoint} did not respond within {TimeoutMs}ms.");
            return await call.ConfigureAwait(false);
        }
    }

    /// <summary>Production routing to BE's Cloud Code module "Frontier" for the two Cargo endpoints GetCargoArmyEligibility and
    /// AcquireCargoParticipantLock (BE 0cff9858 / fbff5bef). A separate module from "CC10Frontier", so it has its own gate.</summary>
    public class UnityCloudCodeFrontierGateway : ICc10ModuleGateway
    {
        /// <summary>DEPLOYMENT GATE for module "Frontier": no dated deployment evidence exists for it, so each real call would be a
        /// 404 "Module could not be found" behind an auth round trip. While this is false the gateway returns BE's own
        /// Unavailable envelope (state Unavailable, errorCode CAPABILITY_UNAVAILABLE, unavailableReason MODULE_NOT_DEPLOYED)
        /// BEFORE any initialization, sign-in or network call, so Cargo shows its existing unavailable state and nothing is logged.
        /// No call path is removed and nothing is faked (no army, formation, lock, receipt or catalog version). Flip to true
        /// (and delete this gate) once the Frontier module is deployed and verified; see
        /// docs/CLOUD_CODE_MODULE_DEPLOYMENT_GATES.md.</summary>
        public static bool ModuleDeployed = false;

        public const string ModuleNotDeployedReason = "MODULE_NOT_DEPLOYED";
        private const int TimeoutMs = 15000;

        /// <summary>The real Cloud Code round trip. Virtual only so a test can observe whether the gate let a call through.</summary>
        protected virtual async Task<T> InvokeCloudCodeAsync<T>(string module, string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : class
        {
            await UnityServices.InitializeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var args = new Dictionary<string, object>();
            if (request != null && request.Count > 0) args["request"] = request;
            return await CloudCodeService.Instance.CallModuleEndpointAsync<T>(module, endpoint, args).ConfigureAwait(false);
        }

        public async Task<T> CallModuleAsync<T>(string module, string endpoint, Dictionary<string, object> request, CancellationToken cancellationToken)
            where T : class
        {
            if (!Cc10CargoWire.IsPermittedRoute(module, endpoint))
                throw new ArgumentException($"Route {module}/{endpoint} is not permitted.");
            if (!ModuleDeployed || !MyriadOfDragons.Metagame.ReleaseFlags.SocialAndNetworkEnabled) return NotDeployed<T>();

            Task<T> call = InvokeCloudCodeAsync<T>(module, endpoint, request, cancellationToken);
            Task winner = await Task.WhenAny(call, Task.Delay(TimeoutMs, cancellationToken)).ConfigureAwait(false);
            if (winner != call)
                throw new TimeoutException($"{module}/{endpoint} did not respond within {TimeoutMs}ms.");
            return await call.ConfigureAwait(false);
        }

        private static T NotDeployed<T>() where T : class
        {
            var error = new Cc10BeErrorDto { reason = "CapabilityUnavailable", code = ModuleNotDeployedReason, retryable = false };
            if (typeof(T) == typeof(Cc10CargoEligibilityEnvelope))
                return (T)(object)new Cc10CargoEligibilityEnvelope { state = Cc10BeState.Unavailable, errorCode = "CAPABILITY_UNAVAILABLE", unavailableReason = ModuleNotDeployedReason, error = error };
            if (typeof(T) == typeof(Cc10CargoLockEnvelope))
                return (T)(object)new Cc10CargoLockEnvelope { state = Cc10BeState.Unavailable, errorCode = "CAPABILITY_UNAVAILABLE", unavailableReason = ModuleNotDeployedReason, error = error };
            throw new ArgumentException("Unsupported Frontier response type " + typeof(T).Name);
        }
    }
}
