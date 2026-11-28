# Malay text-fit check for this week's screens (CR-739 / P739), by reading the code

Method: `LocaleFit.EstimateWidth` (the same width model the runtime net uses) against each control's box, at its font size and then at the 18 px floor. Most of the new keys have no `ms` translation yet, so the English fallback is measured, plus a plausible Malay string for each (marked "est.", not ST's). Runtime net: `LocaleFit` / `LocaleFitScan` best-fits a one-line text down to 18 px.

| String (key) | Box | Result |
|---|---|---|
| `settings.music_hint` "Background music" / est. "Muzik latar belakang" (20) | 168 px at 18 | English fits at 18; the est. Malay (about 188 px) does NOT. Limit for ST: 17 characters or fewer ("Muzik latar"). The two hints sit between the label and the slider and cannot grow. |
| `settings.effects_hint` "Hits and spells" / est. "Hentaman dan mantera" (20) | 168 px at 18 | same: limit 17 characters ("Kesan bunyi") |
| `settings.sound_hint` est. "Suis utama untuk semua audio permainan" | 690 px at 18 | fits (about 356 px) |
| `settings.haptics_hint` est. "Getaran semasa serangan dan sentuhan" | 690 px at 18 | fits |
| `spellloadoutpickerpresenter.slot_pick_hint` est. "Slot 5: pilih satu mantera (4/6)" | 950 px at 22 | fits (about 375 px) |
| `settings.feedback_top` est. "MAKLUM BALAS" | 256 px at 24 | fits (about 207 px) |
| `settings.send_feedback` (ms exists) "HANTAR MAKLUM BALAS" | 628 px at 28 | fits |
| `result.feedback` est. "MAKLUM BALAS" | 210 px at 20 | fits (about 173 px). The underline was a fixed 96 px: now as long as the word (fixed) |
| `feedback.thanks` est. "Terima kasih atas maklum balas anda" | toast 1040 px at 24 | fits |
| `worldmap.sector_0..5` est. "Padang Rumput", "Hutan", "Tanah Beku", "Padang Pasir", "Tanah Abu", "Laut" (uppercased) | banner 312 px at 26, wraps | fits (longest about 243 px) |
| `worldmap.overview` est. "GAMBARAN KESELURUHAN" + "   X 128   Y 128" | caption 320 px at 20 | did NOT fit at 18 (about 440 px). Fixed: when the caption overflows at 18 the word is dropped and the coordinates stay |
| `worldmap.follow` / `worldmap.following` est. "IKUT" / "MENGIKUTI" | 174 px at 22 | fits |
| `worldmap.march_owner` + destination est. "ANDA > Padang Rumput" | 150 px at 18 | did NOT fit (also not English "YOU > Grasslands", about 158 px). Fixed: row 250 wide, the line 180 px; if it still overflows at 18 the destination alone is shown |
| `worldmap.march_done` est. "Selesai" | 180 px at 24 | fits |
| Home zoom buttons | glyphs "+" and "-" and the star | no text |
| Base banner | no text | n/a |

For ST: keep the Music and Effects hints at 17 characters or fewer. Everything else has room at the sizes above.
