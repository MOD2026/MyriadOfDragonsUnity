# Myriad of Dragons logo/end-card proof package

## Deliverables

The end-card treatment is shared by both exports. The source action footage is unchanged in story, camera language, and generated content; the only edit is the appended 2.8-second logo card and its matching restrained sting.

- [Transparent master](myriad_of_dragons_logo_transparent_master.png)
- [Horizontal end-card lockup](myriad_of_dragons_logo_horizontal_endcard.png)
- [Centered end-card lockup](myriad_of_dragons_logo_centered_endcard.png)
- [Small icon/mark](myriad_of_dragons_logo_mark.png)
- [Light background variant](myriad_of_dragons_logo_light_bg.png)
- [Dark background variant](myriad_of_dragons_logo_dark_bg.png)
- [Marketing master with end card](chapter1_opening_cinematic_marketing_endcard.mp4)
- [Marketing silent companion](chapter1_opening_cinematic_marketing_endcard_silent.mp4)
- [Gameplay cut with end card](chapter1_opening_cinematic_gameplay_endcard.mp4)
- [Gameplay silent companion](chapter1_opening_cinematic_gameplay_endcard_silent.mp4)
- [Separate original logo sting](myriad_of_dragons_logo_endcard_sting.wav)

## Timing sheet

| Cut | Existing action source | Shared logo card | Final duration |
| --- | ---: | ---: | ---: |
| Marketing | 24.033s | 2.800s | 26.833s |
| Gameplay | 20.325s | 2.800s | 23.125s |

The card begins immediately after the source action resolves. It uses a dark indigo/ember gradient, a low-density upward ember field, one slow light sweep, and a logo fade-in over 0.35s. The logo then holds readable and static for the remainder of the card. No additional footage, generated scene, UI, prices, rewards, or claims were introduced.

## Audio and provenance

- Existing source audio is preserved through the action footage.
- The appended sting is newly synthesized from 196 Hz and 392 Hz sine tones plus a low pink-noise texture, with short fades, restrained levels, stereo duplication, and a limiter. It contains no copyrighted music, dialogue, franchise sound, or teaser audio.
- The logo was generated as a restyle/edit of the supplied reference image, preserving the recognizable dragon silhouette and exact `MYRIAD OF DRAGONS` wording while removing the wooden plaque, heavy border, rivets, and busy bevel treatment.
- Image generation service: built-in imagegen edit workflow. The service did not expose a model name, preset, or seed for this run; the exact edit prompt is recorded in `build_logo_endcards.py`. No Higgsfield generation or new video generation was used.
- Video assembly: FFmpeg 9.0.1 essentials build, deterministic frame-card render at 1920x1080 / 24 fps, followed by a filter-concat edit using only the two existing canonical source cuts.

## SHA-256

| File | SHA-256 |
| --- | --- |
| `lockupdragon5lruf_reference.jpg` | `A59A56E405DA617E314444D69D1A5B2FA4AE2FFF7884B4BB7846FA9C8A3E5026` |
| `chapter1_opening_cinematic_marketing_master.mp4` | `90D0F213BC5CBFFF4CF709D7C2EFB3A114C3A4677C0CF5E559B9DB21E9C1DB05` |
| `chapter1_opening_cinematic_gameplay_cut_from_master.mp4` | `58D243EEE27A5ED49364D20432A9FAD53604C1F26122A428AFA8CF0C2648B04D` |
| `myriad_of_dragons_logo_transparent_master.png` | `BA312C3FEC8DE1468480691D8B066CB26A9AE38DFAF77FAE4547E770AD68972B` |
| `myriad_of_dragons_logo_horizontal_endcard.png` | `FA5A91A95ECDF8ED7C8DF0F8944CF23D30312FC4077A305DCCC66C50E63A29A0` |
| `myriad_of_dragons_logo_centered_endcard.png` | `E2F72449BF0EB85732D505ED89909AAB231E25FBAED404F6BCA2EE75E34B27C2` |
| `myriad_of_dragons_logo_mark.png` | `2E4E7934838EDDA3121CAB873849D93359024ED8121BF6A072983D1ACF4A6219` |
| `myriad_of_dragons_logo_light_bg.png` | `851D07C3F509A2C1358BC3FF587FF62BEB951D4E944B064E5A8FFA6422278718` |
| `myriad_of_dragons_logo_dark_bg.png` | `6C75F02663196244803C7E80019539FE6C24F44A148FC2F2C1D404E1751F3AE0` |
| `myriad_of_dragons_logo_endcard_sting.wav` | `DA5E0F551EBC840551925DDFA327F3E969CBF314C927607232C3971F6750B846` |
| `chapter1_opening_cinematic_marketing_endcard.mp4` | `1982E233BC00DBB934B9A6A99786866A4993ED89671A06C2FD11085B4EC696AF` |
| `chapter1_opening_cinematic_marketing_endcard_silent.mp4` | `6C4741E83E1E1313F5A63F02B39C4D8643E84E504394F8FB5BA3D464647FDCED` |
| `chapter1_opening_cinematic_gameplay_endcard.mp4` | `617AC8E9ACF74F6A20114E99F3446006813357B01A04FCC4856664A851BF1DE6` |
| `chapter1_opening_cinematic_gameplay_endcard_silent.mp4` | `685145405B3B669C87825D1D10FF8E45039648B176F27E04809B38B27136DC50` |
