#!/usr/bin/env python3
"""A stand-in for the dotnet command for the collector tests: dotnet --version prints the SDK version that scenario.json
names. Every call is appended to calls.log next to it. Standard library only."""

import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))


def main(argv):
    with open(os.path.join(HERE, "calls.log"), "a", encoding="utf-8", newline="\n") as handle:
        handle.write(json.dumps(["dotnet"] + argv + ["in:" + os.getcwd()]) + "\n")
    with open(os.path.join(HERE, "scenario.json"), encoding="utf-8") as handle:
        scenario = json.load(handle)
    if argv != ["--version"]:
        print("fake dotnet: only --version is supported", file=sys.stderr)
        return 2
    # a global.json that pins the SDK 99.0.100 stands for a pin that no installed SDK satisfies
    if os.path.isfile("global.json") and "99.0.100" in open("global.json", encoding="utf-8").read():
        print("The command could not be loaded, possibly because: A compatible .NET SDK was not found.", file=sys.stderr)
        return 1
    print(scenario["sdk"])
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
