# RELEASE REJECTED — fr/FROZEN-final-beta-r3-a3975201

**Status: REJECTED. Do not retag or rebuild from this HEAD until the defects below are fixed and
re-verified in the actual player.**

## Candidate

- HEAD: `a39752011306e10cf24d6bda0a7ceb097e25a2d3`
- Tag: `fr/FROZEN-final-beta-r3-a3975201` (annotated, local only) — **left in place, not deleted**
  (history is not rewritten for a rejection; this doc is the durable rejection record instead).
  Confirmed via `git ls-remote --tags origin`: never pushed, never distributed to any other seat
  or room. Nothing to recall.
- Manifest: `release_manifest_a3975201_20260923T170129178Z.json` (evidence status COMPLETE at the
  time it was generated) — that evidence is now understood to be **insufficient**, not wrong: the
  native-window capture pass covered Home / Campaign map / Stage 2-1 detail / Empire only. It never
  drove Start Tutorial, never attempted a real (non-gate-blocked) stage launch through to Battle,
  and ran against an existing, already-progressed local save rather than a fresh profile. The
  COMPLETE status reflected the checks the tooling runs (hash/tag/dimensions/duplicates/required-
  screens), not full functional coverage of the fresh-player path.

## Reported defects (owner, direct observation of the real player — not yet independently
root-caused by FR as of this entry)

1. **Legacy UI/overlays visible** — contradicts the identity-frame/no-stale-layer findings from the
   native capture pass, which only covered Home/Campaign/Empire. Not yet reproduced or root-caused;
   the discrepancy itself is worth investigating first (different screen? different session/save?
   a real regression this capture pass didn't reach?).
2. **Tutorial flow does not match the expected flow** — the capture pass never actually pressed
   Start Tutorial or drove the tutorial in the real running exe; PlayMode/EditMode test coverage of
   this flow exists but was never cross-checked against the real player's actual behavior.
3. **Cannot enter Battle** — the capture pass never attempted a real (non-gate-blocked) stage launch
   through to the Battle canvas in the live exe. This is the most concrete, checkable of the three
   and the next thing to reproduce directly.

## Standing instruction

Do not retag `fr/FROZEN-final-beta-r3-a3975201` or any successor tag, and do not rebuild
Windows64, until all three defects above are reproduced with real evidence (or found not to
reproduce, with a real explanation for the discrepancy), root-caused, fixed, and re-verified live
in the actual built player — not only via EditMode/PlayMode test assertions.
