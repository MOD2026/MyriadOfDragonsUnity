# Store forms owner confirmation

Questions are grouped by the party able to answer them. Current evidence is recorded without changing the submission worksheet.

## Owner

| Question | Current evidence and code path | Recommended answer |
|---|---|---|
| Is the final violence rating confirmed for the release build? | Battle presentation exists in `Assets/Scripts/Battle/BattleController.cs`; code does not establish an IARC level. | Confirm after final art/build review. |
| Is blood or gore present in the release build? | Code cannot establish the visual answer. | No recommendation; inspect the release build. |
| Are random-item odds disclosed in-game? | The form records this as unresolved; no proof was found in the inspected sources. | Confirm against the final Shop/cache catalog. |
| Is the 13+ age gate the intended rating input? | `Assets/Scripts/UI/AgeGate.cs` and age-screen sources show the age gate. | Yes, subject to owner submission. |
| Are chat and social features enabled for the submitted build? | Social validation and chat-related sources exist under `Assets/Scripts/Social/`. | Confirm the release configuration. |
| Is the final chat retention period known? | The form marks retention as unresolved; server policy is not proven by the inspected client source. | Confirm the deployed policy. |
| Is wallet accounting retention known? | Account deletion and server gateway sources indicate wallet/account handling, but retention duration is not proven. | Confirm the accounting period. |

## Play Console

| Question | Current evidence and code path | Recommended answer |
|---|---|---|
| Are service-provider sharing classifications correct for Unity services, diagnostics and server services? | Data Safety notes identify Unity Gaming Services and Bridged services; client source cannot determine Play Console declarations. | Confirm in Play Console. |
| Is encryption in transit declared correctly for every listed data type? | Client source does not prove transport encryption. | Confirm from deployed service and platform evidence. |
| Is the submitted country/region availability correct? | This form is for Android distribution; release availability is a console setting. | Confirm in Play Console. |
| Does the final purchase declaration match the shipped billing client? | `Packages/manifest.json` has no Play Billing package; client billing flow is marked in progress. | Confirm after MT-85 lands. |

## Engineering

| Question | Current evidence and code path | Recommended answer |
|---|---|---|
| Is Facebook Login offered in the release build? | `Assets/Scripts/Account/AccountLinkService.cs:35` says no SDK is integrated and defaults to `NotConfigured`; `AccountProviderPolicy.cs` offers it only when configured. | No for the current build; recheck after SDK/configuration lands. |
| Is Google Sign-In configured in the release build? | Provider policy supports Google conditionally; inspected source did not prove release configuration. | Confirm release configuration. |
| Is purchase history collected and retained as declared? | `Assets/Scripts/Account/AccountServerGateway.cs` contains account/server purchase handling; `Packages/manifest.json` lacks the Play Billing package. | Confirm after the client billing flow lands. |
| Is deletion fully deployed server-side? | `Assets/Scripts/Account/AccountDeletionService.cs` is fail-closed pending deployed verification. | Confirm deployment before submission. |
| Is analytics retention set to 13 months in the deployed service? | Project form records 13 months; client consent source is `Assets/Scripts/Account/ConsentState.cs`. | Confirm the deployed service setting. |

