"""Validate tip packs in LoadingTips/Tips. Exit code 1 on any error.

The English pack is the base: it defines every tip id and its tags.
Other language packs only translate text by id (wired up in step 3).
"""
import json
import pathlib
import sys

MAX_LEN = 140
KINDS = {"practical", "lore", "humor"}
ROLES = {"any", "tank", "healer", "dps"}
DPS_TYPES = {"melee", "ranged", "caster"}
DUTIES = {"any", "overworld", "dungeon", "trial", "raid", "alliance", "pvp", "field"}
EXPANSIONS = {None, "arr", "hw", "sb", "shb", "ew", "dt"}

root = pathlib.Path(__file__).resolve().parent.parent / "LoadingTips" / "Tips"
errors = []

pack = json.loads((root / "en.json").read_text(encoding="utf-8"))
seen = set()
for tip in pack["tips"]:
    tid = tip.get("id", "<missing id>")
    def err(msg):
        errors.append(f"{tid}: {msg}")
    if tid in seen:
        err("duplicate id")
    seen.add(tid)
    if tip.get("kind") not in KINDS:
        err(f"unknown kind {tip.get('kind')!r}")
    if not set(tip.get("roles", [])) <= ROLES:
        err(f"unknown role in {tip.get('roles')}")
    dps_types = set(tip.get("dpsTypes", []))
    if not dps_types <= DPS_TYPES:
        err(f"unknown dpsType in {tip.get('dpsTypes')}")
    if dps_types and "dps" not in tip.get("roles", []):
        err("dpsTypes needs the dps role")
    if not set(tip.get("duties", [])) <= DUTIES:
        err(f"unknown duty in {tip.get('duties')}")
    if tip.get("expansion") not in EXPANSIONS:
        err(f"unknown expansion {tip.get('expansion')!r}")
    if tip.get("kind") == "lore" and tip.get("expansion") is None:
        err("lore tips need an expansion for the spoiler gate")
    text = tip.get("text", "")
    if not text.strip():
        err("empty text")
    elif len(text) > MAX_LEN:
        err(f"text is {len(text)} chars (max {MAX_LEN})")

for e in errors:
    print(e)
print(f"{len(pack['tips'])} tips checked, {len(errors)} errors")
sys.exit(1 if errors else 0)
