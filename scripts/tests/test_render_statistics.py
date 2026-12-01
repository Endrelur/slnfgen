#!/usr/bin/env python3
"""Tests for scripts/render-statistics.py: the schema, the SVG charts, the marker blocks, --check and determinism.

scripts/tests/test-render-statistics.sh runs one class of this file per test, through run.sh. A class can also be run
alone, for example: python3 scripts/tests/test_render_statistics.py ValidationTests
The sample data is invented (scripts/tests/fixtures/statistics-sample.json). Nothing here reads docs/data.
"""
import copy
import hashlib
import importlib.util
import json
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TESTS_DIR = Path(__file__).resolve().parent
RENDERER = TESTS_DIR.parent / "render-statistics.py"
FIXTURES = TESTS_DIR / "fixtures"
SAMPLE = FIXTURES / "statistics-sample.json"
SAMPLE_PINS = FIXTURES / "fixtures-sample.json"


def load_renderer():
    """Loads render-statistics.py as a module, although its file name has a hyphen."""
    spec = importlib.util.spec_from_file_location("render_statistics", RENDERER)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def load_json(path):
    """Reads one JSON file as UTF-8."""
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def run_renderer(*args):
    """Runs the renderer as a separate process and returns (exit status, combined output)."""
    proc = subprocess.run(
        [sys.executable, str(RENDERER), *args],
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        check=False,
    )
    return proc.returncode, proc.stdout.decode("utf-8", "replace")


class ValidationTests(unittest.TestCase):
    """Scenarios 1 to 3: a data file that breaks the schema or a pin is refused with its JSON path."""

    def setUp(self):
        self.renderer = load_renderer()
        self.sample = load_json(SAMPLE)
        self.pins = load_json(SAMPLE_PINS)

    def problems_after(self, mutate):
        """Applies one change to a copy of the sample and returns the validator's problems."""
        data = copy.deepcopy(self.sample)
        mutate(data)
        return self.renderer.validate_statistics(data, self.pins)

    def assert_problem_at(self, problems, json_path):
        """Fails unless one problem starts with the given JSON path followed by a colon."""
        matching = [problem for problem in problems if problem.startswith(json_path + ":")]
        self.assertTrue(matching, f"no problem at {json_path}; problems were: {problems}")

    def test_sample_data_is_valid(self):
        self.assertEqual([], self.renderer.validate_statistics(self.sample, self.pins))

    def test_missing_required_field_is_refused_with_its_path(self):
        problems = self.problems_after(lambda d: d["tool"].pop("version"))
        self.assert_problem_at(problems, "$.tool.version")

    def test_missing_top_level_field_is_refused(self):
        problems = self.problems_after(lambda d: d.pop("machine"))
        self.assert_problem_at(problems, "$.machine")

    def test_negative_time_is_refused(self):
        def mutate(d):
            d["repositories"][0]["timing"]["single"]["medianMs"] = -1.0
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].timing.single.medianMs")

    def test_min_greater_than_median_is_refused(self):
        def mutate(d):
            d["repositories"][1]["timing"]["parallelAuto"]["minMs"] = 1300.0
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[1].timing.parallelAuto.minMs")

    def test_median_greater_than_max_is_refused(self):
        def mutate(d):
            d["repositories"][0]["timing"]["parallel4"]["maxMs"] = 600.0
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].timing.parallel4.maxMs")

    def test_commit_that_is_not_forty_hex_is_refused(self):
        def short(d):
            d["repositories"][0]["commit"] = "0123456789abcdef"
        def not_hex(d):
            d["repositories"][0]["commit"] = "g123456789abcdef0123456789abcdef01234567"
        self.assert_problem_at(self.problems_after(short), "$.repositories[0].commit")
        self.assert_problem_at(self.problems_after(not_hex), "$.repositories[0].commit")

    def test_unknown_schema_version_is_refused(self):
        problems = self.problems_after(lambda d: d.__setitem__("schemaVersion", 2))
        self.assert_problem_at(problems, "$.schemaVersion")

    def test_commit_that_differs_from_the_pin_is_refused(self):
        def mutate(d):
            d["repositories"][0]["commit"] = "1111111111111111111111111111111111111111"
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].commit")

    def test_repository_without_a_pin_is_refused(self):
        def mutate(d):
            d["repositories"][0]["name"] = "sample-gamma"
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].name")

    def test_missed_projects_above_ground_truth_is_refused(self):
        def mutate(d):
            accuracy = d["repositories"][0]["accuracy"]
            accuracy["missedProjects"] = accuracy["groundTruthProjects"] + 1
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].accuracy.missedProjects")

    def test_unknown_field_is_refused_so_that_a_typo_cannot_pass(self):
        problems = self.problems_after(lambda d: d["repositories"][0]["timing"].__setitem__("medianMS", 1.0))
        self.assert_problem_at(problems, "$.repositories[0].timing.medianMS")

    def test_runs_ms_must_have_one_value_per_run(self):
        def mutate(d):
            d["repositories"][0]["timing"]["single"]["runsMs"].pop()
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].timing.single.runsMs")

    def test_median_must_be_the_median_of_runs_ms(self):
        def mutate(d):
            d["repositories"][0]["timing"]["single"]["medianMs"] = 813.4
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].timing.single.medianMs")

    def test_sampled_projects_must_match_the_sample_list(self):
        def mutate(d):
            d["repositories"][0]["accuracy"]["sampledProjects"] = 7
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].accuracy.sampledProjects")

    def test_negative_count_is_refused(self):
        self.assert_problem_at(
            self.problems_after(lambda d: d["repositories"][1].__setitem__("projectCount", -1)),
            "$.repositories[1].projectCount",
        )

    def test_collected_on_must_be_a_real_date(self):
        problems = self.problems_after(lambda d: d.__setitem__("collectedOn", "2000-13-01"))
        self.assert_problem_at(problems, "$.collectedOn")

    def test_unknown_accuracy_method_is_refused(self):
        def mutate(d):
            d["repositories"][0]["accuracy"]["method"] = "guess"
        self.assert_problem_at(self.problems_after(mutate), "$.repositories[0].accuracy.method")

    def test_every_problem_is_reported_not_only_the_first(self):
        def mutate(d):
            d["tool"].pop("version")
            d["repositories"][1]["timing"]["single"]["medianMs"] = -2.0
        problems = self.problems_after(mutate)
        self.assert_problem_at(problems, "$.tool.version")
        self.assert_problem_at(problems, "$.repositories[1].timing.single.medianMs")

    def test_readme_line_is_allowed_and_says_the_numbers_are_invented(self):
        self.assertIn("INVENTED", self.sample["readme"])

    def test_cli_refuses_an_invalid_data_file_with_exit_2_and_the_path(self):
        with tempfile.TemporaryDirectory(prefix="render-stats-") as scratch_name:
            scratch = Path(scratch_name)
            bad = copy.deepcopy(self.sample)
            bad["repositories"][0]["timing"]["single"]["medianMs"] = -1.0
            bad_path = scratch / "bad.json"
            bad_path.write_text(json.dumps(bad), encoding="utf-8")
            status, output = run_renderer(
                "--data", str(bad_path),
                "--fixtures", str(SAMPLE_PINS),
                "--images", str(scratch / "img"),
                "--document", str(scratch / "doc.md"),
            )
            self.assertEqual(2, status, output)
            self.assertIn("$.repositories[0].timing.single.medianMs", output)
            self.assertFalse((scratch / "img").exists(), "a refused run must write nothing")


if __name__ == "__main__":
    unittest.main()
