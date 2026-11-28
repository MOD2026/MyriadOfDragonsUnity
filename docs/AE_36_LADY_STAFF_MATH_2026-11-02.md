# AE-36 Lady staff grip math

The supplied idle FBX parses as 65 model nodes with a 0–9.933333 s animation range. The `mixamorig:RightHand` FK positions are, after converting the FBX centimetres to metres:

| idle sample | hand position relative to root (m) |
|---|---|
| frame 0 | (-0.2917, 0.9341, 0.0984) |
| middle | (-0.3233, 0.9385, 0.0445) |
| last | (-0.2917, 0.9341, 0.0984) |

The staff GLB bounds are approximately `[-0.0932,-0.4682,-0.3017]` to `[0.0723,0.4374,0.3055]`, with a principal length of about 0.906 m. Taking the hand hold at 40% of the length from the foot gives `-0.4682 + 0.4*0.9056 = -0.10598 m`; the staff origin therefore needs a +0.106 m local-Y offset when attached at the hand. The shipped proposal is `staffLocalPos=(0,0.106,0)` and `staffLocalEuler=(0,0,0)`, preserving the asset's authored 34-degree forward tilt while placing the grip in the lower third. `staffScale=1.17` remains unchanged.

This is offline math, not a Unity visual approval. CU must verify the hand wraps the staff, the staff foot is near the ground, it does not pass through the torso or legs, the Greet wave reads naturally, and there is no mesh stretching or detached prop at frame 0, mid-idle, end-idle and during Greet.
