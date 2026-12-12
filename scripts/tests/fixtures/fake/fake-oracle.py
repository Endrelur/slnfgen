#!/usr/bin/env python3
"""A stand-in for scripts/msbuild_closure.py for the collector tests. It reads scenario.json next to it, writes the JSON
that the scenario gives for the repository and the configuration, and records what it was called with. Each call appends
its argument list to calls.log, and its environment to env-<n>.json, both next to this script. Standard library only."""

import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def record(argv):
    log_path = os.path.join(HERE, "calls.log")
    with open(log_path, "a", encoding="utf-8", newline="\n") as handle:
        handle.write(json.dumps(["oracle"] + argv) + "\n")
    count = sum(1 for _ in open(log_path, encoding="utf-8"))
    with open(os.path.join(HERE, "env-%d.json" % count), "w", encoding="utf-8") as handle:
        json.dump(dict(os.environ), handle, sort_keys=True)


def parse(argv):
    options = {"property": []}
    index = 0
    while index < len(argv):
        name = argv[index]
        if name == "--projects":
            values = []
            index += 1
            while index < len(argv) and not argv[index].startswith("--"):
                values.append(argv[index])
                index += 1
            options["projects"] = values
            continue
        if name in ("--repo", "--solution", "--json"):
            options[name[2:]] = argv[index + 1]
            index += 2
            continue
        if name == "--property":
            options["property"].append(argv[index + 1])
            index += 2
            continue
        if name == "--stub-missing-imports":
            options["stub"] = True  # recorded in the call log; the fake's closures do not depend on it
            index += 1
            continue
        raise SystemExit("fake oracle: unexpected argument %s" % name)
    return options


PROJECT_EXTENSIONS = (".csproj", ".vbproj", ".fsproj", ".vcxproj", ".proj")


def solution_entries(path):
    """The paths that a .sln or .slnx lists, as written (solution folders have no path and are not listed)."""
    with open(path, encoding="utf-8-sig", errors="replace") as handle:
        text = handle.read()
    if path.endswith(".slnx"):
        return re.findall(r'<Project\s+Path="([^"]+)"', text)
    return re.findall(r'^Project\("[^"]*"\)\s*=\s*"[^"]*",\s*"([^"]+)"', text, re.M)


def main(argv):
    record(argv)
    options = parse(argv)
    with open(os.path.join(HERE, "scenario.json"), encoding="utf-8") as handle:
        scenario = json.load(handle)
    configuration = "Release" if "Configuration=Release" in options["property"] else "Debug"
    repo_name = os.path.basename(os.path.normpath(options["repo"]))
    spec = scenario["oracles"][configuration][repo_name]
    report = {
        "closures": spec["closures"],
        "edges": spec["edges"],
        "tool": {
            "dotnet": scenario.get("oracleSdk", scenario["sdk"]),
            "evaluation": "traversal",
            "globalJson": spec.get("globalJson", "absent"),
            "msbuild": scenario.get("msbuild", "17.14.0.0"),
            "workspace": "repository",
        },
        "warnings": spec.get("warnings", []),
    }
    if "solution" in options:
        # The real oracle evaluates every entry of a solution, whatever its extension. An entry that is not a project
        # extension (a shared project, a .sqlproj) fails here, as it does on Linux, and is reported as an incomplete
        # closure with exit status 1. A run given --projects never sees it.
        for entry in solution_entries(os.path.join(options["repo"], options["solution"])):
            if not entry.lower().endswith(PROJECT_EXTENSIONS):
                report["closures"][entry] = {"closure": [entry], "complete": False}
                report["warnings"].append({"kind": "evaluation-failed", "project": entry, "variant": "",
                                           "message": "MSBUILD : error MSB4278: fake non-project entry %s" % entry})
    text = json.dumps(report, indent=2, sort_keys=True) + "\n"
    with open(options["json"], "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)
    return 1 if report["warnings"] else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
