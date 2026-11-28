"""Builds one native-review CSV per language (key, english, translation; UTF-8 with BOM for Excel) and the real glossary doc.
python -I tools/make_review_csv.py [outdir]   (default outdir: C:/Users/zihan/.codex/LANG_WORK/native_review)"""
import csv, io, json, os, sys
LOC = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Resources", "Localization")
OUT = sys.argv[1] if len(sys.argv) > 1 else "C:/Users/zihan/.codex/LANG_WORK/native_review"
LANGS = ["fr", "it", "nl", "pl", "id", "th", "zh-Hans", "vi", "ms", "ja", "ko", "pt-BR", "es-419", "de"]
TERMS = [("Warband", "shoppresenter_kit.warband"), ("Legion", "shoppresenter_kit.legion"), ("Sigil", "shoppresenter_kit.sigil"),
         ("Realm", "worldmapreviewkit.realm"), ("Quests", "dailyloginquestspresenter_kit.quests"),
         ("Loadout", "spellloadoutpickerpresenter_libraryv2.loadout"), ("Deck", "collectionpresenter.deck"),
         ("Guild", "guildhallentrypresenter.guild"), ("Gems", "shopgemspresenter.gems"), ("Avatar", "avatarpresenter.avatar"),
         ("Clash (in 'Clash 4/12')", "battlecombathud.clash"), ("Stamina (in '+100 STAMINA')", "shoppresenter.stamina")]
def load(l):
    return json.load(open(os.path.join(LOC, l + ".json"), encoding="utf-8"))["entries"]
en = load("en"); enm = {e["k"]: e["v"] for e in en}
os.makedirs(OUT, exist_ok=True)
for l in LANGS:
    t = {e["k"]: e["v"] for e in load(l)}
    with io.open(os.path.join(OUT, l + ".csv"), "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f); w.writerow(["key", "english", "translation", "your_fix"])
        for e in en:
            if e["v"].strip() and any(c.isalpha() for c in e["v"]):
                w.writerow([e["k"], e["v"], t.get(e["k"], ""), ""])
lines = ["# Native-review glossaries (generated from the real tables, not from memory)", "",
         "Source: Assets/Resources/Localization/<lang>.json. Regenerate with `python -I tools/make_review_csv.py`. UI shows these in CAPS where the English UI is all caps.", ""]
lines.append("| Term | key | English | " + " | ".join(LANGS) + " |")
lines.append("|---|---|---|" + "---|" * len(LANGS))
tabs = {l: {e["k"]: e["v"] for e in load(l)} for l in LANGS}
for name, k in TERMS:
    lines.append(f"| {name} | `{k}` | {enm.get(k,'')} | " + " | ".join(tabs[l].get(k, "").replace("|", "/") for l in LANGS) + " |")
io.open("docs/native_review/GLOSSARIES.md", "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
print("csv per language ->", OUT)
