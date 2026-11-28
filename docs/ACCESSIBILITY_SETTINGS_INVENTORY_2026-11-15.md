# Settings accessibility inventory (CR-612 / P612 item 2), by code reading

## What exists in Settings (`SettingsPresenter`)
| Option | Where | Notes |
|---|---|---|
| Sound, Music, Effects (on/off) | AUDIO | |
| Haptics | AUDIO | |
| In-Game Notifications | NOTIFICATIONS | |
| Reduced Motion | DISPLAY | `MotionPolicy.ReduceMotion`; read by about 30 presenters (battle numbers, shake, idle, FTUE pulses use a static outline) |
| Skip spell cinematics | DISPLAY | with a one-line hint |
| Language | LANGUAGE | EN / MS / ID chips (native names), live rebuild; Chat language |
| Cloud save, account link, blocked players, replay tutorial, restore purchases | ACCOUNT | |
| Help centre, terms, privacy, contact support, SEND FEEDBACK, COPY DIAGNOSTICS | HELP | feedback is also at the Settings header now (P612 item 1) |

## Not present (gaps)
1. Text size: NO option. Text is fixed per control (18 px floor, 22 px skin floor; long languages best-fit down to 18). A text-size setting would need a global font scale applied through the skin (`CinzelScreenSkin`) with every plate re-fitted; it cannot be done safely as a one-line change. Recommended: a 3-step "Text size" (Normal / Large 115 percent / Largest 130 percent) applied in `CinzelScreenSkin.Apply` and `LocaleFit`, with the tour's `[TEXTFIT]` as the gate. Needs an owner go-ahead (layout risk on every kit screen).
2. Colour-blind aid: no option. The audit (`[COLORBLIND]`) shows lane and rarity colours are backed by a lane name / tag and a rarity letter (P516); nothing else needs a toggle today.
3. High contrast: none. The tour's `[CONTRAST]` lists low-contrast texts; a high-contrast mode is not planned.
4. Sound-off cues: covered (P522): damage numbers, lane tags, claim text, Vein Relay HIT / MISS, Embassy toast.
5. Haptics and sound toggles do not say what they cover (no hint line, unlike Skip spell cinematics).
6. Captions: the game has no voice-over; story text is on screen. Nothing to caption.
7. Touch-target size option: not offered; the 88 px gate is fixed.
