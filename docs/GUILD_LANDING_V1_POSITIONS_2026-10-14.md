# Guild Landing V1 positions (2026-10-14)

Source: approved reference `02_GuildLanding_ApprovedReference.png` (1670x941) and `KIT_GUILD_LANDING_V1_Approved_2026-10-11` (pieces are the reference scaled x1.1497 to the 1920x1080 clean backdrop `GuildLanding_Backdrop_Clean_1920x1080.png`). Positions below are the manifest source rects converted to 1920x1080; the name and subline rows were measured by eye on the reference text (native px) and converted to fractions of each pedestal plate. Fields in `Assets/Resources/UI/plate_text_fields_guildlanding_v1.json` (plate -> name, subline; fractions, top-left origin; x runs 14 px in from each side of the plate, rows have 2 px padding). Proof: `TO_REVIEW/UIUX_REWORK/plate_text_fields_guildlanding_v1_PROOF.png`.

The plates are mostly empty dark bands: the gold crest sits at the top, so the text rows start at about 25 percent of the plate height. The reference name (caps, about 22 px tall native) and the subline (about 20 px) fit those rows; the long title RANKINGS & REWARDS fills almost the whole plate width.

| tile | medallion rect (1920) | plate rect (1920) | tile union rect | plate px | name (fractions) | subline (fractions) |
|---|---|---|---|---|---|---|
| Members | [531, 277, 739, 446] | [508, 427, 759, 514] | [508, 277, 759, 514] | 251x87 | [0.0558, 0.2545, 0.9442, 0.6177] | [0.0558, 0.5849, 0.9442, 0.9084] |
| Research | [1178, 277, 1387, 446] | [1155, 427, 1408, 514] | [1155, 277, 1408, 514] | 253x87 | [0.0553, 0.2545, 0.9447, 0.6177] | [0.0553, 0.5849, 0.9447, 0.9084] |
| Donations | [308, 492, 528, 666] | [282, 636, 546, 736] | [282, 492, 546, 736] | 264x100 | [0.053, 0.3824, 0.947, 0.6753] | [0.053, 0.6698, 0.947, 0.9513] |
| GuildStore | [1383, 492, 1603, 666] | [1368, 636, 1615, 736] | [1368, 492, 1615, 736] | 247x100 | [0.0567, 0.3824, 0.9433, 0.6753] | [0.0567, 0.6698, 0.9433, 0.9513] |
| EmbassyHelp | [531, 627, 753, 796] | [506, 768, 778, 865] | [506, 627, 778, 865] | 272x96 | [0.0515, 0.4223, 0.9485, 0.7514] | [0.0515, 0.7337, 0.9485, 1.0] |
| Rankings | [1154, 627, 1376, 796] | [1132, 768, 1397, 865] | [1132, 627, 1397, 865] | 264x96 | [0.053, 0.4223, 0.947, 0.7514] | [0.053, 0.7337, 0.947, 1.0] |

Rects are x0,y0,x1,y1. Accuracy about +-4 px. Name rows are 22-26 px tall at plate scale, i.e. about one line at 22 px; the subline row is 21-24 px (one line at 20-22 px).