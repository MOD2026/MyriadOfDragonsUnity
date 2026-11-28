using System.Collections.Generic;

namespace MyriadOfDragons.CloudCode.CC10Frontier;

/// <summary>D328 contract seam. No economy, reward, or PlayerProfile field is introduced.</summary>
public interface IEvolutionStepAuthority
{
    /// <summary>Returns the authoritative saved step for an owned card, or zero when it is not owned.
    /// The implementation binds account identity from IExecutionContext.</summary>
    int GetAuthoritativeStep(string accountId, string cardId);
}

public static class EvolutionAttestationContract
{
    /// <summary>r2 rule: steps are parallel to the player deck, non-negative, and no greater than the
    /// authoritative saved step. Any mismatch rejects; the server never clamps or repairs a claim.</summary>
    public static bool MatchesAuthoritativeSave(string accountId, IReadOnlyList<string> playerDeckIds, IReadOnlyList<int> claimedSteps, IEvolutionStepAuthority authority)
    {
        if (authority == null || playerDeckIds == null || claimedSteps == null || playerDeckIds.Count != claimedSteps.Count) return false;
        for (int i = 0; i < playerDeckIds.Count; i++)
        {
            if (claimedSteps[i] < 0 || claimedSteps[i] > authority.GetAuthoritativeStep(accountId, playerDeckIds[i])) return false;
        }
        return true;
    }
}
