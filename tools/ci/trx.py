#!/usr/bin/env python3
"""Fail unless every suite of a job ran tests and passed them.

    python3 -I tools/ci/trx.py check <name>=<results_dir>...
    python3 -I tools/ci/trx.py self-test

Each failing suite gets an error annotation and a summary line that name it, so nobody opens five logs.
"""

import glob
import os
import sys
import tempfile
import xml.etree.ElementTree as ET

TRX = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
NAMED = 10


def read(results_dir):
    """The number of executed tests and the names of the failed ones, or None without a .trx."""
    files = glob.glob(os.path.join(results_dir, "**", "*.trx"), recursive=True)
    if not files:
        return None
    executed = 0
    failed = []
    for path in files:
        root = ET.parse(path).getroot()
        counters = root.find(".//t:Counters", TRX)
        executed += int(counters.get("executed", "0")) if counters is not None else 0
        failed += [result.get("testName", "") for result in root.iterfind(".//t:UnitTestResult", TRX)
                   if result.get("outcome") == "Failed"]
    return executed, sorted(failed)


def problem(name, results):
    if results is None:
        return f"{name}: no .trx — the suite did not run to its end"
    executed, failed = results
    if failed:
        more = f" and {len(failed) - NAMED} more" if len(failed) > NAMED else ""
        return f"{name}: {len(failed)} failed: {', '.join(failed[:NAMED])}{more}"
    if executed <= 0:
        return f"{name}: executed 0 tests"
    return None


def escape(text):
    return text.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")


def check(suites):
    summary = []
    broken = []
    for name, results_dir in suites:
        results = read(results_dir)
        found = problem(name, results)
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
        def trx(name, executed, *results):
            directory = os.path.join(root, name)
            os.makedirs(directory, exist_ok=True)
            rows = "".join(f'<UnitTestResult testName="{n}" outcome="{o}"/>' for n, o in results)
            with open(os.path.join(directory, "run.trx"), "w", encoding="utf-8") as file:
                file.write(f'<TestRun xmlns="{TRX["t"]}"><Results>{rows}</Results>'
                           f'<ResultSummary><Counters total="9" executed="{executed}"/></ResultSummary></TestRun>')
            return directory

        green = trx("green", 2, ("A.One", "Passed"), ("A.Two", "Passed"))
        red = trx("red", 2, ("B.One", "Failed"), ("B.Two", "Passed"))
        empty = trx("empty", 0)
        assert read(green) == (2, [])
        assert read(red) == (2, ["B.One"])
        assert read(os.path.join(root, "absent")) is None
        os.environ.pop("GITHUB_STEP_SUMMARY", None)
        assert check([("ok", green)]) == []
        assert check([("ok", green), ("bad", red), ("none", empty), ("gone", os.path.join(root, "absent"))]) == [
            "bad", "none", "gone"]
        assert "and 2 more" in problem("x", (12, [str(i) for i in range(12)]))
    print("trx: self-test OK")


def main(argv):
    if argv == ["self-test"]:
        self_test()
    elif len(argv) > 1 and argv[0] == "check" and all("=" in pair for pair in argv[1:]):
        if broken := check([pair.split("=", 1) for pair in argv[1:]]):
            sys.exit(f"Failed suites: {', '.join(broken)}")
    else:
        sys.exit(__doc__)


main(sys.argv[1:])
