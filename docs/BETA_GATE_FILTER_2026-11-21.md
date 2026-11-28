# Closed-beta test gate: the filter (CR, P2165)

**CLI filter:** `-testCategory "!PostBeta"` (the gate runs "not category PostBeta"). The filter works on the NUnit category, so every test of a class marked `[Category("PostBeta")]` is excluded together.

**PostBeta classes (15, chapters 4 to 18, kept as they are, not part of the closed-beta gate because the beta ends at chapter 3, max_chapter 3):**
`Chapter4FullDepthTests`, `Chapter5FullDepthTests`, `Chapter6FullDepthTests`, `Chapter7FullDepthTests`, `Chapter8FullDepthTests`, `Chapter9FullDepthTests`, `Chapter10FullDepthTests`, `Chapter11FullDepthTests`, `Chapter12FullDepthTests`, `Chapter13FullDepthTests`, `Chapter14FullDepthTests`, `Chapter15FullDepthTests`, `Chapter16FullDepthTests`, `Chapter17FullDepthTests`, `Chapter18FullDepthTests`.

**Gate classes that carry the winnability and adaptive rules (all run under the SHIPPED flags, `Config/release_flags.json` through `ReleaseFlags.Parse`):**
- `Chapter1FullDepthTests`: the starter-collection player with the adaptive dry run's own policy, at least 2 wins on the seeds 42, 7 and 1000.
- `Chapter2FullDepthTests`, `Chapter3FullDepthTests`: every stage runs to a result inside the tick cap and its adaptive record is consistent; no winnability assertion (`FullDepthPolicyRule`).
- `AdaptiveStageWinTests`: the legacy test at BS's 90 percent over 12 seeds (11 of 12 passes) and the beta-flags variant at 90 percent over 24 seeds.

Rules of the pieces: `FullDepthPolicyRule` (`Assets/Tests/Editor/FullDepthPolicyRule.cs`).
