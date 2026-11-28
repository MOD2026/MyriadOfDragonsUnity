# Battle sound needs

Audio hooks are intentionally code-only; no files are added by FR.

- Crit: one-shot at confirmed critical contact.
- Death: one-shot when a unit enters its death state, once per unit.
- Spell impact: Andras, Ktini and Pnevmas one-shots at impact (the three real spell schools; the earlier fire/ice/holy/shadow names do not exist in code), once per affected target.
- Low-health danger: hysteretic cue when crossing below the configured threshold; do not retrigger until health rises above the reset threshold.

Missing clip names are accepted by the runtime and fail silently. Audio production should provide one clip for each listed event and school, with normalization and licensing handled by the owner.
