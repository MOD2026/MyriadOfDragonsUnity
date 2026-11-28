from pathlib import Path
LANGS = ["en","ms","ja","ko","pt-BR","es-419","de","fr","it","nl","pl","id","th","zh-Hans","vi","ru","tr"]
FILES = ("title.txt", "short_description.txt", "full_description.txt", "release_notes.txt", "screenshot_captions.txt")
LIMITS = {"title.txt":30,"short_description.txt":80,"full_description.txt":4000,"release_notes.txt":500,"screenshot_captions.txt":80}
BANNED = ("demo","unavailable","not available","coming soon")
errors = []
root = Path("docs/PLAY_LISTING_PACKAGE")
for lang in LANGS:
    for name in FILES:
        path = root / lang / name
        if not path.exists():
            errors.append(f"missing: {path}")
            continue
        value = path.read_text(encoding="utf-8").replace("\r\n","\n").rstrip("\n")
        if name == "screenshot_captions.txt":
            lines = value.split("\n")
            if len(lines) != 8: errors.append(f"{path}: expected 8 captions")
            for i, line in enumerate(lines, 1):
                if len(line) > LIMITS[name]: errors.append(f"{path}:{i}: too long")
        elif len(value) > LIMITS[name]:
            errors.append(f"{path}: too long")
        if not value: errors.append(f"{path}: empty")
        if any(word in value.lower() for word in BANNED): errors.append(f"{path}: banned word")
if errors:
    print("FAIL")
    print("\n".join(errors))
    raise SystemExit(1)
print(f"PASS: {len(LANGS)} languages, {len(LANGS)*len(FILES)} files, 8 captions per language")


