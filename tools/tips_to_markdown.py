"""Render LoadingTips/Tips/en.json as a Markdown review list (stdout)."""
import json
import pathlib
from collections import Counter

root = pathlib.Path(__file__).resolve().parent.parent
tips = json.loads((root / "LoadingTips" / "Tips" / "en.json").read_text(encoding="utf-8"))["tips"]
counts = Counter(t["kind"] for t in tips)
print("# English starter tips (draft for review)\n")
print(f"{len(tips)} tips: {counts['practical']} practical, {counts['lore']} lore, {counts['humor']} humor. "
      "Tags in brackets. Ids stay stable for translations.")
for kind, title in [("practical", "Practical"), ("lore", "Lore"), ("humor", "Humor")]:
    print(f"\n## {title}\n")
    for t in tips:
        if t["kind"] != kind:
            continue
        tags = []
        if t["roles"] != ["any"]:
            role = "/".join(t["roles"])
            if t.get("dpsTypes"):
                role += f" ({'/'.join(t['dpsTypes'])})"
            tags.append(role)
        if t["duties"] != ["any"]:
            tags.append("/".join(t["duties"]))
        if t["expansion"]:
            tags.append(t["expansion"].upper())
        if t["zones"]:
            tags.append(", ".join(t["zones"]))
        tag_text = f" *[{'; '.join(tags)}]*" if tags else ""
        print(f"- {t['text']}{tag_text} `{t['id']}`")
