#!/usr/bin/env python3
"""A stand-in for slnfgen for the collector tests. It reads scenario.json next to it and writes the .slnf files that the
scenario describes, so the collector's paths and counts can be checked without dotnet. It appends every call to calls.log
next to it, as one JSON list of arguments per line. Standard library only."""

import json
import os
import sys
import time

HERE = os.path.dirname(os.path.abspath(__file__))


def load_scenario():
    with open(os.path.join(HERE, "scenario.json"), encoding="utf-8") as handle:
        return json.load(handle)


def log_call(argv):
    with open(os.path.join(HERE, "calls.log"), "a", encoding="utf-8", newline="\n") as handle:
        handle.write(json.dumps(["slnfgen"] + argv) + "\n")


def main(argv):
    log_call(argv)
    scenario = load_scenario()
    if argv == ["--version"]:
        print(scenario.get("version", "0.2.0"))
        return 0
    if len(argv) < 2 or argv[0] != "generate":
        print("fake slnfgen: unknown command", file=sys.stderr)
        return 2
    with open(argv[1], encoding="utf-8") as handle:
        config = json.load(handle)
    config_dir = os.path.dirname(os.path.abspath(argv[1]))
    repo = scenario["repos"][os.path.basename(config["solution"])]
    if repo.get("delayMs"):
        time.sleep(repo["delayMs"] / 1000.0)
    filters = []
    for entry in config["filters"]:
        key = entry["include"][0]["project"] if entry.get("include") else "*"
        projects = repo["filters"].get(key, [])
        out_dir = os.path.join(config_dir, entry["output"]["directory"])
        os.makedirs(out_dir, exist_ok=True)
        out_path = os.path.join(out_dir, entry["name"] + ".slnf")
        document = {"solution": {"path": "fake.sln", "projects": [p.replace("/", "\\") for p in projects]}}
        with open(out_path, "w", encoding="utf-8", newline="\n") as handle:
            json.dump(document, handle, indent=2)
        filters.append({
            "name": entry["name"],
            "outputPath": out_path,
            "projectCount": len(projects),
            "change": "new",
            "written": "written",
            "added": projects,
            "removed": [],
            "solutionPathChanged": False,
        })
    report = {"filters": filters, "findings": repo.get("findings", []), "hasDrift": True}
    sys.stdout.write(json.dumps(report, indent=2) + "\n")
    return repo.get("exit", 0)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
