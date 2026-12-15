#!/usr/bin/env python3
"""Creates missing Unity .meta files for text assets written outside the editor
(Owner: qa-integration, Session 6).

Sessions without a Unity editor must still commit .meta files, otherwise Unity
generates random GUIDs on every machine and references break between branches.
Existing .meta files are never modified.

Usage: python3 Tools/qa/gen_missing_meta.py <path under Assets/> [...] [--dry-run]
"""
import argparse
import os
import sys
import uuid
from pathlib import Path

TEMPLATES = {
    "folder": "fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
              "  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".cs": "fileFormatVersion: 2\nguid: {guid}\nMonoImporter:\n  externalObjects: {{}}\n  serializedVersion: 2\n"
           "  defaultReferences: []\n  executionOrder: 0\n  icon: {{instanceID: 0}}\n  userData: \n"
           "  assetBundleName: \n  assetBundleVariant: \n",
    ".asmdef": "fileFormatVersion: 2\nguid: {guid}\nAssemblyDefinitionImporter:\n  externalObjects: {{}}\n"
               "  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".asmref": "fileFormatVersion: 2\nguid: {guid}\nAssemblyDefinitionReferenceImporter:\n  externalObjects: {{}}\n"
               "  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    "text": "fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n  userData: \n"
            "  assetBundleName: \n  assetBundleVariant: \n",
    "default": "fileFormatVersion: 2\nguid: {guid}\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n"
               "  assetBundleName: \n  assetBundleVariant: \n",
}
TEXT_EXT = {".txt", ".json", ".md", ".csv", ".xml", ".yaml", ".yml", ".bytes", ".html"}


def template_for(path: Path) -> str:
    if path.is_dir():
        return TEMPLATES["folder"]
    ext = path.suffix.lower()
    if ext in TEMPLATES:
        return TEMPLATES[ext]
    if ext in TEXT_EXT:
        return TEMPLATES["text"]
    return TEMPLATES["default"]


def hidden(name: str) -> bool:
    return name.startswith(".") or name.endswith("~") or name.endswith(".meta")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("paths", nargs="+", type=Path)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)
    created = 0
    for base in args.paths:
        base = base.resolve()
        if "Assets" not in base.parts:
            print(f"skip {base}: not under an Assets/ folder", file=sys.stderr)
            continue
        targets = [base]
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [d for d in dirnames if not hidden(d)]
            targets += [Path(dirpath) / d for d in dirnames]
            targets += [Path(dirpath) / f for f in filenames if not hidden(f)]
        for t in targets:
            if t.name == "Assets":
                continue
            meta = t.with_name(t.name + ".meta")
            if meta.exists():
                continue
            created += 1
            print(("would create " if args.dry_run else "create ") + str(meta))
            if not args.dry_run:
                meta.write_text(template_for(t).format(guid=uuid.uuid4().hex), encoding="utf-8")
    print(f"{created} .meta file(s) {'missing' if args.dry_run else 'created'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
