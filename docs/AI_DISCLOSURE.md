# AI-generated content disclosure

Owner-facing disclosure for Myriad of Dragons. The Tencent terms requirement is recorded in `docs/LOCKED_DECISIONS_REGISTER.md` (2026-10-22 entry): published AI outputs must be labelled as AI-generated and the AI watermark must not be removed. Confirm the final asset inventory before publication.

## 1. Play listing sentence

Use one sentence in the full description. These are proposed exact translations of the same neutral disclosure; Malay requires native review.

| Language | Exact sentence | Status |
|---|---|---|
| English | This game includes AI-generated visual or video assets. | PROPOSED |
| Japanese | 本ゲームにはAI生成のビジュアルまたは動画アセットが含まれます。 | PROPOSED |
| Korean | 이 게임에는 AI로 생성된 시각 자료 또는 동영상 에셋이 포함되어 있습니다. | PROPOSED |
| Brazilian Portuguese | Este jogo inclui recursos visuais ou vídeos gerados por IA. | PROPOSED |
| Latin American Spanish | Este juego incluye recursos visuales o videos generados por IA. | PROPOSED |
| German | Dieses Spiel enthält visuelle Inhalte oder Videos, die von KI erzeugt wurden. | PROPOSED |
| Bahasa Malaysia | Permainan ini mengandungi aset visual atau video yang dijana AI. | PROPOSED — native review pending |

The sentence is intentionally limited to visual/video assets. The repository does not establish that every asset is AI-generated, nor that user-generated AI creation is an in-game feature.

## 2. In-game credits line

**Proposed exact line:** `AI-generated content: selected visual and video assets were created with AI assistance.`

Status: **PROPOSED — owner approval required.** Keep the Tencent-required AI watermark on applicable published outputs; do not imply that all art, audio, or code was AI-generated.

## 3. Play Console AI-generated-content questions

Google’s current AI-generated-content policy says it covers content created by generative AI from text, voice, or image prompts, including text-to-image, image-to-image, and AI-created voice/video. It distinguishes apps that merely host AI-generated content from apps that let users generate content, and requires in-app reporting/flagging for apps that generate AI content. Sources: [AI-generated content policy](https://support.google.com/googleplay/android-developer/answer/13985936?hl=en), [AI-generated content overview](https://support.google.com/googleplay/android-developer/answer/14094294?hl=en), and [AI asset declarations](https://support.google.com/googleplay/android-developer/answer/17262077?hl=en-en).

| Play question / declaration | Owner answer for this game | Evidence / status |
|---|---|---|
| Does the app let users generate AI content? | No user-generation feature is documented. | **UNVERIFIED for the final build.** No approved source says players can prompt or create AI content in-game. |
| Does the app include AI-generated content or assets? | Yes, if the listed generated art/video outputs ship in the build or store assets. | **OWNER MUST CONFIRM asset-by-asset** before submission. |
| Must a submitted store video/image receive an AI label? | Follow the asset-specific Play Console declaration prompt for each submitted asset. | Google’s current declaration guidance says visual assets and videos are declared individually. |
| Does the in-app AI reporting requirement apply? | Not established for a game that only displays authored/generated assets and does not let users generate them. | **UNVERIFIED**; re-check if any user-facing AI generation is enabled. |

## 4. Documented AI-related uses and evidence

Only the following source-backed items are listed. “Candidate” does not mean approved or shipped.

| Use | What the docs establish | Source file(s) | Status |
|---|---|---|---|
| 3D building models | The art audit lists Buildings3D, Props3D and related Empire assets; it does not establish that they were AI-generated. | `docs/DEEP_ART_AUDIT_2026-10-16.md` | **UNVERIFIED as AI-generated** |
| Card and scene art | The repository contains an explicitly quarantined `ai_generated_asset_dump`; the audit says quarantine content is not approved or bound. | `docs/ART_OUTSIDE_LIBRARY_2026-10-15.md`; `docs/ART_TRIAGE_POLICY_2026-08-22.md` | **Not approved for disclosure as shipped content; verify final bindings** |
| Ad/marketing video | The cinematic/reference docs mention Seedance/Higgsfield video generation for marketing or cinematic clips and require owner approval before use. | `docs/EMPIRE_REFERENCE_VIDEO_FINDINGS_2026-10-14.md`; `docs/CINEMATIC_STYLE_GUIDE_2026-10-11.md` | **Candidate/generated video use documented; final published asset list must be confirmed** |
| Sound-design candidates | The repository records AI-generated audio as acceptable for temporary sound-design candidates, but does not identify a final shipped AI audio asset. | `docs/LOCKED_DECISIONS_REGISTER.md` (audio/candidate entry) | **UNVERIFIED for shipped content** |
| Tencent/HY 3D outputs | The owner decision requires disclosure for published AI outputs and says the watermark must not be removed. | `docs/LOCKED_DECISIONS_REGISTER.md` (2026-10-22 AI disclosure entry) | **Confirmed policy requirement; specific assets still need inventory confirmation** |

## Publication gate

Before release, the owner should compare the final AAB, store screenshots/videos, and credits against this list. Label every applicable published AI output, preserve required watermarks, and remove any disclosure claim that cannot be tied to a shipped asset. Do not claim that building models, card art, scene art, advertising video, or sound candidates are AI-generated unless the final asset provenance confirms it.

