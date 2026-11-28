# Closed-test copy audit

| Key | Current English | Where shown | Hidden feature | Action |
|---|---|---|---|---|
| `building.gate.effect` | Supports world-map defence and protected loot | Empire building detail | World Map | Flag-aware fallback: Coming in a later update |
| `building.embassy.effect` | Supports construction help for projects | Empire building detail | Guild/Embassy help | Flag-aware fallback |
| `building.prison.effect` | Supports captive and sacrifice records | Empire building detail | Guild/server captive records | Flag-aware fallback |
| `building.guildhall.effect` | Guild entry point | Empire building detail | Guild | Flag-aware fallback |
| `building.academy.effect` | Supports research, codex, and recipes | Empire building detail | Guild research | Flag-aware fallback |
| `cloudsaveui.*` | Cloud save and restore copy | Settings/cloud-save surface | Cloud save | Existing surface is flag-gated; no wording change |
| `friends*`, `mail*`, `chat*` | Friends, Mail, and Chat copy | Social drawers | Friends/Mail/Chat | Existing release gates hide these surfaces |
| `purchasecopy.restore_*`, `settings.restore_purchases` | Restore purchase copy | Settings/Shop | Restore purchases | Existing store gate hides the action; retained for enabled builds |
| `shopgemskit.*`, `shopgemspresenter.*` | Gem purchase and spending copy | Shop Gems tab | Real-money Gems | Existing store/wallet gate hides real-money offers; retained for enabled builds |

The remaining Home, Empire, Shop, Events, and expedition strings describe enabled solo/demo surfaces or are already gated by their presenter. No new closed-test promise was changed beyond the five building effect lines above.
