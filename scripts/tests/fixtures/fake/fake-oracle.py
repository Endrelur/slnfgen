#!/usr/bin/env python3
"""A stand-in for scripts/msbuild_closure.py for the collector tests. It reads scenario.json next to it, writes the JSON
that the scenario gives for the repository and the configuration, and records what it was called with. Each call appends
its argument list to calls.log, and its environment to env-<n>.json, both next to this script. Standard library only."""

import json
import os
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
    text = json.dumps(report, indent=2, sort_keys=True) + "\n"
    with open(options["json"], "w", encoding="utf-8", newline="\n") as handle:
        handle.write(text)
    return 1 if report["warnings"] else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
