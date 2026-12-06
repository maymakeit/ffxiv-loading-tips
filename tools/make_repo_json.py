"""Writes repo.json (a Dalamud custom plugin repository) next to the packaged plugin.

Usage: make_repo_json.py <packager output dir> <owner/repo> <tag>

The packager's LoadingTips.json already has the name, version and API level; this adds
the download links for the release and the update time.
"""
import json
import pathlib
import sys
import time

out_dir, repository, tag = pathlib.Path(sys.argv[1]), sys.argv[2], sys.argv[3]
if not (out_dir / "latest.zip").exists():
    sys.exit(f"{out_dir / 'latest.zip'} is missing; did the Release build run the packager?")

manifest = json.loads((out_dir / "LoadingTips.json").read_text(encoding="utf-8-sig"))
download = f"https://github.com/{repository}/releases/download/{tag}/latest.zip"
manifest.update(
    DownloadLinkInstall=download,
    DownloadLinkUpdate=download,
    DownloadLinkTesting=download,
    LastUpdate=int(time.time()),
)
(out_dir / "repo.json").write_text(json.dumps([manifest], indent=2), encoding="utf-8")
print(json.dumps(manifest, indent=2))
