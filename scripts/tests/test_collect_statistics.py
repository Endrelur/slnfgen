#!/usr/bin/env python3
"""Tests for scripts/collect-statistics.py. The collector runs against a fake slnfgen, a fake oracle and a fake dotnet, so
these tests need neither dotnet nor the network. Each test group is a TestCase class; run one with its name as the
argument, as scripts/tests/test-collect-statistics.sh does:

    python3 scripts/tests/test_collect_statistics.py CollectorTests
"""

import ast
import glob
import importlib.util
import json
import os
import shutil
import statistics
import subprocess
import sys
import tempfile
import unittest

TESTS_DIR = os.path.dirname(os.path.abspath(__file__))
SCRIPTS_DIR = os.path.dirname(TESTS_DIR)
REPO_ROOT = os.path.dirname(SCRIPTS_DIR)
COLLECTOR = os.path.join(SCRIPTS_DIR, "collect-statistics.py")
FIXTURES = os.path.join(TESTS_DIR, "fixtures")
FAKE_DIR = os.path.join(FIXTURES, "fake")
COLLECT_FIXTURES = os.path.join(FIXTURES, "collect")
GOLDEN_REPO = os.path.join(COLLECT_FIXTURES, "golden-repo")
SANDBOX_REPO = os.path.join(COLLECT_FIXTURES, "sandbox-repo")
SANDBOX_PROJECTS = ["src/Dup/Dup.csproj", "src/Other/Other.csproj", "tests/Dup/Dup.csproj"]
TOOL_COMMIT = "4a8f10fdf1924b7aefa9c4e17e7ee85a810b5167"
OTHER_COMMIT = "0123456789abcdef0123456789abcdef01234567"
COLLECTED_ON = "2026-12-03"

# The collector module has a hyphen in its name, so it is loaded by path for the unit tests of its functions.
_spec = importlib.util.spec_from_file_location("collect_statistics", COLLECTOR)
collect = importlib.util.module_from_spec(_spec) if os.path.exists(COLLECTOR) else None
if collect is not None:
    _spec.loader.exec_module(collect)


def load_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def read_bytes(path):
    with open(path, "rb") as handle:
        return handle.read()


def listing(root):
    """Every file and folder below root with its size, as a sorted list, for the no-write checks."""
    found = []
    for directory, folders, files in os.walk(root):
        for name in sorted(folders + files):
            full = os.path.join(directory, name)
            found.append((os.path.relpath(full, root), os.path.getsize(full) if os.path.isfile(full) else -1))
    return sorted(found)


class Workspace:
    """A temporary folder with a fake tool directory, a git checkout of the golden repository, the pins, a data file and a
    cache folder. The collector is run from here with every path pointed into the folder."""

    def __init__(self, scenario=None, pins=None, name="golden", repo_source=GOLDEN_REPO, data=None):
        self.root = tempfile.mkdtemp(prefix="collect-test-", dir=os.environ.get("TMPDIR"))
        self.name = name
        self.fake = os.path.join(self.root, "fake")
        self.checkouts = os.path.join(self.root, "checkouts")
        self.cache = os.path.join(self.root, "cache")
        self.data = os.path.join(self.root, "data", "statistics.json")
        self.fixtures = os.path.join(self.root, "fixtures.json")
        os.makedirs(self.fake)
        for file_name in ("fake-slnfgen.py", "fake-oracle.py", "fake-dotnet.py"):
            shutil.copy(os.path.join(FAKE_DIR, file_name), self.fake)
        self.set_scenario(scenario if scenario is not None else load_json(os.path.join(FAKE_DIR, "golden-scenario.json")))
        self.commit = self._make_checkout(repo_source)
        self.set_pins(pins)
        if data is not None:
            os.makedirs(os.path.dirname(self.data), exist_ok=True)
            with open(self.data, "w", encoding="utf-8", newline="\n") as handle:
                handle.write(data)

    def close(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def set_scenario(self, scenario):
        with open(os.path.join(self.fake, "scenario.json"), "w", encoding="utf-8", newline="\n") as handle:
            json.dump(scenario, handle, indent=2, sort_keys=True)

    def scenario(self):
        return load_json(os.path.join(self.fake, "scenario.json"))

    def calls_with_folder(self, prefix):
        """Every call as a list whose last item is 'in:<folder>', the folder that the fake was run in."""
        path = os.path.join(self.fake, "calls.log")
        if not os.path.exists(path):
            return []
        with open(path, encoding="utf-8") as handle:
            rows = [json.loads(line) for line in handle if line.strip()]
        return [row[1:] for row in rows if row[0] == prefix]

    def calls(self, prefix):
        path = os.path.join(self.fake, "calls.log")
        if not os.path.exists(path):
            return []
        with open(path, encoding="utf-8") as handle:
            rows = [json.loads(line) for line in handle if line.strip()]
        return [row[1:] for row in rows if row[0] == prefix]

    def _make_checkout(self, source):
        target = os.path.join(self.checkouts, self.name)
        shutil.copytree(source, target)
        git = ["git", "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false"]
        subprocess.run(["git", "init", "-q", target], check=True)
        subprocess.run(git + ["-C", target, "add", "-A"], check=True)
        subprocess.run(git + ["-C", target, "commit", "-q", "-m", "golden"], check=True)
        head = subprocess.run(["git", "-C", target, "rev-parse", "HEAD"], check=True, capture_output=True, text=True)
        return head.stdout.strip()

    def set_pins(self, pins=None):
        if pins is None:
            pins = {
                self.name: {
                    "url": "https://github.com/example/" + self.name,
                    "commit": self.commit,
                    "solution": "Golden.slnx",
                    "properties": {},
                    "purposes": ["corpus"],
                    "note": "test",
                }
            }
        with open(self.fixtures, "w", encoding="utf-8", newline="\n") as handle:
            json.dump(pins, handle, indent=2)

    def command(self, *extra, cli="fake-slnfgen.py", tool_commit=TOOL_COMMIT, tool_build="release-download", timing=False):
        argv = [sys.executable, COLLECTOR,
                "--cli", os.path.join(self.fake, cli),
                "--fixtures", self.fixtures,
                "--checkouts", self.checkouts,
                "--data", self.data,
                "--cache-dir", self.cache,
                "--oracle", os.path.join(self.fake, "fake-oracle.py"),
                "--make-solution", os.path.join(SCRIPTS_DIR, "make-solution.py"),
                "--dotnet", os.path.join(self.fake, "fake-dotnet.py"),
                "--collected-on", COLLECTED_ON]
        if tool_commit is not None:
            argv += ["--tool-commit", tool_commit]
        if tool_build is not None:
            argv += ["--tool-build", tool_build]
        if timing:
            argv.append("--timing")
        return argv + list(extra)

    def run(self, *extra, env=None, **options):
        child_env = dict(os.environ)
        if env:
            child_env.update(env)
        return subprocess.run(self.command(*extra, **options), capture_output=True, text=True, env=child_env)

    def collect(self, *extra, **options):
        return self.run(*extra, **options)

    def data_json(self):
        return load_json(self.data)

    def run_result(self):
        return self.data_json()["runs"][-1]


def normalize_argument(value, workspace):
    text = value
    if text.startswith(workspace.checkouts):
        text = "<checkout>" + text[len(workspace.checkouts) + len(os.sep) + len(workspace.name):]
    if "collect-test-" in text and text.endswith(".json"):
        text = "<json>"
    return text


class CollectorTests(unittest.TestCase):
    """The collection itself: its refusals, the golden repository's numbers, its configuration, the oracle arguments and
    the partial-run rule (scenarios 11 to 14, 35 to 37, 38, 45, 47 to 49)."""

    def setUp(self):
        self.ws = Workspace()

    def tearDown(self):
        self.ws.close()

    def test_refuses_a_collection_without_tool_commit(self):
        result = self.ws.run(tool_commit=None)
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_refuses_a_tool_build_that_is_not_a_known_name(self):
        result = self.ws.run(tool_build="homemade")
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_golden_repository_accuracy_matches_the_golden_json(self):
        result = self.ws.collect()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        golden = load_json(os.path.join(COLLECT_FIXTURES, "golden-accuracy.json"))["accuracy"]
        self.assertEqual(golden, self.ws.run_result()["results"][0]["accuracy"])

    def test_an_unreadable_import_is_counted_per_repository_and_leaves_the_golden_accuracy_unchanged(self):
        self.assertEqual(0, self.ws.collect().returncode)
        result = self.ws.run_result()["results"][0]
        self.assertEqual(1, result["unreadableImportFindings"])
        self.assertEqual(load_json(os.path.join(COLLECT_FIXTURES, "golden-accuracy.json"))["accuracy"], result["accuracy"])

    def test_a_truncated_gen007_is_counted_per_repository_and_the_run_completes(self):
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["findings"].append({"id": "GEN007", "severity": "warning", "hint": "",
            "message": "4 properties are not defined, so they count as empty: Configuration, Platform, and 2 more."})
        self.ws.set_scenario(scenario)
        result = self.ws.collect()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(2, self.ws.run_result()["results"][0]["truncatedUndefinedProperties"])

    def test_a_pin_setting_stub_missing_imports_passes_the_flag_and_has_its_own_cache_entries(self):
        pins = load_json(self.ws.fixtures)
        pins[self.ws.name]["oracle"] = {"stubMissingImports": True}
        self.ws.set_pins(pins)
        self.assertEqual(0, self.ws.collect().returncode)
        flagged = self.ws.calls("oracle")
        self.assertEqual(2, len(flagged))
        for call in flagged:
            self.assertIn("--stub-missing-imports", call)
        pins[self.ws.name]["oracle"] = {"stubMissingImports": False}
        self.ws.set_pins(pins)
        os.remove(self.ws.data)
        self.assertEqual(0, self.ws.collect().returncode)
        unflagged = self.ws.calls("oracle")[len(flagged):]
        self.assertEqual(2, len(unflagged))
        for call in unflagged:
            self.assertNotIn("--stub-missing-imports", call)
        self.assertEqual(4, len(glob.glob(os.path.join(self.ws.cache, "oracle", "*.json"))))

    def test_an_unknown_oracle_setting_is_refused(self):
        for setting in ({"stubMissingImports": "yes"}, {"bogus": True}):
            with self.subTest(setting=setting):
                pins = load_json(self.ws.fixtures)
                pins[self.ws.name]["oracle"] = setting
                self.ws.set_pins(pins)
                result = self.ws.collect()
                self.assertEqual(2, result.returncode, result.stderr)

    def test_the_progress_lines_give_the_seconds_of_every_oracle_run_and_cache_hit(self):
        result = self.ws.collect()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertRegex(result.stderr, r"golden oracle Debug: [0-9]+\.[0-9] s \(run\)")
        self.assertRegex(result.stderr, r"golden oracle Release: [0-9]+\.[0-9] s \(run\)")
        os.remove(self.ws.data)
        again = self.ws.collect()
        self.assertEqual(0, again.returncode, again.stderr)
        self.assertRegex(again.stderr, r"golden oracle Debug: [0-9]+\.[0-9] s \(cache\)")

    def test_the_oracle_receives_exactly_the_documented_arguments(self):
        self.assertEqual(0, self.ws.collect().returncode)
        golden = load_json(os.path.join(COLLECT_FIXTURES, "golden-oracle-arguments.json"))
        actual = [[normalize_argument(value, self.ws) for value in call] for call in self.ws.calls("oracle")]
        self.assertEqual(golden, actual)
        for call in self.ws.calls("oracle"):
            for forbidden in ("--start", "--stub-missing-imports", "--keep-scratch"):
                self.assertNotIn(forbidden, call)

    def test_the_oracle_is_given_only_the_universe_projects_and_never_a_non_project_entry(self):
        # A solution entry that is not a project extension (a shared project here) is not passed to the oracle: the
        # oracle would evaluate it and fail on it, and the equality check of the closures would refuse the run.
        source = tempfile.mkdtemp(prefix="collect-test-src-", dir=os.environ.get("TMPDIR"))
        try:
            repo = os.path.join(source, "repo")
            shutil.copytree(GOLDEN_REPO, repo)
            shared = os.path.join(repo, "src", "Shared")
            os.makedirs(shared)
            with open(os.path.join(shared, "Shared.shproj"), "w", encoding="utf-8", newline="\n") as handle:
                handle.write("<Project Sdk=\"Microsoft.Build.CentralPackageVersions\" />\n")
            solution = os.path.join(repo, "Golden.slnx")
            with open(solution, encoding="utf-8") as handle:
                text = handle.read()
            with open(solution, "w", encoding="utf-8", newline="\n") as handle:
                handle.write(text.replace("</Solution>", "  <Project Path=\"src/Shared/Shared.shproj\" />\n</Solution>"))
            ws = Workspace(repo_source=repo)
            try:
                result = ws.collect()
                self.assertEqual(0, result.returncode, result.stderr)
                self.assertTrue(os.path.exists(ws.data))
                calls = ws.calls("oracle")
                self.assertEqual(2, len(calls))
                universe = ["legacy/Old.vbproj", "src/App/App.csproj", "src/Core/Core.csproj", "src/Lib/Lib.csproj",
                            "src/Other/Other.csproj", "src/Util/Util.csproj"]
                for call in calls:
                    self.assertNotIn("--solution", call)
                    self.assertEqual(universe, call[call.index("--projects") + 1:call.index("--json")])
                    self.assertFalse([value for value in call if value.endswith(".shproj")], call)
            finally:
                ws.close()
        finally:
            shutil.rmtree(source, ignore_errors=True)

    def test_the_slnfgen_configuration_matches_the_golden_file(self):
        self.assertEqual(0, self.ws.collect().returncode)
        config = load_json(os.path.join(self.ws.cache, "runs", self.ws.name, "slnfgen.json"))
        self.assertTrue(config.pop("solution").endswith("checkouts/golden/Golden.slnx"))
        self.assertEqual(load_json(os.path.join(COLLECT_FIXTURES, "golden-slnfgen-config.json")), {**config, "solution": "<solution>"})
        self.assertNotIn("Configuration", json.dumps(config))

    def test_the_run_records_the_tool_and_the_collector_facts_it_was_given(self):
        self.assertEqual(0, self.ws.collect().returncode)
        run = self.ws.run_result()
        self.assertEqual("0.2.0", run["tool"]["version"])
        self.assertEqual(TOOL_COMMIT, run["tool"]["commit"])
        self.assertEqual("release-download", run["tool"]["buildConfiguration"])
        self.assertEqual(64, len(run["tool"]["binarySha256"]))
        self.assertEqual(COLLECTED_ON, run["collectedOn"])
        self.assertEqual(["Debug", "Release"], run["oracle"]["configurations"])
        self.assertEqual("9.0.100", run["results"][0]["dotnetSdk"])
        self.assertEqual("absent", run["results"][0]["globalJson"])
        self.assertEqual(6, self.ws.data_json()["repositories"][0]["projectCount"])

    def test_a_partial_run_writes_nothing_and_exits_four(self):
        original = json.dumps({"schemaVersion": 2, "generatedBy": "scripts/collect-statistics.py", "repositories": [], "runs": []})
        self.setUp_data(original)
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["exit"] = 1
        scenario["repos"]["Golden.slnx"]["findings"] = [{"id": "GEN001", "severity": "error", "message": "boom", "hint": ""}]
        self.ws.set_scenario(scenario)
        before = read_bytes(self.ws.data)
        result = self.ws.collect()
        self.assertEqual(4, result.returncode, result.stderr)
        self.assertEqual(before, read_bytes(self.ws.data))

    def setUp_data(self, text):
        os.makedirs(os.path.dirname(self.ws.data), exist_ok=True)
        with open(self.ws.data, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(text)

    def test_exit_four_with_only_gen003_errors_is_accepted(self):
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["exit"] = 4
        scenario["repos"]["Golden.slnx"]["findings"].append({"id": "GEN003", "severity": "error", "message": "IIS Express", "hint": ""})
        self.ws.set_scenario(scenario)
        self.assertEqual(0, self.ws.collect().returncode)

    def test_exit_four_with_a_gen001_error_fails_the_repository(self):
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["exit"] = 4
        scenario["repos"]["Golden.slnx"]["findings"].append({"id": "GEN001", "severity": "error", "message": "x", "hint": ""})
        self.ws.set_scenario(scenario)
        self.assertEqual(4, self.ws.collect().returncode)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_a_start_whose_pattern_matches_no_project_stops_the_run(self):
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["findings"].append({"id": "SEL001", "severity": "warning", "message": "no match", "hint": ""})
        self.ws.set_scenario(scenario)
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_a_repository_below_eight_tenths_of_evaluated_projects_is_refused(self):
        scenario = self.ws.scenario()
        scenario["oracles"]["Debug"]["golden"]["warnings"] = [
            {"kind": "evaluation-failed", "message": "x", "project": project, "variant": "default"}
            for project in ("src/App/App.csproj", "src/Core/Core.csproj")]
        self.ws.set_scenario(scenario)
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertIn("0.667", result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_a_checkout_at_another_commit_than_the_pin_is_refused(self):
        self.ws.set_pins({self.ws.name: dict(load_json(self.ws.fixtures)[self.ws.name], commit=OTHER_COMMIT)})
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_an_untracked_file_in_a_checkout_is_refused(self):
        with open(os.path.join(self.ws.checkouts, self.ws.name, "stray.txt"), "w", encoding="utf-8") as handle:
            handle.write("x")
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_the_collection_writes_nothing_inside_a_checkout(self):
        checkout = os.path.join(self.ws.checkouts, self.ws.name)
        git_status = subprocess.run(["git", "-C", checkout, "status", "--porcelain"], capture_output=True, text=True).stdout
        before = listing(checkout)
        self.assertEqual(0, self.ws.collect().returncode)
        self.assertEqual(before, listing(checkout))
        self.assertEqual(git_status, subprocess.run(["git", "-C", checkout, "status", "--porcelain"], capture_output=True, text=True).stdout)

    def test_child_processes_receive_only_the_allowlisted_variables(self):
        secrets = {"GITHUB_TOKEN": "secret-one", "NUGET_API_KEY": "secret-two", "SSH_AUTH_SOCK": "/tmp/agent"}
        self.assertEqual(0, self.ws.collect(env=secrets).returncode)
        env_files = sorted(glob.glob(os.path.join(self.ws.fake, "env-*.json")))
        self.assertTrue(env_files)
        with open(env_files[0], encoding="utf-8") as handle:
            seen = json.load(handle)
        for name in secrets:
            self.assertNotIn(name, seen)
        for name in ("PATH", "HOME"):
            self.assertIn(name, seen)
        self.assertEqual("1", seen["DOTNET_CLI_TELEMETRY_OPTOUT"])
        self.assertEqual("1", seen["DOTNET_NOLOGO"])
        self.assertTrue(seen["TMPDIR"].startswith(self.ws.cache))

    def test_a_pin_that_sets_configuration_is_refused(self):
        pins = load_json(self.ws.fixtures)
        pins[self.ws.name]["properties"] = {"Configuration": "Release"}
        self.ws.set_pins(pins)
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertEqual([], self.ws.calls("oracle"))

    def test_a_tool_version_already_in_the_data_file_is_refused(self):
        first = self.ws.collect()
        self.assertEqual(0, first.returncode)
        before = read_bytes(self.ws.data)
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertEqual(before, read_bytes(self.ws.data))

    def test_a_cache_folder_inside_a_checkout_is_refused(self):
        result = self.ws.run("--cache-dir", os.path.join(self.ws.checkouts, self.ws.name, "cache"))
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(os.path.join(self.ws.checkouts, self.ws.name, "cache")))

    def test_a_missing_dotnet_is_an_environment_problem(self):
        result = self.ws.run("--dotnet", os.path.join(self.ws.root, "no-such-dotnet"))
        self.assertEqual(3, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_a_missing_cli_is_an_environment_problem(self):
        result = self.ws.run(cli="no-such-slnfgen.py")
        self.assertEqual(3, result.returncode, result.stderr)

    def test_a_clean_fake_run_leaves_the_data_file_as_the_only_write(self):
        before = listing(self.ws.root)
        self.assertEqual(0, self.ws.collect().returncode)
        after = listing(self.ws.root)
        added = [item for item in after if item not in before]
        self.assertTrue(any(path == os.path.join("data", "statistics.json") for path, _size in added), added)
        self.assertTrue(all(path.startswith(("data", "cache", "fake")) for path, _size in added), added)

    def test_the_collector_imports_only_the_standard_library(self):
        with open(COLLECTOR, encoding="utf-8") as handle:
            tree = ast.parse(handle.read())
        modules = set()
        for node in ast.walk(tree):
            if isinstance(node, ast.Import):
                modules.update(alias.name.split(".")[0] for alias in node.names)
            elif isinstance(node, ast.ImportFrom) and node.level == 0:
                modules.add(node.module.split(".")[0])
        self.assertTrue(modules <= set(sys.stdlib_module_names), sorted(modules - set(sys.stdlib_module_names)))


def sandbox_scenario():
    """The fake tool's answers for a repository whose solution is generated: two projects share the name Dup, so their
    start patterns must be paths, and the paths must not climb out of the solution folder."""
    closures = {project: {"closure": [project], "complete": True} for project in SANDBOX_PROJECTS}
    oracle = {"closures": closures, "edges": {}, "warnings": []}
    return {
        "version": "0.2.0",
        "sdk": "9.0.100",
        "repos": {"all-projects.slnx": {"exit": 0, "findings": [], "filters": {
            "src/Dup/Dup.csproj": ["src/Dup/Dup.csproj"],
            "tests/Dup/Dup.csproj": ["tests/Dup/Dup.csproj"],
            "Other": ["src/Other/Other.csproj"],
        }}},
        "oracles": {"Debug": {"sandbox": oracle}, "Release": {"sandbox": oracle}},
    }


class SandboxTests(unittest.TestCase):
    """A repository with generate cache runs the oracle and slnfgen on a sandbox copy of its checkout, inside the cache
    (lead decision 2): no start pattern climbs out of the solution folder, and the checkout is never written."""

    def setUp(self):
        self.ws = Workspace(scenario=sandbox_scenario(), name="sandbox", repo_source=SANDBOX_REPO, pins=None)
        pins = load_json(self.ws.fixtures)
        pins["sandbox"].update(solution="all-projects.slnx", generate="cache")
        self.ws.set_pins(pins)

    def tearDown(self):
        self.ws.close()

    def test_a_generated_solution_gives_start_patterns_without_dot_dot(self):
        self.assertEqual(0, self.ws.collect().returncode)
        config = load_json(os.path.join(self.ws.cache, "runs", "sandbox", "slnfgen.json"))
        patterns = [filter_entry["include"][0]["project"] for filter_entry in config["filters"]]
        self.assertEqual(["src/Dup/Dup.csproj", "Other", "tests/Dup/Dup.csproj"], patterns)
        self.assertFalse(any(".." in pattern for pattern in patterns))

    def test_the_oracle_and_the_cli_run_on_the_sandbox_and_never_on_the_checkout(self):
        self.assertEqual(0, self.ws.collect().returncode)
        calls = self.ws.calls("oracle")
        self.assertEqual(2, len(calls))
        for call in calls:
            repo = call[call.index("--repo") + 1]
            self.assertIn(os.sep + "sandbox" + os.sep, repo)
            self.assertNotIn(self.ws.checkouts, repo)
            self.assertEqual(SANDBOX_PROJECTS, call[call.index("--projects") + 1:call.index("--projects") + 4])
        config = load_json(os.path.join(self.ws.cache, "runs", "sandbox", "slnfgen.json"))
        self.assertTrue(config["solution"].replace("\\", "/").endswith("sandbox/all-projects.slnx"), config["solution"])

    def test_the_sandbox_is_a_copy_of_the_checkout_without_git(self):
        self.assertEqual(0, self.ws.collect().returncode)
        sandbox = os.path.join(self.ws.cache, "sandbox", "sandbox")
        self.assertFalse(os.path.exists(os.path.join(sandbox, ".git")))
        for project in SANDBOX_PROJECTS:
            self.assertTrue(os.path.isfile(os.path.join(sandbox, project)), project)
        self.assertTrue(os.path.isfile(os.path.join(sandbox, "all-projects.slnx")))

    def test_the_checkout_listing_and_status_are_unchanged_by_a_sandbox_run(self):
        checkout = os.path.join(self.ws.checkouts, "sandbox")
        before = listing(checkout)
        self.assertEqual(0, self.ws.collect().returncode)
        self.assertEqual(before, listing(checkout))
        self.assertEqual("", subprocess.run(["git", "-C", checkout, "status", "--porcelain"], capture_output=True, text=True).stdout)

    def test_the_sandbox_is_reused_while_the_commit_and_the_solution_are_unchanged(self):
        self.assertEqual(0, self.ws.collect().returncode)
        marker = os.path.join(self.ws.cache, "sandbox", "sandbox", "reuse-marker.txt")
        with open(marker, "w", encoding="utf-8") as handle:
            handle.write("kept")
        os.remove(self.ws.data)
        self.assertEqual(0, self.ws.collect().returncode)
        self.assertTrue(os.path.isfile(marker))

    def test_the_generated_solution_is_recorded_as_generated_with_its_project_count(self):
        self.assertEqual(0, self.ws.collect().returncode)
        data = self.ws.data_json()
        self.assertEqual("generated (make-solution.py)", data["repositories"][0]["solution"])
        self.assertEqual(3, data["repositories"][0]["projectCount"])


class CollectorTimingTests(unittest.TestCase):
    """The timing runs: fresh processes, two warm-ups and seven recorded runs per mode (scenarios 11 and 50)."""

    def setUp(self):
        self.ws = Workspace()
        pins = load_json(self.ws.fixtures)
        pins[self.ws.name]["purposes"] = ["corpus", "timing"]
        self.ws.set_pins(pins)

    def tearDown(self):
        self.ws.close()

    def test_timing_runs_three_modes_with_two_warm_ups_and_seven_recorded_runs(self):
        result = self.ws.collect(timing=True)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        generates = [call for call in self.ws.calls("slnfgen") if call[:1] == ["generate"]]
        self.assertEqual(1 + 3 * 9, len(generates))
        self.assertEqual(3 * 9, len([call for call in generates if "/timing/" in call[1]]))
        self.assertEqual(2 * 9, len([call for call in generates if "--parallel" in call]))
        timing = self.ws.run_result()["results"][0]["timing"]
        self.assertEqual(["single", "parallelAuto", "parallel4"], list(timing))
        for mode in timing.values():
            self.assertEqual(7, mode["runs"])
            self.assertEqual(7, len(mode["runsMs"]))
            self.assertLessEqual(mode["minMs"], mode["medianMs"])
            self.assertLessEqual(mode["medianMs"], mode["maxMs"])
            self.assertEqual(statistics.median(mode["runsMs"]), mode["medianMs"])
        self.assertIn("<cache>/timing/golden/slnfgen.json", timing["single"]["command"])

    def test_timing_configuration_matches_the_golden_file(self):
        self.assertEqual(0, self.ws.collect(timing=True).returncode)
        config = load_json(os.path.join(self.ws.cache, "timing", self.ws.name, "slnfgen.json"))
        self.assertTrue(config.pop("solution").endswith("checkouts/golden/Golden.slnx"))
        self.assertEqual(load_json(os.path.join(COLLECT_FIXTURES, "golden-timing-config.json")), {**config, "solution": "<solution>"})

    def test_a_timed_repository_without_the_timing_option_is_refused(self):
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))


class CacheTests(unittest.TestCase):
    """The oracle cache: keyed by the inputs, never inside a checkout, refreshed on demand (scenario 39)."""

    def setUp(self):
        self.ws = Workspace()

    def tearDown(self):
        self.ws.close()

    def test_a_second_run_with_the_same_key_does_not_run_the_oracle(self):
        self.assertEqual(0, self.ws.collect().returncode)
        first_calls = len(self.ws.calls("oracle"))
        self.assertEqual(2, first_calls)
        os.remove(self.ws.data)
        self.assertEqual(0, self.ws.collect().returncode)
        self.assertEqual(first_calls, len(self.ws.calls("oracle")))

    def test_refresh_oracle_runs_the_oracle_again_and_overwrites_the_entries(self):
        self.assertEqual(0, self.ws.collect().returncode)
        os.remove(self.ws.data)
        self.assertEqual(0, self.ws.collect("--refresh-oracle").returncode)
        self.assertEqual(4, len(self.ws.calls("oracle")))

    def test_the_cache_entry_holds_the_key_fields_and_the_oracle_output(self):
        self.assertEqual(0, self.ws.collect().returncode)
        entries = os.listdir(os.path.join(self.ws.cache, "oracle"))
        self.assertEqual(2, len(entries))
        entry = load_json(os.path.join(self.ws.cache, "oracle", entries[0]))
        self.assertEqual({"configuration", "commit", "oracleInput", "oracleSha256", "properties", "sdk", "universe"},
                         set(entry["key"]))
        self.assertIn("closures", entry["oracle"])

    def test_the_key_changes_with_each_input_and_not_otherwise(self):
        base = dict(commit=TOOL_COMMIT, universe=["a.csproj", "b.csproj"], properties={}, configuration="Debug",
                    oracle_sha256="ab" * 32, sdk="9.0.100", stub_missing_imports=False,
                    oracle_input=["--projects", "a.csproj", "b.csproj"])
        key = collect.oracle_key(**base)
        self.assertEqual(key, collect.oracle_key(**base))
        changes = {
            "commit": OTHER_COMMIT,
            "universe": ["a.csproj"],
            "properties": {"RepoRoot": "."},
            "configuration": "Release",
            "oracle_sha256": "cd" * 32,
            "sdk": "8.0.100",
            "stub_missing_imports": True,
            "oracle_input": ["--solution", "Golden.slnx"],
        }
        for field, value in changes.items():
            self.assertNotEqual(key, collect.oracle_key(**{**base, field: value}), field)

    def test_a_cache_folder_inside_the_repository_is_refused(self):
        result = self.ws.run("--cache-dir", os.path.join(REPO_ROOT, "docs", "cache-probe"))
        self.assertEqual(2, result.returncode, result.stderr)
        self.assertFalse(os.path.exists(os.path.join(REPO_ROOT, "docs", "cache-probe")))


class TruthTests(unittest.TestCase):
    """The truth is the union of the Debug and Release closures, and the sample rule picks the starts (scenario 40, and the
    sample rule of the spec)."""

    def test_a_project_in_only_one_configuration_is_in_the_truth(self):
        debug = {"src/A.csproj", "src/B.csproj"}
        release = {"src/A.csproj", "src/C.csproj"}
        self.assertEqual({"src/A.csproj", "src/B.csproj", "src/C.csproj"}, collect.truth_of(debug, release))

    def test_the_sample_rule_takes_every_project_below_ten(self):
        projects = ["src/d.csproj", "src/A.csproj", "src/c.csproj", "src/B.csproj"]
        self.assertEqual(["src/A.csproj", "src/B.csproj", "src/c.csproj", "src/d.csproj"], collect.sample_starts(projects))

    def test_the_sample_rule_takes_ten_starts_at_floor_i_times_n_over_ten(self):
        projects = ["p%02d.csproj" % index for index in range(25)]
        picked = collect.sample_starts(projects)
        self.assertEqual(10, len(picked))
        expected_indexes = [(i * 25) // 10 for i in range(10)]
        self.assertEqual([0, 2, 5, 7, 10, 12, 15, 17, 20, 22], expected_indexes)
        self.assertEqual([projects[index] for index in expected_indexes], picked)

    def test_the_sort_for_the_sample_ignores_case(self):
        projects = ["zeta.csproj", "Alpha.csproj", "beta.csproj"] + ["x%d.csproj" % i for i in range(8)]
        ordered = sorted(projects, key=lambda path: (path.lower(), path))
        self.assertEqual(ordered[0], "Alpha.csproj")
        self.assertEqual(ordered[:10][:3], ["Alpha.csproj", "beta.csproj", "x0.csproj"])
        self.assertEqual(ordered[0], collect.sample_starts(projects)[0])

    def test_a_repository_of_four_projects_has_four_samples(self):
        projects = ["a/A.csproj", "b/B.csproj", "c/C.csproj", "d/D.csproj"]
        self.assertEqual(4, len(collect.sample_starts(projects)))


def make_context(gen006=(), gen007=(), has_gen007=None, edges=None, universe=(), texts=None, unreadable=(), truncated=0):
    texts = texts or {}
    return collect.RunContext(
        universe=frozenset(universe),
        edges=edges or {"Debug": {}, "Release": {}},
        gen006_files=frozenset(gen006),
        gen007_props=frozenset(gen007),
        gen007_present=bool(gen007) if has_gen007 is None else has_gen007,
        read_text=lambda path: texts.get(path, ""),
        unreadable_imports=frozenset(unreadable),
        truncated_undefined=truncated,
    )


MISSING_IMPORT = ("Imported file '%s' could not be accessed: No such file or directory. "
                  "The references in that file are unknown, so a filter may lack a dependency.")
UNREADABLE_IMPORT = ("Imported file '%s' could not be read. "
                     "The references in that file are unknown, so a filter may lack a dependency.")


class ClassifyTests(unittest.TestCase):
    """Each category of the ground truth section, on small inputs (scenarios 41 and 46)."""

    UNIVERSE = ["src/A.csproj", "src/B.csproj", "src/C.csproj"]

    def test_an_incomplete_closure_makes_the_sample_invalid_with_null_counts(self):
        sample = collect.classify_sample(
            "src/A.csproj", {"src/A.csproj"}, {"src/A.csproj"}, False, True,
            {"src/A.csproj"}, make_context(universe=self.UNIVERSE))
        self.assertFalse(sample["valid"])
        self.assertIsNone(sample["truth"])
        self.assertIsNone(sample["complete"])

    def test_a_complete_filter_with_a_scope_extra_is_still_complete(self):
        sample = collect.classify_sample(
            "src/A.csproj", {"src/A.csproj"}, {"src/A.csproj"}, True, True,
            {"src/A.csproj", "ext/Ext.ilproj"}, make_context(universe=self.UNIVERSE))
        self.assertTrue(sample["valid"])
        self.assertEqual(1, sample["scopeExtra"])
        self.assertEqual(0, sample["extra"])
        self.assertTrue(sample["complete"])

    def test_an_error_extra_makes_the_filter_incomplete(self):
        sample = collect.classify_sample(
            "src/A.csproj", {"src/A.csproj"}, {"src/A.csproj"}, True, True,
            {"src/A.csproj", "src/B.csproj"}, make_context(universe=self.UNIVERSE))
        self.assertEqual(1, sample["extra"])
        self.assertFalse(sample["complete"])

    def test_a_platform_extra_needs_an_os_construct_and_the_file_name_in_a_gen006_file(self):
        text = "<Condition>$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform(x))</Condition><Ref Include=\"B.csproj\" />"
        with_construct = make_context(gen006=["src/A.csproj"], universe=self.UNIVERSE, texts={"src/A.csproj": text})
        without = make_context(gen006=["src/A.csproj"], universe=self.UNIVERSE, texts={"src/A.csproj": text.replace("IsOSPlatform", "Other")})
        self.assertTrue(collect.platform_extra("src/B.csproj", with_construct))
        self.assertFalse(collect.platform_extra("src/B.csproj", without))

    def test_the_file_name_match_ignores_case(self):
        text = "IsWindows and <Ref Include=\"b.CSPROJ\" />"
        context = make_context(gen006=["src/A.csproj"], universe=self.UNIVERSE, texts={"src/A.csproj": text})
        self.assertTrue(collect.platform_extra("src/B.csproj", context))

    def test_a_platform_extra_does_not_make_the_filter_incomplete(self):
        text = "IsOSPlatform B.csproj"
        context = make_context(gen006=["src/A.csproj"], universe=self.UNIVERSE, texts={"src/A.csproj": text})
        sample = collect.classify_sample(
            "src/A.csproj", {"src/A.csproj"}, {"src/A.csproj"}, True, True, {"src/A.csproj", "src/B.csproj"}, context)
        self.assertEqual(1, sample["platformExtra"])
        self.assertEqual(0, sample["extra"])
        self.assertTrue(sample["complete"])

    def test_a_miss_makes_the_filter_incomplete_and_counts_as_missed(self):
        sample = collect.classify_sample(
            "src/A.csproj", {"src/A.csproj", "src/B.csproj"}, {"src/A.csproj", "src/B.csproj"}, True, True,
            {"src/A.csproj"}, make_context(universe=self.UNIVERSE))
        self.assertEqual(2, sample["truth"])
        self.assertEqual(1, sample["found"])
        self.assertEqual(1, sample["missed"])
        self.assertFalse(sample["complete"])


class ExplainTests(unittest.TestCase):
    """The four golden cases of the explanation rules (scenario 42)."""

    def edges(self, *rows):
        table = {}
        for source, target, defined in rows:
            table.setdefault(source, []).append((target, defined))
        return {"Debug": table, "Release": {}}

    def test_an_unreadable_import_never_explains_a_miss_at_level_one_or_two(self):
        universe = ["src/A.csproj", "src/B.csproj"]  # the missing file has no text, so level 2 cannot read a property in it
        context = make_context(unreadable=["src/Missing.props"], gen007=["Configuration"], universe=universe,
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/Missing.props")))
        self.assertIsNone(collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_a_missing_import_is_read_as_empty_text(self):
        checkout = tempfile.mkdtemp(prefix="reader-test-")
        try:
            context = collect.build_context(["src/A.csproj"], {"edges": {}}, {"edges": {}},
                                            [{"id": "GEN006", "message": UNREADABLE_IMPORT % "src/Missing.props"}],
                                            solution_dir=checkout, checkout=checkout)
            self.assertEqual("", context.read_text("src/Missing.props"))
        finally:
            shutil.rmtree(checkout, ignore_errors=True)

    def test_a_miss_read_through_a_hidden_property_is_not_explained_at_level_two(self):
        context = make_context(gen007=["A"], truncated=1, universe=["src/A.csproj", "src/B.csproj"],
                               texts={"src/Lib.props": "$(A) and $(Hidden)"},
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/Lib.props")))
        self.assertIsNone(collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_a_miss_read_only_through_shown_properties_is_still_level_two_when_names_are_hidden(self):
        context = make_context(gen007=["A"], truncated=1, universe=["src/A.csproj", "src/B.csproj"],
                               texts={"src/Lib.props": "$(A)"},
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/Lib.props")))
        self.assertEqual(2, collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_hidden_undefined_properties_are_run_level_evidence(self):
        self.assertTrue(make_context(truncated=17).run_level_present)

    def test_the_context_keeps_the_shown_properties_and_the_hidden_count(self):
        findings = [{"id": "GEN007", "message": "27 properties are not defined, so they count as empty: A, B, and 25 more."}]
        context = collect.build_context(["src/A.csproj"], {"edges": {}}, {"edges": {}}, findings, solution_dir="/repo", checkout="/repo")
        self.assertEqual(frozenset({"A", "B"}), context.gen007_props)
        self.assertEqual(25, context.truncated_undefined)

    def test_an_unreadable_import_is_run_level_evidence_only(self):
        self.assertTrue(make_context(unreadable=["src/Missing.props"]).run_level_present)
        self.assertFalse(make_context().run_level_present)
        self.assertTrue(make_context(gen007=["Configuration"]).run_level_present)

    def test_an_unreadable_miss_counts_as_run_level_and_stays_unexplained(self):
        context = make_context(unreadable=["src/Missing.props"], universe=["src/A.csproj", "src/B.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/Missing.props")))
        sample = {"valid": True, "truth": 2, "found": 1, "missed": 1, "extra": 0, "platformExtra": 0, "scopeExtra": 0,
                  "complete": False, "explainedLevel1": 0, "explainedLevel2": 0, "unexplained": 1}
        accuracy = collect.aggregate([dict(sample, project="src/A.csproj")], context.run_level_present)
        self.assertEqual(1, accuracy["unexplainedMisses"])
        self.assertEqual(0, accuracy["explainedLevel1"] + accuracy["explainedLevel2"])
        self.assertEqual(1, accuracy["unexplainedRunLevelOnly"])

    def test_the_context_keeps_unreadable_imports_apart_from_level_one_files(self):
        findings = [{"id": "GEN006", "message": UNREADABLE_IMPORT % "src/Missing.props"},
                    {"id": "GEN006", "message": "In 'src/Lib.csproj' line 5: the condition could not be decided."}]
        context = collect.build_context(["src/A.csproj"], {"edges": {}}, {"edges": {}}, findings,
                                        solution_dir="/repo", checkout="/repo")
        self.assertEqual(frozenset({"src/Lib.csproj"}), context.gen006_files)
        self.assertEqual(frozenset({"src/Missing.props"}), context.unreadable_imports)
        self.assertTrue(context.run_level_present)

    def test_a_level_one_miss_is_named_by_a_gen006_finding(self):
        context = make_context(gen006=["Directory.Build.targets"], universe=["src/A.csproj", "src/B.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "Directory.Build.targets")))
        self.assertEqual(1, collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_a_level_two_miss_uses_a_gen007_property_that_the_defining_file_reads(self):
        context = make_context(gen007=["TargetFramework"], universe=["src/A.csproj", "src/B.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/A.csproj")),
                               texts={"src/A.csproj": "<Ref Include=\"$(TargetFramework)/x\" />"})
        self.assertEqual(2, collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_a_run_level_only_miss_is_unexplained_and_counted_as_run_level(self):
        context = make_context(gen007=["TargetFramework"], universe=["src/A.csproj", "src/B.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/A.csproj")),
                               texts={"src/A.csproj": "<Ref Include=\"plain\" />"})
        self.assertIsNone(collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))
        sample = collect.classify_sample("src/A.csproj", {"src/A.csproj", "src/B.csproj"}, {"src/A.csproj", "src/B.csproj"},
                                         True, True, {"src/A.csproj"}, context)
        self.assertEqual(1, sample["unexplained"])

    def test_a_miss_with_no_cause_is_unexplained(self):
        context = make_context(universe=["src/A.csproj", "src/B.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/A.csproj")),
                               texts={"src/A.csproj": "plain"})
        self.assertIsNone(collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj"}, context))

    def test_every_defining_file_must_be_explained(self):
        context = make_context(gen006=["src/A.csproj"], universe=["src/A.csproj", "src/B.csproj", "src/C.csproj"],
                               edges=self.edges(("src/A.csproj", "src/B.csproj", "src/A.csproj"),
                                                ("src/C.csproj", "src/B.csproj", "src/C.csproj")))
        self.assertIsNone(collect.explain_miss("src/B.csproj", {"src/A.csproj", "src/B.csproj", "src/C.csproj"}, context))


class ParseTests(unittest.TestCase):
    """The two GEN006 forms and the two GEN007 forms are read; any other wording is refused (scenario 43)."""

    def test_both_gen006_forms_name_their_file(self):
        self.assertEqual(("GEN006", "src/Lib/Lib.csproj"),
                         collect.parse_message("GEN006", "In 'src/Lib/Lib.csproj' line 5: the condition could not be decided."))
        self.assertEqual(("GEN006", "packages/Avalonia/A.targets"),
                         collect.parse_message("GEN006", "In 'packages/Avalonia/A.targets': 8 constructs could not be decided, the first at line 12: the condition."))

    def test_both_gen007_forms_name_their_properties(self):
        self.assertEqual(("GEN007", ["TargetFramework"]),
                         collect.parse_message("GEN007", "Property 'TargetFramework' is not defined, so it counts as empty (first used in 'a/b.csproj' (line 57))."))
        self.assertEqual(("GEN007", ["A", "B"]),
                         collect.parse_message("GEN007", "2 properties are not defined, so they count as empty: A, B"))

    def test_both_unreadable_import_wordings_are_read_with_the_file_as_written(self):
        path = "src/Cli/dotnet-aot/common/native/NativeAotSupported.props"
        self.assertEqual(("UNREADABLE", path), collect.parse_message("GEN006", MISSING_IMPORT % path))
        self.assertEqual(("UNREADABLE", "eng/build/Workers.props"),
                         collect.parse_message("GEN006", UNREADABLE_IMPORT % "eng/build/Workers.props"))

    def test_an_unrelated_import_wording_is_still_refused_and_named(self):
        for message in ("Imported file 'a.props' could not be accessed: Access denied. "
                        "The references in that file are unknown, so a filter may lack a dependency.",
                        "Imported file 'a.props' could not be read. The references are known.",
                        "Imported file 'a.props' was skipped. The references in that file are unknown, so a filter may lack a dependency."):
            with self.subTest(message=message):
                with self.assertRaises(collect.CollectorRefusal) as caught:
                    collect.parse_message("GEN006", message)
                self.assertIn(message, str(caught.exception))

    def test_a_changed_gen006_wording_is_refused(self):
        with self.assertRaises(collect.CollectorRefusal):
            collect.parse_message("GEN006", "In 'src/Lib/Lib.csproj' at line 5: a new wording.")

    def test_the_truncated_gen007_form_names_the_shown_properties_and_the_hidden_count(self):
        message = ("27 properties are not defined, so they count as empty: BuildArchitecture, DotNetBuild, DotNetBuildPass, "
                   "DotNetBuildSourceOnly, GenerateSdkBundleOnly, HostOS, IsPackable, MSBuildExtensionsPath32, MSBuildSDKsPath, "
                   "NativeAotSupported, and 17 more.")
        self.assertEqual(("GEN007_TRUNCATED", (["BuildArchitecture", "DotNetBuild", "DotNetBuildPass", "DotNetBuildSourceOnly",
                                                 "GenerateSdkBundleOnly", "HostOS", "IsPackable", "MSBuildExtensionsPath32",
                                                 "MSBuildSDKsPath", "NativeAotSupported"], 17)),
                         collect.parse_message("GEN007", message))

    def test_a_truncated_gen007_whose_counts_do_not_add_up_is_refused_and_named(self):
        message = "27 properties are not defined, so they count as empty: A, B, and 3 more."
        with self.assertRaises(collect.CollectorRefusal) as caught:
            collect.parse_message("GEN007", message)
        self.assertIn(message, str(caught.exception))

    def test_a_changed_gen007_wording_is_refused(self):
        with self.assertRaises(collect.CollectorRefusal):
            collect.parse_message("GEN007", "Property 'A' is missing, so it counts as zero.")

    def test_a_gen006_message_with_no_quoted_file_is_refused(self):
        with self.assertRaises(collect.CollectorRefusal):
            collect.parse_message("GEN006", "the condition could not be decided at line 5")


class PathTests(unittest.TestCase):
    """Paths from .slnf files and finding messages become repository-relative, from the solution folder (scenario 44)."""

    def setUp(self):
        self.root = tempfile.mkdtemp(prefix="collect-paths-", dir=os.environ.get("TMPDIR"))

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def test_a_solution_in_a_subfolder_gives_repository_paths(self):
        checkout = os.path.join(self.root, "repo")
        solution_dir = os.path.join(checkout, "Rx.NET", "Source")
        os.makedirs(solution_dir)
        with open(os.path.join(solution_dir, "System.Reactive.slnx"), "w", encoding="utf-8") as handle:
            handle.write('<Solution>\n  <Project Path="System.Reactive\\System.Reactive.csproj" />\n'
                         '  <Project Path="..\\Other\\Other.csproj" />\n  <Project Path="Ext.ilproj" />\n</Solution>\n')
        universe = collect.universe_of_solution(checkout, "Rx.NET/Source/System.Reactive.slnx")
        self.assertEqual(["Rx.NET/Other/Other.csproj", "Rx.NET/Source/System.Reactive/System.Reactive.csproj"], universe)
        self.assertEqual("Rx.NET/Source/System.Reactive/System.Reactive.csproj",
                         collect.repo_path("System.Reactive\\System.Reactive.csproj", solution_dir, checkout))
        self.assertEqual("Rx.NET/Source/Lib.csproj", collect.repo_path("Lib.csproj", solution_dir, checkout))

    def test_a_solution_at_the_sandbox_root_gives_repository_paths_without_dot_dot(self):
        sandbox = os.path.join(self.root, "cache", "sandbox", "repo")
        for project in ("src/A/A.csproj", "tests/B/B.csproj"):
            os.makedirs(os.path.dirname(os.path.join(sandbox, project)))
            with open(os.path.join(sandbox, project), "w", encoding="utf-8") as handle:
                handle.write("<Project />")
        output = os.path.join(sandbox, "all-projects.slnx")
        with open(output, "w", encoding="utf-8", newline="\n") as handle:
            handle.write('<Solution>\n  <Project Path="src/A/A.csproj" />\n  <Project Path="tests/B/B.csproj" />\n</Solution>\n')
        self.assertEqual(["src/A/A.csproj", "tests/B/B.csproj"], collect.universe_of_solution(sandbox, "all-projects.slnx"))
        self.assertEqual(["src/A/A.csproj", "tests/B/B.csproj"], collect.solution_project_paths(output))
        duplicates = ["src/A/A.csproj", "tests/A/A.csproj"]  # the same name twice: the pattern must be a path
        self.assertEqual("src/A/A.csproj", collect.pattern_of("src/A/A.csproj", duplicates, sandbox, sandbox).replace(os.sep, "/"))


class VerifyTests(unittest.TestCase):
    """--verify repeats the measurement and compares it (scenario 23)."""

    def setUp(self):
        self.ws = Workspace()
        self.assertEqual(0, self.ws.collect().returncode)
        self.stored = self.ws.data_json()
        self.stored_bytes = read_bytes(self.ws.data)

    def tearDown(self):
        self.ws.close()

    def test_verify_passes_on_the_same_measurement_and_writes_nothing(self):
        result = self.ws.run("--verify")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(self.stored_bytes, read_bytes(self.ws.data))

    def test_verify_reports_a_changed_count_and_exits_one(self):
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["filters"]["App"] = ["src/App/App.csproj", "src/Lib/Lib.csproj"]
        self.ws.set_scenario(scenario)
        result = self.ws.run("--verify")
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn("stored", result.stdout)
        self.assertIn("missedProjects", result.stdout)
        self.assertEqual(self.stored_bytes, read_bytes(self.ws.data))

    def test_verify_refuses_a_different_tool_version_with_exit_three(self):
        scenario = self.ws.scenario()
        scenario["version"] = "0.2.1"
        self.ws.set_scenario(scenario)
        self.assertEqual(3, self.ws.run("--verify").returncode)

    def test_verify_refuses_a_different_sdk_with_exit_three(self):
        scenario = self.ws.scenario()
        scenario["oracleSdk"] = "8.0.100"
        self.ws.set_scenario(scenario)
        self.assertEqual(3, self.ws.run("--verify").returncode)

    def test_verify_of_one_repository_that_is_not_in_the_corpus_is_a_usage_error(self):
        self.assertEqual(2, self.ws.run("--verify", "--repo", "nosuch").returncode)

    def test_verify_by_repository_checks_the_named_repository(self):
        result = self.ws.run("--verify", "--repo", self.ws.name)
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)


class VerifyCacheTests(unittest.TestCase):
    """--verify repeats the measurement with a fresh cache: the stored run's oracle entries are never read or written."""

    def setUp(self):
        self.ws = Workspace()
        self.assertEqual(0, self.ws.collect().returncode)

    def tearDown(self):
        self.ws.close()

    def test_verify_runs_the_oracle_again_and_leaves_the_stored_entries_untouched(self):
        entries = sorted(glob.glob(os.path.join(self.ws.cache, "oracle", "*.json")))
        self.assertEqual(2, len(entries))
        for path in entries:
            os.utime(path, (1, 1))  # an overwrite would give the file a new modification time
        before = {path: read_bytes(path) for path in entries}
        oracle_calls = len(self.ws.calls("oracle"))
        data_before = read_bytes(self.ws.data)
        result = self.ws.run("--verify")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(oracle_calls + 2, len(self.ws.calls("oracle")))
        self.assertEqual(before, {path: read_bytes(path) for path in entries})
        self.assertEqual([1, 1], [int(os.stat(path).st_mtime) for path in entries])
        self.assertEqual(sorted(entries), sorted(glob.glob(os.path.join(self.ws.cache, "oracle", "*.json"))))
        self.assertEqual(data_before, read_bytes(self.ws.data))

    def test_verify_writes_no_file_under_the_stored_cache(self):
        before = sorted(os.path.relpath(os.path.join(root, name), self.ws.cache)
                        for root, _dirs, names in os.walk(self.ws.cache) for name in names)
        result = self.ws.run("--verify")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        after = sorted(os.path.relpath(os.path.join(root, name), self.ws.cache)
                       for root, _dirs, names in os.walk(self.ws.cache) for name in names)
        self.assertEqual(before, after)


class SdkFallbackTests(unittest.TestCase):
    """A repository whose global.json pins an SDK that is not installed is measured like the oracle does it: with the
    SDK of a scratch copy whose global.json keeps only msbuild-sdks (the collector must not stop with exit 3)."""

    def setUp(self):
        self.ws = Workspace()
        self.checkout = os.path.join(self.ws.checkouts, self.ws.name)
        with open(os.path.join(self.checkout, "global.json"), "w", encoding="utf-8", newline="\n") as handle:
            handle.write('{"sdk": {"version": "99.0.100"}}\n')
        identity = ["-c", "user.name=Test", "-c", "user.email=test@example.invalid"]
        subprocess.run(["git", "-C", self.checkout] + ["add", "global.json"], check=True)
        subprocess.run(["git", "-C", self.checkout] + identity + ["commit", "-q", "-m", "pin a missing SDK"], check=True)
        head = subprocess.run(["git", "-C", self.checkout, "rev-parse", "HEAD"], capture_output=True, text=True,
                              check=True).stdout.strip()
        pins = load_json(self.ws.fixtures)
        pins[self.ws.name]["commit"] = head
        self.ws.set_pins(pins)

    def tearDown(self):
        self.ws.close()

    def test_a_missing_pinned_sdk_is_measured_with_the_scratch_copy_sdk(self):
        result = self.ws.collect()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual("9.0.100", self.ws.data_json()["runs"][-1]["results"][0]["dotnetSdk"])

    def test_the_checkout_stays_clean_and_the_probe_runs_outside_it(self):
        self.assertEqual(0, self.ws.collect().returncode)
        status = subprocess.run(["git", "-C", self.checkout, "status", "--porcelain"], capture_output=True, text=True).stdout
        self.assertEqual("", status)
        folders = [os.path.realpath(call[-1][len("in:"):]) for call in self.ws.calls_with_folder("dotnet")]
        checkout = os.path.realpath(self.checkout)
        self.assertIn(checkout, folders)  # the checkout is probed first
        self.assertTrue(any(not folder.startswith(checkout + os.sep) for folder in folders), folders)


class VerifyTimingRuleTests(unittest.TestCase):
    """The 25 percent rule of --verify, as a function: the boundary is inclusive."""

    def test_a_change_of_exactly_25_percent_passes_and_more_fails(self):
        self.assertTrue(collect.within_timing_tolerance(100.0, 125.0))
        self.assertTrue(collect.within_timing_tolerance(100.0, 75.0))
        self.assertFalse(collect.within_timing_tolerance(100.0, 126.0))
        self.assertFalse(collect.within_timing_tolerance(100.0, 74.0))


class VerifyTimingTests(unittest.TestCase):
    """The 25 percent rule of --verify on real timing. The fake sleeps 50 ms per run, so one collection is about 2.5 s and
    the whole group stays well under the 10 s budget. The beyond case edits the stored median instead of sleeping longer."""

    def setUp(self):
        self.ws = Workspace()
        pins = load_json(self.ws.fixtures)
        pins[self.ws.name]["purposes"] = ["corpus", "timing"]
        self.ws.set_pins(pins)
        scenario = self.ws.scenario()
        scenario["repos"]["Golden.slnx"]["delayMs"] = 50
        self.ws.set_scenario(scenario)

    def tearDown(self):
        self.ws.close()

    def test_verify_timing_within_twenty_five_percent_passes_and_beyond_fails(self):
        self.assertEqual(0, self.ws.collect(timing=True).returncode)
        self.assertEqual(0, self.ws.run("--verify").returncode)
        data = self.ws.data_json()
        for mode in data["runs"][-1]["results"][0]["timing"].values():
            mode["medianMs"] = mode["medianMs"] / 10.0
        with open(self.ws.data, "w", encoding="utf-8") as handle:
            json.dump(data, handle)
        self.assertEqual(1, self.ws.run("--verify").returncode)


class DocumentedOptionsTests(unittest.TestCase):
    """--help lists every option of the spec (task check)."""

    def test_help_lists_every_option(self):
        result = subprocess.run([sys.executable, COLLECTOR, "--help"], capture_output=True, text=True)
        self.assertEqual(0, result.returncode, result.stderr)
        for option in ("--cli", "--tool-commit", "--tool-build", "--fixtures", "--checkouts", "--data", "--cache-dir",
                       "--refresh-oracle", "--timing", "--verify", "--repo", "--help"):
            self.assertIn(option, result.stdout)


EVIDENCE_SCENARIO = os.path.join(FAKE_DIR, "golden-evidence-scenario.json")


def evidence_scenario():
    """The golden repository reported by a 0.3.0 fake whose GEN006, GEN007 and GEN010 findings carry `evidence`."""
    return load_json(EVIDENCE_SCENARIO)


def strip_evidence(scenario):
    for repo in scenario["repos"].values():
        for finding in repo.get("findings", []):
            finding.pop("evidence", None)
    return scenario


def finding_named(scenario, prefix):
    matches = [finding for finding in scenario["repos"]["Golden.slnx"]["findings"] if finding["message"].startswith(prefix)]
    assert len(matches) == 1, prefix
    return matches[0]


def unreadable_project(file_name):
    return {"kind": "unreadableProject", "file": file_name, "line": 0, "properties": [], "function": None,
            "dimension": None, "under": [], "sites": [], "projects": [], "projectCount": 0, "edges": [],
            "edgeCount": 0, "truncated": False}


class EvidenceRunTests(unittest.TestCase):
    """A report whose GEN006, GEN007 and GEN010 findings carry `evidence` is attributed by the evidence rule (accuracy-gaps
    scenario 5; benchmark-statistics third amendment, scenarios 54 to 59). The golden repository is the same in both modes;
    only the findings differ. The evidence variant gives: App's miss through a defining file (branch a); Lib's misses
    through a project of an undefined property (branch b); Other's miss with no evidence on its path (stays unexplained);
    Lib's platform extra under an undecided condition (explained); Other's extra Util with no evidence (unexplained)."""

    def setUp(self):
        self.ws = Workspace(scenario=evidence_scenario())

    def tearDown(self):
        self.ws.close()

    def collected(self, scenario=None):
        if scenario is not None:
            self.ws.set_scenario(scenario)
        result = self.ws.collect()
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        return self.ws.run_result()

    def rows(self, run):
        return {row["project"]: row for row in run["results"][0]["accuracy"]["samples"]}

    def test_an_evidence_report_is_recorded_in_evidence_mode(self):
        run = self.collected()
        self.assertEqual("evidence", run["attribution"])
        accuracy = run["results"][0]["accuracy"]
        self.assertIn("unexplainedExtras", accuracy)
        for row in accuracy["samples"]:
            if row["valid"]:
                self.assertIn("unexplainedExtra", row)

    def test_the_totals_of_the_evidence_run(self):
        accuracy = self.collected()["results"][0]["accuracy"]
        expected = {"missedProjects": 4, "explainedLevel1": 1, "explainedLevel2": 2, "unexplainedMisses": 1,
                    "unexplainedRunLevelOnly": 1, "extraProjects": 1, "platformExtraProjects": 1,
                    "scopeExtraProjects": 1, "unexplainedExtras": 1}
        self.assertEqual(expected, {key: accuracy[key] for key in expected})

    def test_branch_a_a_defining_file_named_by_evidence_explains_the_miss_at_level_one(self):
        row = self.rows(self.collected())["src/App/App.csproj"]
        self.assertEqual((1, 0, 0), (row["explainedLevel1"], row["explainedLevel2"], row["unexplained"]))

    def test_branch_b_a_source_listed_by_an_undefined_property_explains_the_misses_at_level_two(self):
        row = self.rows(self.collected())["src/Lib/Lib.csproj"]
        self.assertEqual((0, 2, 0), (row["explainedLevel1"], row["explainedLevel2"], row["unexplained"]))

    def test_branch_c_an_unreadable_project_on_the_path_explains_the_miss_at_level_one(self):
        scenario = evidence_scenario()
        finding_named(scenario, "In 'src/Lib/Lib.csproj'")["evidence"].append(unreadable_project("src/Other/Other.csproj"))
        row = self.rows(self.collected(scenario))["src/Other/Other.csproj"]
        self.assertEqual((1, 0, 0), (row["explainedLevel1"], row["explainedLevel2"], row["unexplained"]))

    def test_a_miss_with_no_evidence_on_its_path_stays_unexplained(self):
        row = self.rows(self.collected())["src/Other/Other.csproj"]
        self.assertEqual((0, 0, 1), (row["explainedLevel1"], row["explainedLevel2"], row["unexplained"]))

    def test_an_extra_kept_under_an_undecided_condition_is_explained(self):
        row = self.rows(self.collected())["src/Lib/Lib.csproj"]
        self.assertEqual((1, 0), (row["platformExtra"], row["unexplainedExtra"]))

    def test_an_extra_with_no_evidence_edge_into_it_stays_unexplained(self):
        row = self.rows(self.collected())["src/Other/Other.csproj"]
        self.assertEqual((1, 1), (row["extra"], row["unexplainedExtra"]))

    def test_a_message_run_has_no_evidence_fields_and_keeps_the_revision_three_levels(self):
        message = Workspace()
        self.addCleanup(message.close)
        self.assertEqual(0, message.collect().returncode)
        run = message.run_result()
        self.assertEqual("message", run["attribution"])
        accuracy = run["results"][0]["accuracy"]
        self.assertNotIn("unexplainedExtras", accuracy)
        self.assertEqual((2, 1, 1), (accuracy["explainedLevel1"], accuracy["explainedLevel2"], accuracy["unexplainedMisses"]))
        for row in accuracy["samples"]:
            self.assertNotIn("unexplainedExtra", row)

    def test_a_mixed_report_is_refused_with_exit_two_and_nothing_is_written(self):
        scenario = evidence_scenario()
        del finding_named(scenario, "Property 'TargetFramework'")["evidence"]
        self.ws.set_scenario(scenario)
        result = self.ws.collect()
        self.assertEqual(2, result.returncode, result.stdout + result.stderr)
        self.assertIn("mixed", result.stderr)
        self.assertIn("Property 'TargetFramework'", result.stderr)
        self.assertFalse(os.path.exists(self.ws.data))

    def test_the_evidence_run_verifies_and_writes_nothing(self):
        self.collected()
        stored = read_bytes(self.ws.data)
        result = self.ws.run("--verify")
        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertEqual(stored, read_bytes(self.ws.data))

    def test_verify_fails_when_the_findings_no_longer_carry_evidence(self):
        self.collected()
        self.ws.set_scenario(strip_evidence(evidence_scenario()))
        result = self.ws.run("--verify")
        self.assertEqual(1, result.returncode, result.stdout + result.stderr)
        self.assertIn("attribution", result.stdout)


def evidence_element(kind, file=None, sites=(), projects=(), edges=()):
    return {"kind": kind, "file": file, "line": 0, "properties": [], "function": None, "dimension": None,
            "sites": [{"file": name, "line": 1} for name in sites], "siteCount": len(sites), "projects": list(projects),
            "projectCount": len(projects), "edges": [{"from": a, "to": b} for a, b in edges],
            "edgeCount": len(edges), "truncated": False}


FIXTURE_MESSAGES = {
    "GEN006": "In 'src/Fixture.csproj' line 1: the condition could not be decided.",
    "GEN007": "Property 'Fixture' is not defined, so it counts as empty (first used in 'src/Fixture.csproj' (line 1)).",
}


def evidence_finding(*elements, finding_id="GEN006"):
    return {"id": finding_id, "severity": "warning", "message": FIXTURE_MESSAGES.get(finding_id, "fixture"), "hint": "",
            "evidence": list(elements)}


def oracle_output(edges, closures):
    """A fixture oracle output: edges maps a source to (target, definedBy) pairs; closures maps a project to its members."""
    return {"edges": {source: [{"to": target, "definedBy": defined} for target, defined in rows]
                      for source, rows in edges.items()},
            "closures": {name: {"closure": sorted(members), "complete": True} for name, members in closures.items()}}


A, B, C, X = "src/A.csproj", "src/B.csproj", "src/C.csproj", "src/X.csproj"
CHAIN_UNIVERSE = [A, B, C, X]
CHAIN = oracle_output(
    edges={A: [(B, A)], B: [(C, B)], X: [(C, X)]},
    closures={A: [A, B, C], B: [B, C], C: [C], X: [X, C]})
CHAIN_CLOSURE_OF_A = {"Debug": {A, B, C}, "Release": {A, B, C}}


def chain_context(findings, oracle=CHAIN):
    return collect.build_context(CHAIN_UNIVERSE, oracle, oracle, findings, solution_dir="/repo", checkout="/repo")


def explain_chain(findings, missed=C, filter_projects=(A,), oracle=CHAIN):
    return collect.explain_by_evidence(missed, CHAIN_CLOSURE_OF_A, set(filter_projects), chain_context(findings, oracle))


class EvidenceRuleTests(unittest.TestCase):
    """The evidence rule on small fixture reports and oracle outputs, one case per branch and per refusal of the rule
    (accuracy-gaps scenario 5)."""

    def test_branch_a_the_defining_file_of_an_evidence_element_explains_at_level_one(self):
        self.assertEqual(1, explain_chain([evidence_finding(evidence_element("undecidedCondition", file=A))]))

    def test_branch_a_compares_the_defining_file_and_not_the_source(self):
        self.assertIsNone(explain_chain([evidence_finding(evidence_element("undecidedCondition", file=B))]))

    def test_branch_b_a_source_in_the_projects_of_an_undefined_property_explains_at_level_two(self):
        finding = evidence_finding(evidence_element("undefinedProperty", projects=[A]), finding_id="GEN007")
        self.assertEqual(2, explain_chain([finding]))

    def test_branch_b_a_defining_file_in_the_sites_of_an_undefined_property_explains_at_level_two(self):
        finding = evidence_finding(evidence_element("undefinedProperty", sites=[A]), finding_id="GEN007")
        self.assertEqual(2, explain_chain([finding]))

    def test_branch_b_an_undefined_property_that_names_no_path_project_does_not_explain(self):
        finding = evidence_finding(evidence_element("undefinedProperty", projects=[X], sites=[X]), finding_id="GEN007")
        self.assertIsNone(explain_chain([finding]))

    def test_branch_c_an_unreadable_project_on_the_path_explains_at_level_one(self):
        oracle = oracle_output(edges={A: [(B, "shared.props")], B: [(C, "shared.props")]},
                               closures={A: [A, B, C], B: [B, C], C: [C]})
        finding = evidence_finding(evidence_element("unreadableProject", file=A), finding_id="GEN006")
        self.assertEqual(1, explain_chain([finding], oracle=oracle))

    def test_a_level_one_explanation_wins_over_a_level_two_one(self):
        findings = [evidence_finding(evidence_element("undefinedProperty", projects=[A]), finding_id="GEN007"),
                    evidence_finding(evidence_element("undecidedCondition", file=A))]
        self.assertEqual(1, explain_chain(findings))

    def test_the_explaining_edge_may_come_before_the_missed_project_on_the_path(self):
        self.assertEqual(1, explain_chain([evidence_finding(evidence_element("undecidedCondition", file=A))], missed=C))

    def test_an_edge_whose_source_is_outside_the_filter_does_not_explain(self):
        self.assertIsNone(explain_chain([evidence_finding(evidence_element("undecidedCondition", file=B))]))

    def test_an_edge_from_a_project_outside_the_start_closure_does_not_explain(self):
        self.assertIsNone(explain_chain([evidence_finding(evidence_element("undecidedCondition", file=X))],
                                        filter_projects=(A, X)))

    def test_an_extra_is_explained_by_an_edge_into_it_from_the_filter_under_an_undecided_construct(self):
        findings = [evidence_finding(evidence_element("undecidedCondition", file=A, edges=[(A, X)]))]
        context = chain_context(findings)
        self.assertTrue(collect.extra_explained_by_evidence(X, {A}, context))

    def test_each_extra_kind_of_the_rule_explains_an_extra(self):
        for kind in ("undecidedCondition", "unsupportedFunction", "unsupportedConstruct", "operatingSystemEdge"):
            context = chain_context([evidence_finding(evidence_element(kind, file=A, edges=[(A, X)]))])
            self.assertTrue(collect.extra_explained_by_evidence(X, {A}, context), kind)

    def test_other_kinds_do_not_explain_an_extra(self):
        for kind in ("unreadImport", "undefinedProperty", "unreadableProject", "wildcardLimit", "sdkNotRead"):
            context = chain_context([evidence_finding(evidence_element(kind, file=A, edges=[(A, X)]))])
            self.assertFalse(collect.extra_explained_by_evidence(X, {A}, context), kind)

    def test_an_extra_edge_from_outside_the_filter_does_not_explain_an_extra(self):
        context = chain_context([evidence_finding(evidence_element("undecidedCondition", file=B, edges=[(B, X)]))])
        self.assertFalse(collect.extra_explained_by_evidence(X, {A}, context))

    def test_a_miss_and_an_extra_are_classified_with_their_unexplained_counts(self):
        findings = [evidence_finding(evidence_element("undecidedCondition", file=A, edges=[(A, X)]))]
        sample = collect.classify_sample(A, CHAIN_CLOSURE_OF_A["Debug"], CHAIN_CLOSURE_OF_A["Release"], True, True,
                                         {A, X}, chain_context(findings), attribution=collect.ATTRIBUTION_EVIDENCE)
        # B and C are both missed through the edge A -> B, whose defining file A.csproj is named by evidence (branch a);
        # the extra X is explained by an undecided construct that keeps the edge A -> X.
        self.assertEqual((2, 0, 0, 0), (sample["explainedLevel1"], sample["explainedLevel2"], sample["unexplained"],
                                        sample["unexplainedExtra"]))

    def test_evidence_paths_are_repository_paths_from_the_solution_folder(self):
        root = tempfile.mkdtemp(prefix="evidence-paths-")
        try:
            solution_dir = os.path.join(root, "Sub")
            index = collect.evidence_of([evidence_finding(evidence_element("undecidedCondition", file="..\\A\\A.csproj"))],
                                        solution_dir, root)
            self.assertIn("A/A.csproj", index.files)
        finally:
            shutil.rmtree(root, ignore_errors=True)

    def test_the_truncation_marker_after_the_elements_is_not_a_fact(self):
        # The output ends a finding with {"kind": "truncated", "omitted": N} when elements were left out: it is not an
        # element, so it adds no file, project or site to the index, and the elements before it are read as usual.
        marker = {"kind": "truncated", "omitted": 5}
        root = tempfile.mkdtemp(prefix="marker-")
        try:
            index = collect.evidence_of([evidence_finding(evidence_element("undecidedCondition", file="src/A/A.csproj"), marker)],
                                        root, root)
            self.assertEqual({"src/A/A.csproj"}, index.files)
            self.assertEqual(set(), index.undefined_projects)
            self.assertEqual(set(), index.undefined_sites)
        finally:
            shutil.rmtree(root, ignore_errors=True)

    def test_a_report_with_no_such_finding_has_no_attribution(self):
        self.assertIsNone(collect.decide_attribution([("a", [{"id": "GEN002", "evidence": []}])]))

    def test_the_first_finding_with_the_key_decides_evidence_mode(self):
        reports = [("a", [{"id": "GEN002"}]), ("b", [evidence_finding(finding_id="GEN010")]), ("c", [evidence_finding()])]
        self.assertEqual(collect.ATTRIBUTION_EVIDENCE, collect.decide_attribution(reports))

    def test_a_report_without_the_key_is_message_mode(self):
        reports = [("a", [{"id": "GEN006", "message": "In 'A.csproj' line 1: x"}])]
        self.assertEqual(collect.ATTRIBUTION_MESSAGE, collect.decide_attribution(reports))

    def test_a_finding_without_the_key_after_evidence_findings_is_a_mixed_report(self):
        reports = [("a", [evidence_finding()]), ("b", [{"id": "GEN007", "message": "Property 'Q' is not defined"}])]
        with self.assertRaises(collect.CollectorRefusal) as refusal:
            collect.decide_attribution(reports)
        self.assertIn("mixed", str(refusal.exception))
        self.assertIn("GEN007", str(refusal.exception))

    def test_aggregate_adds_the_unexplained_extras_only_in_evidence_mode(self):
        sample = {"project": A, "valid": True, "truth": 1, "found": 1, "missed": 0, "extra": 1, "platformExtra": 0,
                  "scopeExtra": 0, "complete": False, "explainedLevel1": 0, "explainedLevel2": 0, "unexplained": 0}
        message = collect.aggregate([sample], False)
        self.assertNotIn("unexplainedExtras", message)
        evidence = collect.aggregate([dict(sample, unexplainedExtra=1)], False, collect.ATTRIBUTION_EVIDENCE)
        self.assertEqual(1, evidence["unexplainedExtras"])


if __name__ == "__main__":
    unittest.main(verbosity=2)
