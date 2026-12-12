#!/usr/bin/env python3
"""Tests for scripts/render-statistics.py at schema version 2: the validation refusals, the four SVG charts, the marker
blocks, --check, determinism, and a round trip from scripts/collect-statistics.py.

scripts/tests/test-render-statistics.sh runs one class of this file per test, through run.sh. A class can also be run alone:
    python3 scripts/tests/test_render_statistics.py ValidationTests
The sample data is invented (fixtures/statistics-two-runs.json and the bad/ folder). Nothing here reads docs/data.
The SVG files are parsed only after they were written by the renderer in this test run, from our own data.
"""
import ast
import copy
import importlib.util
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from xml.etree import ElementTree

TESTS_DIR = Path(__file__).resolve().parent
SCRIPTS_DIR = TESTS_DIR.parent
RENDERER = SCRIPTS_DIR / "render-statistics.py"
FIXTURES = TESTS_DIR / "fixtures"
TWO_RUNS = FIXTURES / "statistics-two-runs.json"
ONE_RUN = FIXTURES / "statistics-one-run.json"
PINS = FIXTURES / "fixtures-two-runs.json"
BAD = FIXTURES / "bad"
GOLDEN = FIXTURES / "golden"
BENCHMARKS_INPUT = FIXTURES / "benchmarks-sample-input.md"
README_INPUT = FIXTURES / "readme-sample-input.md"
CHARTS = ("timing.svg", "accuracy-recall.svg", "accuracy-unexplained.svg", "accuracy-complete.svg")
SVG = "{http://www.w3.org/2000/svg}"

# Each refusal case under fixtures/bad/ and the JSON path that its refusal must name.
BAD_CASES = {
    "01-schema-version-1": "schemaVersion",
    "02-missing-required-field": "repositories[0].url",
    "03-negative-time": "runs[1].results[0].timing.single.minMs",
    "04-min-greater-than-median": "runs[1].results[0].timing.single.minMs",
    "05-commit-not-forty-hex": "repositories[1].commit",
    "06-tool-version-not-dotted": "runs[1].tool.version",
    "07-latest-commit-differs-from-pin": "runs[1].results[0].commit",
    "08-runs-unsorted": "runs",
    "09-duplicate-version": "runs",
    "10-latest-run-misses-a-repository": "runs[1].results",
    "11-evaluated-share-below-0.8": "runs[1].results[0].evaluatedShare",
    "12-sample-truth-not-found-plus-missed": "runs[1].results[0].accuracy.samples[0].truth",
    "13-aggregate-not-sum-of-samples": "runs[1].results[0].accuracy.groundTruthProjects",
    "14-invalid-sample-with-a-count": "runs[1].results[0].accuracy.samples[2].truth",
    "15-valid-sample-with-null": "runs[1].results[0].accuracy.samples[0].found",
    "16-missed-above-ground-truth": "runs[1].results[0].accuracy.missedProjects",
    "17-timed-repository-without-timing": "runs[1].results[0].timing",
    "18-timing-on-untimed-repository": "runs[1].results[1].timing",
    "19-unknown-field": "runs[1].results[0].accuracy.typoField",
    "20-runsms-count-differs": "runs[1].results[0].timing.single.runsMs",
    "21-median-not-median-of-runs": "runs[1].results[0].timing.parallel4.medianMs",
    "22-fewer-than-seven-runs": "runs[1].results[0].timing.single.runs",
    "23-collected-on-not-a-date": "runs[1].collectedOn",
    "24-explained-do-not-sum-to-missed": "runs[1].results[0].accuracy.samples[0].unexplained",
    "25-attribution-not-known": "runs[1].attribution",
    "26-message-run-with-unexplained-extras": "runs[1].results[0].accuracy.unexplainedExtras",
    "27-evidence-run-without-unexplained-extras": "runs[1].results[0].accuracy.unexplainedExtras",
    "28-evidence-aggregate-not-sum-of-samples": "runs[1].results[0].accuracy.unexplainedExtras",
    "29-evidence-sample-extras-above-extra-count": "runs[1].results[0].accuracy.samples[0].unexplainedExtra",
    "30-message-sample-with-unexplained-extra": "runs[1].results[0].accuracy.samples[0].unexplainedExtra",
}


def load_renderer():
    spec = importlib.util.spec_from_file_location("render_statistics", RENDERER)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def load_json(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def load_text(path):
    with open(path, encoding="utf-8", newline="") as handle:
        return handle.read()


def run_renderer(*args):
    """Runs the renderer as its own process; returns (exit status, combined output)."""
    proc = subprocess.run([sys.executable, str(RENDERER), *args], stdout=subprocess.PIPE,
                          stderr=subprocess.STDOUT, check=False)
    return proc.returncode, proc.stdout.decode("utf-8", "replace")


class Sandbox:
    """A temporary folder with a copy of one data file, the pins and the documents, so that a render never writes into
    the repository."""

    def __init__(self, data=TWO_RUNS, pins=PINS, documents=(BENCHMARKS_INPUT,)):
        self.root = Path(tempfile.mkdtemp(prefix="render-test-", dir=os.environ.get("TMPDIR")))
        self.data = self.root / "statistics.json"
        self.pins = self.root / "fixtures.json"
        self.images = self.root / "img"
        self.documents = []
        shutil.copyfile(data, self.data)
        shutil.copyfile(pins, self.pins)
        for entry in documents:
            # a document is either a path, or a (path, name) pair; the name decides the blocks a document may hold
            source, name = entry if isinstance(entry, tuple) else (entry, entry.name)
            target = self.root / name
            shutil.copyfile(source, target)
            self.documents.append(target)

    def close(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def args(self, check=False):
        argv = ["--data", str(self.data), "--fixtures", str(self.pins), "--images", str(self.images)]
        for document in self.documents:
            argv += ["--document", str(document)]
        if check:
            argv.append("--check")
        return argv

    def render(self):
        return run_renderer(*self.args())

    def chart(self, name):
        return load_text(self.images / name)


def bars_of(svg_text):
    root = ElementTree.fromstring(svg_text)
    return [rect for rect in root.iter(SVG + "rect") if rect.get("class", "").startswith("bar")]


class ValidationTests(unittest.TestCase):
    """Scenarios 1 to 3, 27 to 30 and the schema-2 parts of 50: a data file that breaks the schema, a pin or an aggregate is
    refused with the JSON path of the problem."""

    def setUp(self):
        self.renderer = load_renderer()
        self.data = load_json(TWO_RUNS)
        self.pins = load_json(PINS)

    def problems_after(self, mutate):
        data = copy.deepcopy(self.data)
        mutate(data)
        return self.renderer.validate_statistics(data, self.pins)

    def test_an_evidence_run_with_its_extra_fields_is_valid(self):
        def make_evidence(data):
            run = data["runs"][-1]
            run["attribution"] = "evidence"
            for result in run["results"]:
                result["accuracy"]["unexplainedExtras"] = 0
                for sample in result["accuracy"]["samples"]:
                    sample["unexplainedExtra"] = 0 if sample["valid"] else None
        self.assertEqual([], self.problems_after(make_evidence))

    def test_an_absent_attribution_is_a_message_run_and_keeps_the_extras_out(self):
        self.assertNotIn("attribution", self.data["runs"][-1])
        self.assertEqual([], self.problems_after(lambda data: None))

    def assert_problem_at(self, problems, json_path):
        matching = [problem for problem in problems if problem.startswith(json_path + ":")]
        self.assertTrue(matching, f"no problem at {json_path}; problems were: {problems}")

    def test_the_sample_data_is_valid(self):
        self.assertEqual([], self.renderer.validate_statistics(self.data, self.pins))

    def test_the_one_run_sample_is_valid(self):
        self.assertEqual([], self.renderer.validate_statistics(load_json(ONE_RUN), self.pins))

    def test_every_bad_fixture_is_refused_at_the_path_it_names(self):
        for case, json_path in BAD_CASES.items():
            with self.subTest(case=case):
                problems = self.renderer.validate_statistics(load_json(BAD / (case + ".json")), self.pins)
                self.assertTrue(problems, f"{case} was accepted")
                self.assert_problem_at(problems, json_path)

    def test_there_is_one_bad_fixture_per_refusal_case(self):
        self.assertEqual(sorted(BAD_CASES), sorted(path.stem for path in BAD.glob("*.json")))

    def test_schema_1_is_refused_with_the_collector_message(self):
        problems = self.renderer.validate_statistics(load_json(BAD / "01-schema-version-1.json"), self.pins)
        self.assertTrue(any("collect-statistics.py" in problem for problem in problems), problems)

    def test_a_latest_commit_that_differs_from_the_pin_is_refused(self):
        def mutate(d):
            d["runs"][1]["results"][0]["commit"] = "0" * 40
        self.assert_problem_at(self.problems_after(mutate), "runs[1].results[0].commit")

    def test_an_earlier_run_may_hold_another_commit(self):
        self.assertEqual([], self.problems_after(lambda d: d["runs"][0]["results"][0].update(commit="1" * 40)))

    def test_evaluated_share_of_0_79_is_refused_and_0_80_is_accepted(self):
        def at(value):
            def mutate(d):
                d["runs"][1]["results"][0]["evaluatedShare"] = value
            return mutate
        self.assert_problem_at(self.problems_after(at(0.79)), "runs[1].results[0].evaluatedShare")
        self.assertEqual([], self.problems_after(at(0.80)))

    def test_missed_projects_above_ground_truth_is_refused(self):
        def mutate(d):
            accuracy = d["runs"][1]["results"][0]["accuracy"]
            accuracy["missedProjects"] = accuracy["groundTruthProjects"] + 1
        self.assert_problem_at(self.problems_after(mutate), "runs[1].results[0].accuracy.missedProjects")

    def test_every_problem_is_reported_not_only_the_first(self):
        def mutate(d):
            d["runs"][1]["results"][0]["accuracy"]["samples"][0].update(truth=5)
            d["runs"][1]["results"][1]["evaluatedShare"] = 0.5
        self.assertGreaterEqual(len(self.problems_after(mutate)), 2)

    def test_the_problem_text_gives_the_json_path_first(self):
        problems = self.problems_after(lambda d: d["runs"][1]["results"][1].update(evaluatedShare=0.5))
        self.assertTrue(any(p.startswith("runs[1].results[1].evaluatedShare:") for p in problems), problems)

    def test_cli_refuses_an_invalid_data_file_with_exit_2_and_the_path(self):
        sandbox = Sandbox(data=BAD / "11-evaluated-share-below-0.8.json")
        try:
            status, output = sandbox.render()
            self.assertEqual(2, status, output)
            self.assertIn("runs[1].results[0].evaluatedShare", output)
            self.assertFalse(sandbox.images.exists())
        finally:
            sandbox.close()


class SvgTests(unittest.TestCase):
    """Scenarios 4, 5, 31 and 32: four charts, their structure, their series, their sort orders and their golden files."""

    @classmethod
    def setUpClass(cls):
        cls.two = Sandbox()
        cls.one = Sandbox(data=ONE_RUN)
        if cls.two.render()[0] != 0 or cls.one.render()[0] != 0:
            raise AssertionError("the renderer refused the invented fixtures")

    @classmethod
    def tearDownClass(cls):
        cls.two.close()
        cls.one.close()

    def test_every_chart_is_well_formed_xml_with_title_then_desc_first(self):
        for name in CHARTS:
            with self.subTest(chart=name):
                root = ElementTree.fromstring(self.two.chart(name))
                self.assertEqual(["title", "desc"], [child.tag.split("}")[-1] for child in list(root)[:2]])

    def test_every_chart_has_a_fixed_viewbox_and_an_opaque_background(self):
        for name in CHARTS:
            with self.subTest(chart=name):
                root = ElementTree.fromstring(self.two.chart(name))
                self.assertTrue(root.get("viewBox"))
                self.assertEqual("#ffffff", root.find(SVG + "rect").get("fill"))

    def test_the_desc_states_every_value_of_every_chart_in_words(self):
        expectations = {
            "timing.svg": ["alpha", "812.4", "351.2", "900.0", "420.0"],
            "accuracy-recall.svg": ["alpha", "88.9", "beta", "86.7", "gamma", "86.7", "0.1.0", "75.0"],
            "accuracy-unexplained.svg": ["beta", "gamma", "alpha", "0.1.0"],
            "accuracy-complete.svg": ["alpha", "50.0", "beta", "33.3", "gamma", "0.0"],
        }
        for name, words in expectations.items():
            desc = ElementTree.fromstring(self.two.chart(name)).find(SVG + "desc").text
            for word in words:
                self.assertIn(word, desc, f"{name} desc lacks {word}")

    def test_the_timing_chart_has_vertical_bars_one_per_mode_and_run(self):
        bars = bars_of(self.two.chart("timing.svg"))
        self.assertEqual(4, len(bars))
        for bar in bars:
            self.assertGreater(float(bar.get("height")), float(bar.get("width")))

    def test_the_accuracy_charts_have_horizontal_bars_one_per_repository_and_run(self):
        bars = bars_of(self.two.chart("accuracy-recall.svg"))
        self.assertEqual(6, len(bars))
        for bar in bars:
            self.assertGreater(float(bar.get("width")), float(bar.get("height")))

    def test_the_two_run_charts_show_the_previous_version_and_the_one_run_charts_do_not(self):
        for name in CHARTS:
            with self.subTest(chart=name):
                self.assertIn("0.1.0", self.two.chart(name))
                self.assertNotIn("0.1.0", self.one.chart(name))

    def test_a_repository_whose_commit_changed_is_labelled_pin_changed(self):
        for name in ("timing.svg", "accuracy-recall.svg", "accuracy-unexplained.svg", "accuracy-complete.svg"):
            self.assertIn("alpha (pin changed)", self.two.chart(name), name)
            self.assertNotIn("pin changed", self.one.chart(name), name)

    def test_one_run_charts_have_one_series(self):
        self.assertEqual(2, len(bars_of(self.one.chart("timing.svg"))))
        self.assertEqual(3, len(bars_of(self.one.chart("accuracy-recall.svg"))))

    def test_recall_rows_are_sorted_by_recall_then_name(self):
        self.assertEqual(["alpha", "beta", "gamma"], self.row_order("accuracy-recall.svg"))

    def test_unexplained_rows_are_sorted_by_count_then_name(self):
        self.assertEqual(["beta", "gamma", "alpha"], self.row_order("accuracy-unexplained.svg"))

    def test_complete_rows_are_sorted_by_share_then_name(self):
        self.assertEqual(["alpha", "beta", "gamma"], self.row_order("accuracy-complete.svg"))

    def row_order(self, name):
        root = ElementTree.fromstring(self.two.chart(name))
        labels = [text.text for text in root.iter(SVG + "text") if text.get("class") == "row-label"]
        return [label.split(" ")[0] for label in labels]

    def test_every_chart_matches_its_golden_file(self):
        for name in CHARTS:
            with self.subTest(chart=name, runs="two"):
                self.assertEqual(load_text(GOLDEN / ("two-runs-" + name)), self.two.chart(name))
            with self.subTest(chart=name, runs="one"):
                self.assertEqual(load_text(GOLDEN / ("one-run-" + name)), self.one.chart(name))

    def test_charts_are_lf_only_and_end_with_one_newline(self):
        for name in CHARTS:
            text = self.two.chart(name)
            self.assertNotIn("\r", text)
            self.assertTrue(text.endswith("</svg>\n") and not text.endswith("\n\n"))


class MarkerTests(unittest.TestCase):
    """Scenarios 6, 7, 16, 26, 33 and 51: the marker blocks, the caption of every table, and the README contents."""

    def test_the_benchmarks_document_matches_its_golden_file(self):
        sandbox = Sandbox(documents=[BENCHMARKS_INPUT])
        try:
            self.assertEqual(0, sandbox.render()[0])
            self.assertEqual(load_text(GOLDEN / "benchmarks-sample.md"), load_text(sandbox.documents[0]))
        finally:
            sandbox.close()

    def test_the_readme_holds_exactly_one_chart_and_one_table_and_matches_its_golden_file(self):
        sandbox = Sandbox(documents=[(README_INPUT, "README.md")])
        try:
            self.assertEqual(0, sandbox.render()[0])
            text = load_text(sandbox.documents[0])
            self.assertEqual(1, text.count("<!-- statistics:begin readme-chart -->"))
            self.assertEqual(1, text.count("<!-- statistics:begin readme-table -->"))
            self.assertEqual(load_text(GOLDEN / "README.md"), text)
        finally:
            sandbox.close()

    def test_the_readme_alt_text_names_the_highest_and_lowest_recall_and_the_unexplained_count(self):
        text = load_text(GOLDEN / "README.md")
        self.assertIn("highest recall alpha 88.9%", text)
        self.assertIn("lowest recall gamma 86.7%", text)
        self.assertIn("2 unexplained misses", text)

    def test_every_table_block_has_a_caption_that_names_a_data_field(self):
        text = load_text(GOLDEN / "benchmarks-sample.md")
        for block in ("timing-table", "accuracy-table", "headline-table", "corpus-table"):
            body = text.split(f"<!-- statistics:begin {block} -->")[1].split(f"<!-- statistics:end {block} -->")[0]
            caption = body.strip().split("\n")[0]
            self.assertRegex(caption, r"`[A-Za-z][A-Za-z.\[\]0-9-]*`", f"{block}: {caption}")

    def test_the_timing_table_repeats_every_median_of_the_chart(self):
        text = load_text(GOLDEN / "benchmarks-sample.md")
        for value in ("812.4", "351.2", "330.0", "900.0", "420.0", "380.0"):  # both runs, every mode
            self.assertIn(value, text)

    def test_the_corpus_table_has_one_row_per_repository(self):
        text = load_text(GOLDEN / "benchmarks-sample.md")
        body = text.split("<!-- statistics:begin corpus-table -->")[1].split("<!-- statistics:end corpus-table -->")[0]
        for name in ("alpha", "beta", "gamma"):
            self.assertIn(f"| {name} |", body)

    def test_a_begin_without_an_end_is_refused_and_nothing_is_written(self):
        self.assert_refused("<!-- statistics:begin timing-chart -->\nx\n", "has no end marker")

    def test_an_end_without_a_begin_is_refused(self):
        self.assert_refused("<!-- statistics:end timing-chart -->\n", "does not close an open block")

    def test_a_duplicated_pair_is_refused(self):
        pair = "<!-- statistics:begin timing-chart -->\n<!-- statistics:end timing-chart -->\n"
        self.assert_refused(pair + pair, "duplicate block")

    def test_an_unbalanced_nested_pair_is_refused(self):
        self.assert_refused("<!-- statistics:begin timing-chart -->\n<!-- statistics:begin timing-table -->\n"
                            "<!-- statistics:end timing-table -->\n<!-- statistics:end timing-chart -->\n", "is still open")

    def test_an_unknown_block_name_is_refused(self):
        self.assert_refused("<!-- statistics:begin nosuch -->\n<!-- statistics:end nosuch -->\n", "unknown statistics block")

    def test_a_document_without_any_pair_is_refused(self):
        self.assert_refused("# No blocks here\n", "has no statistics block", text_only=True)

    def test_a_readme_with_a_benchmark_block_is_refused(self):
        self.assert_refused("<!-- statistics:begin timing-chart -->\n<!-- statistics:end timing-chart -->\n",
                            "not allowed in README.md", name="README.md")

    def test_a_refused_document_leaves_the_svg_files_unwritten(self):
        sandbox = Sandbox()
        try:
            bad_document = sandbox.root / "benchmarks.md"
            bad_document.write_text("<!-- statistics:begin timing-chart -->\n", encoding="utf-8")
            sandbox.documents = [bad_document]
            status, _output = sandbox.render()
            self.assertEqual(2, status)
            self.assertFalse(sandbox.images.exists())
        finally:
            sandbox.close()

    def assert_refused(self, text, message, name="benchmarks.md", text_only=False):
        sandbox = Sandbox()
        try:
            document = sandbox.root / name
            body = text if text_only else "text outside\n" + text + "after\n"
            document.write_text(body, encoding="utf-8")
            sandbox.documents = [document]
            status, output = sandbox.render()
            self.assertEqual(2, status, output)
            self.assertIn(message, output)
            self.assertEqual(body, load_text(document))
        finally:
            sandbox.close()


class CheckTests(unittest.TestCase):
    """Scenario 9: --check writes nothing, names each file that differs, and exits 1 when one does."""

    def setUp(self):
        self.sandbox = Sandbox(documents=[BENCHMARKS_INPUT])
        self.assertEqual(0, self.sandbox.render()[0])

    def tearDown(self):
        self.sandbox.close()

    def test_check_exits_0_when_every_generated_file_matches(self):
        status, output = run_renderer(*self.sandbox.args(check=True))
        self.assertEqual(0, status, output)

    def test_check_names_a_chart_that_differs_and_writes_nothing(self):
        chart = self.sandbox.images / "timing.svg"
        chart.write_text(chart.read_text(encoding="utf-8") + "\n", encoding="utf-8")
        before = chart.read_bytes()
        status, output = run_renderer(*self.sandbox.args(check=True))
        self.assertEqual(1, status, output)
        self.assertIn("differs: ", output)
        self.assertIn("timing.svg", output)
        self.assertEqual(before, chart.read_bytes())

    def test_check_names_a_document_whose_table_is_stale(self):
        document = self.sandbox.documents[0]
        document.write_text(document.read_text(encoding="utf-8").replace("812.4", "1.0"), encoding="utf-8")
        status, output = run_renderer(*self.sandbox.args(check=True))
        self.assertEqual(1, status, output)
        self.assertIn(document.name, output)

    def test_check_without_a_data_file_says_so_and_exits_0_when_no_chart_exists(self):
        sandbox = Sandbox(documents=[])
        try:
            sandbox.data.unlink()
            status, output = run_renderer(*sandbox.args(check=True))
            self.assertEqual(0, status, output)
            self.assertIn("does not exist yet", output)
        finally:
            sandbox.close()


class DeterminismTests(unittest.TestCase):
    """Scenarios 8 and 10: the same data gives identical bytes; both scripts use the standard library only."""

    def test_rendering_twice_gives_identical_bytes(self):
        first = Sandbox(documents=[BENCHMARKS_INPUT, (README_INPUT, "README.md")])
        second = Sandbox(documents=[BENCHMARKS_INPUT, (README_INPUT, "README.md")])
        try:
            self.assertEqual(0, first.render()[0])
            self.assertEqual(0, second.render()[0])
            for name in CHARTS:
                self.assertEqual((first.images / name).read_bytes(), (second.images / name).read_bytes())
            for a, b in zip(first.documents, second.documents):
                self.assertEqual(a.read_bytes(), b.read_bytes())
        finally:
            first.close()
            second.close()

    def test_no_carriage_return_is_written(self):
        sandbox = Sandbox(documents=[BENCHMARKS_INPUT])
        try:
            sandbox.render()
            for path in list(sandbox.images.iterdir()) + sandbox.documents:
                self.assertNotIn(b"\r", path.read_bytes(), path.name)
        finally:
            sandbox.close()

    def test_both_scripts_import_only_the_standard_library(self):
        for script in (RENDERER, SCRIPTS_DIR / "collect-statistics.py"):
            tree = ast.parse(script.read_text(encoding="utf-8"))
            modules = set()
            for node in ast.walk(tree):
                if isinstance(node, ast.Import):
                    modules.update(alias.name.split(".")[0] for alias in node.names)
                elif isinstance(node, ast.ImportFrom) and node.level == 0:
                    modules.add(node.module.split(".")[0])
            extra = sorted(modules - set(sys.stdlib_module_names))
            self.assertEqual([], extra, f"{script.name} imports outside the standard library")


class RoundTripTests(unittest.TestCase):
    """The collector's golden-repository output (run with the fakes) validates, renders, and passes --check."""

    def test_the_collector_golden_run_renders_and_checks(self):
        sys.path.insert(0, str(TESTS_DIR))
        try:
            from test_collect_statistics import Workspace
        finally:
            sys.path.pop(0)
        workspace = Workspace()
        root = Path(workspace.root)
        document = root / "benchmarks.md"
        shutil.copyfile(BENCHMARKS_INPUT, document)
        images = root / "img"
        try:
            self.assertEqual(0, workspace.collect().returncode)
            common = ["--data", str(workspace.data), "--fixtures", str(workspace.fixtures),
                      "--images", str(images), "--document", str(document)]
            status, output = run_renderer(*common)
            self.assertEqual(0, status, output)
            status, output = run_renderer("--check", *common)
            self.assertEqual(0, status, output)
        finally:
            workspace.close()

    def test_the_evidence_run_of_the_collector_renders_and_checks(self):
        sys.path.insert(0, str(TESTS_DIR))
        try:
            from test_collect_statistics import Workspace, evidence_scenario
        finally:
            sys.path.pop(0)
        workspace = Workspace(scenario=evidence_scenario())
        root = Path(workspace.root)
        document = root / "benchmarks.md"
        shutil.copyfile(BENCHMARKS_INPUT, document)
        images = root / "img"
        try:
            self.assertEqual(0, workspace.collect().returncode)
            self.assertEqual("evidence", workspace.run_result()["attribution"])
            common = ["--data", str(workspace.data), "--fixtures", str(workspace.fixtures),
                      "--images", str(images), "--document", str(document)]
            status, output = run_renderer(*common)
            self.assertEqual(0, status, output)
            status, output = run_renderer("--check", *common)
            self.assertEqual(0, status, output)
        finally:
            workspace.close()


if __name__ == "__main__":
    unittest.main(verbosity=2)
