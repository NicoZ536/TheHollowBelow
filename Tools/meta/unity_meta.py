#!/usr/bin/env python3
"""Create and verify Unity .meta files without the Unity Editor.

Cloud sessions cannot run the Editor, but every file/folder below Assets/ needs a committed .meta
with a stable GUID (otherwise each machine generates different GUIDs and references break).

Usage:
  python3 Tools/meta/unity_meta.py generate            # create missing metas for everything under Assets/
  python3 Tools/meta/unity_meta.py generate <paths..>  # only for the given files/folders (and their parents)
  python3 Tools/meta/unity_meta.py check               # CI: missing/orphan metas, invalid or duplicate GUIDs

Templates match what Unity 6 writes, so the Editor does not rewrite them. Unknown extensions get a minimal
meta (fileFormatVersion + guid); Unity fills in importer defaults on first import and keeps the GUID.
"""
import os
import re
import sys
import uuid

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ASSETS = os.path.join(ROOT, "Assets")
GUID_RE = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)
# Unity ignores these (no meta): hidden files, files ending with ~, and .tmp.
IGNORED_SUFFIXES = ("~", ".tmp")

TEMPLATES = {
    "folder": "fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".cs": "fileFormatVersion: 2\nguid: {guid}\nMonoImporter:\n  externalObjects: {{}}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {{instanceID: 0}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".asmdef": "fileFormatVersion: 2\nguid: {guid}\nAssemblyDefinitionImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".asmref": "fileFormatVersion: 2\nguid: {guid}\nAssemblyDefinitionReferenceImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    "text": "fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    "minimal": "fileFormatVersion: 2\nguid: {guid}\n",
}
TEXT_EXTENSIONS = {".md", ".txt", ".json", ".xml", ".csv", ".yaml", ".yml", ".html", ".htm", ".bytes"}


def is_ignored(name):
    return name.startswith(".") or name.endswith(IGNORED_SUFFIXES)


def template_for(path):
    if os.path.isdir(path):
        return TEMPLATES["folder"]
    ext = os.path.splitext(path)[1].lower()
    if ext in TEMPLATES:
        return TEMPLATES[ext]
    if ext in TEXT_EXTENSIONS:
        return TEMPLATES["text"]
    return TEMPLATES["minimal"]


def walk_assets():
    """Yields every file and folder below Assets/ that Unity imports (excluding .meta files)."""
    for directory, dirs, files in os.walk(ASSETS):
        dirs[:] = sorted(d for d in dirs if not is_ignored(d))
        for d in dirs:
            yield os.path.join(directory, d)
        for f in sorted(files):
            if not f.endswith(".meta") and not is_ignored(f):
                yield os.path.join(directory, f)


def existing_guids():
    guids = {}
    for directory, dirs, files in os.walk(ASSETS):
        for f in files:
            if f.endswith(".meta"):
                path = os.path.join(directory, f)
                match = GUID_RE.search(open(path, encoding="utf-8").read())
                if match:
                    guids.setdefault(match.group(1), []).append(path)
    return guids


def generate(paths):
    used = set(existing_guids())
    targets = []
    if not paths:
        targets = list(walk_assets())
    else:
        for p in paths:
            p = os.path.abspath(p)
            if not p.startswith(ASSETS + os.sep):
                print(f"skip (not under Assets/): {p}")
                continue
            # include parent folders up to Assets/
            parent = os.path.dirname(p)
            chain = []
            while parent != ASSETS:
                chain.append(parent)
                parent = os.path.dirname(parent)
            targets.extend(reversed(chain))
            targets.append(p)
            if os.path.isdir(p):
                targets.extend(x for x in walk_assets() if x.startswith(p + os.sep))
    created = 0
    for target in dict.fromkeys(targets):
        meta = target + ".meta"
        if os.path.exists(meta) or not os.path.exists(target):
            continue
        guid = uuid.uuid4().hex
        while guid in used:
            guid = uuid.uuid4().hex
        used.add(guid)
        with open(meta, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(template_for(target).format(guid=guid))
        created += 1
        print("created", os.path.relpath(meta, ROOT))
    print(f"{created} meta file(s) created.")
    return 0


def check():
    errors = []
    for asset in walk_assets():
        if not os.path.exists(asset + ".meta"):
            errors.append(f"missing meta: {os.path.relpath(asset, ROOT)}.meta")
    for directory, dirs, files in os.walk(ASSETS):
        for f in files:
            if f.endswith(".meta"):
                meta = os.path.join(directory, f)
                if not os.path.exists(meta[:-5]):
                    errors.append(f"orphan meta (asset deleted?): {os.path.relpath(meta, ROOT)}")
                elif not GUID_RE.search(open(meta, encoding="utf-8").read()):
                    errors.append(f"invalid/missing guid: {os.path.relpath(meta, ROOT)}")
    for guid, metas in existing_guids().items():
        if len(metas) > 1:
            errors.append(f"duplicate guid {guid}: " + ", ".join(os.path.relpath(m, ROOT) for m in metas))
    for e in errors:
        print("ERROR", e)
    print(f"meta check: {len(errors)} error(s).")
    return 1 if errors else 0


if __name__ == "__main__":
    if len(sys.argv) < 2 or sys.argv[1] not in ("generate", "check"):
        print(__doc__)
        sys.exit(2)
    sys.exit(generate(sys.argv[2:]) if sys.argv[1] == "generate" else check())
