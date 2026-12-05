# Contributing tips and translations

Tips live in `LoadingTips/Tips/` as JSON. Pull requests are welcome. CI runs `tools/validate_tips.py` on every PR, and you can run it locally with `python3 tools/validate_tips.py`.

## How the packs fit together

- `en.json` is the base pack. It defines every tip: its id, its tags (kind, roles, duties, expansion, zones) and its English text.
- Every other pack, such as `hu.json`, only translates text. Each entry is an `id` from `en.json` and a `text`:

  ```json
  { "id": "tank.face-away", "text": "Fordítsd el a bosst a csapattól, ..." }
  ```

- If a translation is missing, the plugin shows the English text, so a partial translation is fine to ship.

## Writing a tip

- Keep it to 140 characters or fewer, in every language.
- Keep it evergreen: no patch numbers, prices or the current meta.
- Write lore in your own words. Don't copy quest or item text from the game.
- Lore tips need an `expansion` so the spoiler gate can hold them back until the player gets there.
- Humor is affectionate: no jokes about races judging players.
- New tips go in `en.json` first. Translations can follow in the same or a later PR.

## Translating

1. Copy the entries you want to translate from `en.json` into your language's pack, keeping only `id` and `text`.
2. Translate the text. Keep game terms the way players in your language actually say them. The Hungarian pack keeps ability names and words like tank, healer, DPS, pull and aggro in English, because Hungarian players use those.
3. Run `python3 tools/validate_tips.py`. It reports unknown ids, duplicates and texts over 140 characters, and lists the tips that aren't translated yet.
4. Open a pull request.

### Fixing an existing translation

Edit the `text` for that id in the language's pack and open a PR. In the PR description, say what was wrong (meaning, tone or a typo) so reviewers who don't speak the language can follow along.

### Adding a new language

Create `LoadingTips/Tips/<code>.json` with `"language": "<code>"`. The plugin also needs to know about the language: add it to `TipLanguage` in `Configuration.cs` and map it in `TipRepository.ResolveLanguage`. Bundled packs are found automatically. If you're not comfortable with the C# side, open the PR with just the JSON and say so; a maintainer will wire it up.

## Writing tips in game

The settings window (`/tips`) has a **Tip editor** tab. It lists every tip with filters, and lets you change text, tags, the expansion and a required quest, or add new tips. Saved changes go to `my-tips.json` (and `my-tips.<lang>.json` for translations) in your packs folder and override the bundled tips right away. A tip you changed is marked with `*`; hold Ctrl and click **Revert to built-in** to undo it.

To contribute a tip, use the copy buttons: **Tip (en.json)** copies the tip object for `en.json`, the language buttons copy the entry for that language's pack, and **All my tips** copies your whole pack.

### Your packs folder

Any `*.json` file in the packs folder is loaded at startup, and again when you press **Reload packs** in the editor. The editor shows the folder's path; it is `pluginConfigs/LoadingTips/packs` in your Dalamud config folder. Packs use the same format as the bundled ones: an English pack adds tips or replaces bundled tips with the same id, and a pack in another language adds or replaces translations. Tips that fail validation are skipped and listed in the editor.
