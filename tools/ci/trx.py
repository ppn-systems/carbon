#!/usr/bin/env python3
"""Fail unless every suite of a job ran tests and passed them.

    python3 -I tools/ci/trx.py check <name>=<results_dir>=<step_outcome>...
    python3 -I tools/ci/trx.py self-test

The outcome of the step that ran the suite names a suite whose process died: a solution with one project that
left no .trx looks green from the others.

Each failing suite gets an error annotation and a summary line that name it, so nobody opens five logs.
"""

import contextlib
import glob
import io
import os
import sys
import tempfile
import xml.etree.ElementTree as ET

TRX = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
NAMED = 10


def files(results_dir):
    return glob.glob(os.path.join(results_dir, "**", "*.trx"), recursive=True)


def rows(root):
    """The (test name, outcome) of every result of one .trx."""
    return [(result.get("testName", ""), result.get("outcome")) for result in root.iterfind(".//t:UnitTestResult", TRX)]


def timed_rows(path):
    """The (class, seconds) of every result of one .trx: a result names its test by id, its definition the class."""
    root = ET.parse(path).getroot()
    classes = {test.get("id"): test.find("t:TestMethod", TRX).get("className")
               for test in root.iterfind(".//t:UnitTest", TRX)}
    found = []
    for result in root.iterfind(".//t:UnitTestResult", TRX):
        hours, minutes, seconds = result.get("duration", "0:0:0").split(":")
        found.append((classes[result.get("testId")], int(hours) * 3600 + int(minutes) * 60 + float(seconds)))
    return found


def read(results_dir):
    """The number of executed tests, the names of the failed ones and whether a run failed, or None without a .trx."""
    paths = files(results_dir)
    if not paths:
        return None
    executed = 0
    failed = []
    broken = False
    for path in paths:
        root = ET.parse(path).getroot()
        counters = root.find(".//t:Counters", TRX)
        executed += int(counters.get("executed", "0")) if counters is not None else 0
        summary = root.find("t:ResultSummary", TRX)
        broken |= summary is not None and summary.get("outcome") == "Failed"
        failed += [name for name, outcome in rows(root) if outcome == "Failed"]
    return executed, sorted(failed), broken


def problem(name, results, step):
    if results is None:
        return f"{name}: no .trx — the suite did not run to its end"
    executed, failed, broken = results
    if failed:
        more = f" and {len(failed) - NAMED} more" if len(failed) > NAMED else ""
        return f"{name}: {len(failed)} failed: {', '.join(failed[:NAMED])}{more}"
    if broken or step != "success":
        return f"{name}: the run failed without a failed test (step: {step}) — a test process may have crashed"
    if executed <= 0:
        return f"{name}: executed 0 tests"
    return None


def escape(text):
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def check(suites):
    summary = []
    broken = []
    for name, results_dir, step in suites:
        results = read(results_dir)
        found = problem(name, results, step)
        if found:
            broken.append(name)
            print(f"::error title=Test suite {name} failed::{escape(found)}")
            summary.append(f"- ❌ {found}")
        else:
            print(f"{name}: executed {results[0]}")
            summary.append(f"- ✅ {name}: executed {results[0]}")
    if path := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(path, "a", encoding="utf-8") as file:
            file.write("\n".join(summary) + "\n")
    return broken


def self_test():
    with tempfile.TemporaryDirectory() as root:
        def trx(name, executed, *results, outcome="Completed"):
            directory = os.path.join(root, name)
            os.makedirs(directory, exist_ok=True)
            body = "".join(f'<UnitTestResult testName="{n}" outcome="{o}"/>' for n, o in results)
            with open(os.path.join(directory, "run.trx"), "w", encoding="utf-8") as file:
                file.write(f'<TestRun xmlns="{TRX["t"]}"><Results>{body}</Results>'
                           f'<ResultSummary outcome="{outcome}"><Counters total="9" executed="{executed}"/>'
                           f'</ResultSummary></TestRun>')
            return directory

        green = trx("green", 2, ("A.One", "Passed"), ("A.Two", "Passed"))
        red = trx("red", 2, ("B.One", "Failed"), ("B.Two", "Passed"), outcome="Failed")
        crashed = trx("crashed", 1, ("C.One", "Passed"), outcome="Failed")
        empty = trx("empty", 0)
        absent = os.path.join(root, "absent")
        assert read(green) == (2, [], False)
        assert read(red) == (2, ["B.One"], True)
        assert read(absent) is None
        defined = os.path.join(root, "defined.trx")
        with open(defined, "w", encoding="utf-8") as file:
            file.write(f'<TestRun xmlns="{TRX["t"]}"><Results><UnitTestResult testId="1" duration="01:01:02.5"/>'
                       '<UnitTestResult testId="1"/></Results><TestDefinitions><UnitTest id="1">'
                       '<TestMethod className="N.Mail"/></UnitTest></TestDefinitions></TestRun>')
        assert timed_rows(defined) == [("N.Mail", 3662.5), ("N.Mail", 0.0)]
        os.environ.pop("GITHUB_STEP_SUMMARY", None)
        # The invented failures must not annotate the run that tests this script.
        printed = io.StringIO()
        with contextlib.redirect_stdout(printed):
            assert check([("ok", green, "success")]) == []
            assert check([("ok", green, "success"), ("bad", red, "failure"), ("crash", crashed, "success"),
                          ("half", green, "failure"), ("none", empty, "success"), ("gone", absent, "failure")]) == [
                "bad", "crash", "half", "none", "gone"]
        assert "::error title=Test suite half failed::" in printed.getvalue()
        assert "and 2 more" in problem("x", (12, [str(i) for i in range(12)], True), "failure")
    print("trx: self-test OK")


def main(argv):
    if argv == ["self-test"]:
        self_test()
    elif len(argv) > 1 and argv[0] == "check" and all(suite.count("=") == 2 for suite in argv[1:]):
        if broken := check([suite.split("=") for suite in argv[1:]]):
            sys.exit(f"Failed suites: {', '.join(broken)}")
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
