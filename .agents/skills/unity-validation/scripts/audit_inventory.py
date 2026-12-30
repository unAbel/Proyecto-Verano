#!/usr/bin/env python3
"""Read-only ChainFall inventory and Unity text-reference checks."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path
import re
import sys

META_GUID = re.compile(r"^guid: ([a-f0-9]{32})$", re.MULTILINE)
ASSET_GUID = re.compile(r"\bguid: ([a-f0-9]{32})\b")
OBJECT_ID = re.compile(r"^--- !u!\d+ &(-?\d+)\b", re.MULTILINE)
LOCAL_ID = re.compile(r"\{fileID:\s*(-?\d+)\s*\}")
IGNORED = {".DS_Store"}


def inside_root(root, value):
    path = (root / value).resolve()
    return path.relative_to(root)


def inventory(root, scopes):
    files = {}
    for relative in scopes:
        scope = root / relative
        if not scope.is_dir():
            raise ValueError(f"Missing inventory directory: {relative}")
        for path in sorted(scope.rglob("*")):
            if path.is_file() and path.name not in IGNORED:
                name = path.relative_to(root).as_posix()
                files[name] = hashlib.sha256(path.read_bytes()).hexdigest()
    return files


def snapshot(root, scopes):
    return {"scopes": scopes, "files": inventory(root, scopes)}


def compare(root, baseline, allowed):
    before = baseline["files"]
    after = inventory(root, baseline["scopes"])
    differences = {
        "added": sorted(after.keys() - before.keys()),
        "removed": sorted(before.keys() - after.keys()),
        "changed": sorted(name for name in after.keys() & before.keys()
                          if after[name] != before[name]),
    }
    unexpected = sorted(name for paths in differences.values() for name in paths
                        if not any(name == item or name.startswith(item + "/") for item in allowed))
    return {**differences, "unexpected": unexpected}, bool(unexpected)


def index_guids(root, directory):
    index = defaultdict(list)
    for path in sorted((root / directory).rglob("*.meta")):
        match = META_GUID.search(path.read_text(encoding="utf-8"))
        if match:
            index[match[1]].append(path.relative_to(root).as_posix())
    return index


def references(root, files):
    assets = index_guids(root, "Assets")
    package_cache = root / "Library/PackageCache"
    packages = index_guids(root, "Library/PackageCache")
    known = assets.keys() | packages.keys()
    duplicates = {guid: paths for guid, paths in assets.items() if len(paths) > 1}
    missing_meta = sorted(path.relative_to(root).as_posix()
                          for path in (root / "Assets/Game").rglob("*")
                          if path.is_file() and path.name not in IGNORED and path.suffix != ".meta"
                          and not path.with_name(path.name + ".meta").is_file())
    per_file = {}
    for relative in files:
        body = (root / relative).read_text(encoding="utf-8")
        if not body.startswith("%YAML"):
            raise ValueError(f"Expected Unity text serialization: {relative}")
        objects = Counter(OBJECT_ID.findall(body))
        per_file[relative] = {
            "unresolved_guids": sorted(guid for guid in set(ASSET_GUID.findall(body))
                                       if guid not in known and not guid.startswith("0" * 16)),
            "unresolved_local_file_ids": sorted(set(LOCAL_ID.findall(body)) - objects.keys() - {"0"}),
            "duplicate_object_ids": sorted(number for number, count in objects.items() if count > 1),
        }
    report = {"package_cache_present": package_cache.is_dir(), "duplicate_asset_guids": duplicates,
              "missing_game_meta": missing_meta, "files": per_file}
    failed = bool(duplicates or missing_meta or any(any(checks.values()) for checks in per_file.values()))
    return report, failed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("snapshot").add_argument("scopes", nargs="+")
    comparison = commands.add_parser("compare")
    comparison.add_argument("baseline", type=Path)
    comparison.add_argument("--allow", action="append", default=[])
    commands.add_parser("references").add_argument("files", nargs="+")
    args = parser.parse_args()
    root = args.root.resolve()
    failed = False
    try:
        if not all((root / name).is_dir() for name in ("Assets", "Packages", "ProjectSettings")):
            raise ValueError(f"Not a Unity project root: {root}")
        if args.command == "snapshot":
            result = snapshot(root, [inside_root(root, item).as_posix() for item in args.scopes])
        elif args.command == "compare":
            baseline = json.loads(args.baseline.read_text(encoding="utf-8"))
            baseline["scopes"] = [inside_root(root, item).as_posix() for item in baseline["scopes"]]
            result, failed = compare(root, baseline, [inside_root(root, item).as_posix() for item in args.allow])
        else:
            result, failed = references(root, [inside_root(root, item).as_posix() for item in args.files])
    except (OSError, ValueError, KeyError) as error:
        parser.error(str(error))

    print(json.dumps(result, ensure_ascii=False, indent=2, sort_keys=True))
    return int(failed)


if __name__ == "__main__":
    sys.exit(main())
