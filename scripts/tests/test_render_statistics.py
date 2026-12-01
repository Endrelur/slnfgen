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
from xml.etree import ElementTree

TESTS_DIR = Path(__file__).resolve().parent
RENDERER = TESTS_DIR.parent / "render-statistics.py"
FIXTURES = TESTS_DIR / "fixtures"
SAMPLE = FIXTURES / "statistics-sample.json"
SAMPLE_PINS = FIXTURES / "fixtures-sample.json"
GOLDEN = FIXTURES / "golden"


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


def load_text(path):
    """Reads one text file as UTF-8, without changing its line endings."""
    with open(path, encoding="utf-8", newline="") as handle:
        return handle.read()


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


SVG_NS = "{http://www.w3.org/2000/svg}"


class SvgTests(unittest.TestCase):
    """Scenarios 4 and 5: both charts are well-formed SVG with a title and a description that state the numbers."""

    def setUp(self):
        self.renderer = load_renderer()
        self.sample = load_json(SAMPLE)
        self.timing = self.renderer.render_timing_svg(self.sample)
        self.accuracy = self.renderer.render_accuracy_svg(self.sample)

    def parse(self, svg_text):
        """Parses the SVG as XML. A document that is not well-formed fails here."""
        # The stdlib parser is safe here: the SVG was written by render-statistics.py from validated data, so it has no
        # external entities, and the stdlib-only rule rules out defusedxml.
        return ElementTree.fromstring(svg_text.encode("utf-8"))

    def text_of(self, element, tag):
        """Returns the text of the first child element with the given tag."""
        child = element.find(SVG_NS + tag)
        self.assertIsNotNone(child, f"no <{tag}> element")
        return child.text or ""

    def test_timing_svg_is_well_formed_with_title_and_desc_as_first_children(self):
        root = self.parse(self.timing)
        children = list(root)
        self.assertEqual(SVG_NS + "title", children[0].tag)
        self.assertEqual(SVG_NS + "desc", children[1].tag)
        self.assertTrue(children[0].text)

    def test_accuracy_svg_is_well_formed_with_title_and_desc_as_first_children(self):
        root = self.parse(self.accuracy)
        children = list(root)
        self.assertEqual(SVG_NS + "title", children[0].tag)
        self.assertEqual(SVG_NS + "desc", children[1].tag)
        self.assertTrue(children[0].text)

    def test_timing_desc_states_every_median_in_words(self):
        desc = self.text_of(self.parse(self.timing), "desc")
        for expected in ("sample-alpha", "812.4 milliseconds", "641.5 milliseconds",
                         "sample-beta", "1527.9 milliseconds", "1210.5 milliseconds"):
            self.assertIn(expected, desc)

    def test_accuracy_desc_states_every_share_and_method_in_words(self):
        desc = self.text_of(self.parse(self.accuracy), "desc")
        for expected in ("84.2 percent", "16 of 19", "MSBuild-evaluated",
                         "96.7 percent", "29 of 30", "static upper bound"):
            self.assertIn(expected, desc)

    def test_both_charts_have_a_fixed_viewbox(self):
        for svg_text in (self.timing, self.accuracy):
            self.assertEqual("0 0 800 480", self.parse(svg_text).get("viewBox"))

    def test_both_charts_start_with_an_explicit_opaque_background(self):
        for svg_text in (self.timing, self.accuracy):
            background = self.parse(svg_text).find(SVG_NS + "rect")
            self.assertEqual("0", background.get("x"))
            self.assertEqual("0", background.get("y"))
            self.assertEqual("800", background.get("width"))
            self.assertEqual("480", background.get("height"))
            self.assertEqual("#ffffff", background.get("fill"))

    def test_timing_chart_has_one_bar_and_one_value_label_per_median(self):
        root = self.parse(self.timing)
        bars = [rect for rect in root.iter(SVG_NS + "rect") if rect.get("class") == "bar"]
        self.assertEqual(4, len(bars), "two repositories times two modes")
        labels = {text.text for text in root.iter(SVG_NS + "text")}
        for expected in ("812.4", "641.5", "1527.9", "1210.5"):
            self.assertIn(expected, labels)

    def test_accuracy_chart_has_one_bar_and_one_value_label_per_repository(self):
        root = self.parse(self.accuracy)
        bars = [rect for rect in root.iter(SVG_NS + "rect") if rect.get("class") == "bar"]
        self.assertEqual(2, len(bars))
        labels = {text.text for text in root.iter(SVG_NS + "text")}
        self.assertIn("84.2%", labels)
        self.assertIn("96.7%", labels)

    def test_timing_svg_matches_the_golden_file(self):
        self.assertEqual(load_text(GOLDEN / "timing.svg"), self.timing)

    def test_accuracy_svg_matches_the_golden_file(self):
        self.assertEqual(load_text(GOLDEN / "accuracy.svg"), self.accuracy)

    def test_svg_is_lf_only_and_ends_with_one_newline(self):
        for svg_text in (self.timing, self.accuracy):
            self.assertNotIn("\r", svg_text)
            self.assertTrue(svg_text.endswith("\n"))
            self.assertFalse(svg_text.endswith("\n\n"))

    def test_rendering_twice_gives_identical_text(self):
        renderer = self.renderer
        self.assertEqual(self.timing, renderer.render_timing_svg(self.sample))
        self.assertEqual(self.accuracy, renderer.render_accuracy_svg(self.sample))


if __name__ == "__main__":
    unittest.main()
