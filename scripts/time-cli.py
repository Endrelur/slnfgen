#!/usr/bin/env python3
"""Times the slnfgen command line end to end on the pinned fixtures, and hashes what it writes. Standard library only.

Usage:
  scripts/time-cli.py setup   <cli_dll_folder> <out_root>             write one workspace per fixture and variant
  scripts/time-cli.py time    <cli_dll_folder> <out_root> <json_out>  time every fixture, variant and mode
  scripts/time-cli.py startup <cli_dll_folder> <json_out>             time --version and --help
  scripts/time-cli.py hash    <cli_dll_folder> <out_root> <json_out>  run each mode once in a fresh folder and hash the .slnf files

<cli_dll_folder> is the folder that holds slnfgen.dll, for example src/SlnfGen.Cli/bin/Release/net10.0. The fixtures are read
from .fixtures at the repository root, or from SLNFGEN_FIXTURES_DIR. Every timed run is a fresh process. Two warm-up runs come
before the recorded runs, and the report gives the median, minimum and maximum. PERF_RUNS changes the number of recorded runs.
See docs/performance.md for how the numbers are used.
"""
import hashlib
import json
import os
import shutil
import statistics
import subprocess
import sys
import tempfile
import time

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
REPO_ROOT = os.path.dirname(SCRIPT_DIR)
FIXTURES = os.environ.get("SLNFGEN_FIXTURES_DIR") or os.path.join(REPO_ROOT, ".fixtures")
WARMUP_RUNS = 2
RECORDED_RUNS = int(os.environ.get("PERF_RUNS", "10"))

SOLUTIONS = {
    "sdk": "sdk/sdk.slnx",
    "roslyn": "roslyn/Roslyn.slnx",
    "aspnetcore": "aspnetcore/AspNetCore.slnx",
}
VARIANTS = ["all", "everything", "no-tests", "one-with-deps", "one-without-deps"]
MODES = {
    "single": [],
    "parallel-default": ["--parallel"],
    "parallel-4": ["--parallel", "4"],
}


def load_pins():
    with open(os.path.join(REPO_ROOT, "fixtures.json"), encoding="utf-8") as handle:
        return json.load(handle)


def filter_for(name, central):
    """The four standard filters of the integration tests, by name."""
    test_exclusions = [
        {"project": "**/*Test*/**", "withDependencies": False},
        {"project": "**/test/**", "withDependencies": False},
    ]
    table: dict = {
        "everything": {"name": "everything"},
        "no-tests": {"name": "no-tests", "exclude": test_exclusions},
        "one-with-deps": {"name": "one-with-deps", "include": [{"project": central, "withDependencies": True}]},
        "one-without-deps": {"name": "one-without-deps", "include": [{"project": central, "withDependencies": False}]},
    }
    return table[name]


def with_output(filter_spec: dict) -> dict:
    filter_spec = dict(filter_spec)
    filter_spec["output"] = {"directory": "filters"}
    return filter_spec


def write_workspaces(out_root):
    pins = load_pins()
    for repo, solution_rel in SOLUTIONS.items():
        pin = pins[repo]
        central = pin["centralProject"]
        for variant in VARIANTS:
            workspace = os.path.join(out_root, "ws", repo, variant)
            os.makedirs(workspace, exist_ok=True)
            solution_abs = os.path.join(FIXTURES, solution_rel)
            config: dict = {"solution": os.path.relpath(solution_abs, workspace).replace(os.sep, "/")}
            if pin.get("properties"):
                config["properties"] = {}
                for key, value in pin["properties"].items():
                    folder = os.path.normpath(os.path.join(os.path.dirname(solution_abs), value))
                    rel = os.path.relpath(folder, workspace).replace(os.sep, "/")
                    config["properties"][key] = rel if rel.endswith("/") else rel + "/"
            if variant == "all":
                config["filters"] = [with_output(filter_for(name, central))
                                     for name in ["everything", "no-tests", "one-with-deps", "one-without-deps"]]
            else:
                config["filters"] = [with_output(filter_for(variant, central))]
            with open(os.path.join(workspace, "slnfgen.json"), "w", encoding="utf-8") as handle:
                json.dump(config, handle, indent=2)
            print(f"wrote {workspace}")


def cli_command(cli_dir):
    return ["dotnet", os.path.join(cli_dir, "slnfgen.dll")]


def run_generate(cli_dir, config_path, mode_args):
    args = cli_command(cli_dir) + ["generate", config_path] + mode_args + ["--format", "json", "--no-animation"]
    start = time.perf_counter()
    proc = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False)
    elapsed = time.perf_counter() - start
    return elapsed, proc.returncode, proc.stderr.decode("utf-8", "replace")


def summarise(samples):
    return {
        "runs": len(samples),
        "median_ms": round(statistics.median(samples) * 1000, 2),
        "min_ms": round(min(samples) * 1000, 2),
        "max_ms": round(max(samples) * 1000, 2),
        "samples_ms": [round(sample * 1000, 2) for sample in samples],
    }


def time_all(cli_dir, out_root, json_out):
    results = []
    for repo in SOLUTIONS:
        for variant in VARIANTS:
            config_path = os.path.join(out_root, "ws", repo, variant, "slnfgen.json")
            for mode, mode_args in MODES.items():
                for _ in range(WARMUP_RUNS):
                    run_generate(cli_dir, config_path, mode_args)
                samples = []
                exit_codes = set()
                for _ in range(RECORDED_RUNS):
                    elapsed, code, _ = run_generate(cli_dir, config_path, mode_args)
                    samples.append(elapsed)
                    exit_codes.add(code)
                row = {"repo": repo, "variant": variant, "mode": mode, "exit_codes": sorted(exit_codes)}
                row.update(summarise(samples))
                results.append(row)
                print(f"{repo:10} {variant:17} {mode:17} median={row['median_ms']:9.2f} "
                      f"min={row['min_ms']:9.2f} max={row['max_ms']:9.2f} exit={row['exit_codes']}", flush=True)
    with open(json_out, "w", encoding="utf-8") as handle:
        json.dump(results, handle, indent=2)


def startup(cli_dir, json_out):
    results = {}
    for flag in ["--version", "--help"]:
        for _ in range(WARMUP_RUNS):
            subprocess.run(cli_command(cli_dir) + [flag], stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False)
        samples = []
        for _ in range(RECORDED_RUNS):
            start = time.perf_counter()
            subprocess.run(cli_command(cli_dir) + [flag], stdout=subprocess.PIPE, stderr=subprocess.PIPE, check=False)
            samples.append(time.perf_counter() - start)
        results[flag] = summarise(samples)
        print(f"startup {flag:10} median={results[flag]['median_ms']} min={results[flag]['min_ms']} "
              f"max={results[flag]['max_ms']}", flush=True)
    with open(json_out, "w", encoding="utf-8") as handle:
        json.dump(results, handle, indent=2)


def hash_outputs(cli_dir, out_root, json_out):
    """Runs every workspace and mode once and hashes the .slnf bytes it writes.

    The runs happen in place: a .slnf records project paths relative to its own folder, so a copy at another depth would
    produce different bytes. The filters folder is cleared before each run, so every hashed file was written by that run.
    """
    digests = {}
    for repo in SOLUTIONS:
        for variant in VARIANTS:
            workspace = os.path.join(out_root, "ws", repo, variant)
            config_path = os.path.join(workspace, "slnfgen.json")
            filters_dir = os.path.join(workspace, "filters")
            for mode, mode_args in MODES.items():
                shutil.rmtree(filters_dir, ignore_errors=True)
                _, code, err = run_generate(cli_dir, config_path, mode_args)
                for name in sorted(os.listdir(filters_dir)) if os.path.isdir(filters_dir) else []:
                    with open(os.path.join(filters_dir, name), "rb") as handle:
                        digests[f"{repo}/{variant}/{mode}/{name}"] = hashlib.sha256(handle.read()).hexdigest()
                digests[f"{repo}/{variant}/{mode}/#exit"] = str(code)
                if code != 0:
                    digests[f"{repo}/{variant}/{mode}/#stderr"] = err[:300]
    with open(json_out, "w", encoding="utf-8") as handle:
        json.dump(digests, handle, indent=2, sort_keys=True)
    print(f"hashed {len(digests)} entries")


def main(argv):
    if len(argv) < 3:
        print(__doc__)
        return 2
    command = argv[1]
    if command == "setup":
        write_workspaces(argv[3])
    elif command == "time":
        time_all(argv[2], argv[3], argv[4])
    elif command == "startup":
        startup(argv[2], argv[3])
    elif command == "hash":
        hash_outputs(argv[2], argv[3], argv[4])
    else:
        print(__doc__)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
