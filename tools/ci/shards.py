#!/usr/bin/env python3
"""Run a long test suite in several processes, and in CI in several jobs, and leave no class out.

    python3 -I tools/ci/shards.py run <suite.slnx> [--job I/J] [--processes P] [--threads T]
                                      [--results DIR] [--exclude PREFIX]...
    python3 -I tools/ci/shards.py weigh <results_dir>...
    python3 -I tools/ci/shards.py self-test

`run` reads the classes from the built test assembly (build the solution in Release first), deals them to J jobs and
the classes of its job to P processes, the heaviest first and always to the lightest part, ties by name: every job
computes the same plan. The processes run at the same time, each with its own results folder and temporary folder.
A collection that runs alone does so inside one process; two processes need no guard against each other.
It fails if a test failed, a process failed, or a class of a part is missing from that part's result files.
`--exclude` leaves out the classes under a prefix, for another job or step to run.

`weigh` writes tools/ci/test-seconds.json from .trx files. A class that is not in it weighs by its number of tests.
"""

import argparse
import collections
import json
import os
import shutil
import signal
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET

# -I leaves the script's folder off the path.
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
sys.dont_write_bytecode = True
import trx  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TABLE = os.path.join(ROOT, "tools", "ci", "test-seconds.json")
SECONDS_PER_TEST = 0.3

# How many processes a job runs, and how many test threads each, per suite; measured on 4 cores (prompt 298).
SHAPES = {
    "Carbon.Desktop.Tests": (4, 1),
    "Carbon.Host.Tests": (3, 2),
    "Carbon.Maps.Tests": (2, 2),
}
DEFAULT_SHAPE = (1, 0)

# Classes that depend on real time, with the reason: they run after the parts, with nothing beside them.
QUIET = {
    "Carbon.Host.Tests.CooldownRowPoolTests": "measures a window of zero allocation; beside busy processes it once "
                                                "counted 96 B of the runtime, two methods compiled inside the window",
    "Carbon.Desktop.Tests.RequestRejectionTests": "asserts that a refusal arrives at once, by the wall clock",
    "Carbon.Host.Tests.ShutdownSaveTests": "asserts the seconds a shutdown takes",
    "Carbon.Host.Tests.WorldBossWorldTests": "asserts the milliseconds of a tick",
    "Carbon.Desktop.Tests.WorldFrameAllocationTests": "measures a zero-allocation render window while background land workers run; beside busy processes it counted 240 B",
}


class PlanError(Exception):
    pass


def class_of(test):
    """The class of a fully qualified test name."""
    return test.split("(", 1)[0].rsplit(".", 1)[0]


def weight(name, tests, table):
    return table.get(name, tests * SECONDS_PER_TEST)


def deal(weights, parts, loads=None):
    """The names of `weights` in `parts` lists: the heaviest first, each to the part that is lightest so far."""
    loads = list(loads or [0.0] * parts)
    result = [[] for _ in range(parts)]
    for name in sorted(weights, key=lambda n: (-weights[n], n)):
        lightest = min(range(parts), key=lambda i: (loads[i], i))
        result[lightest].append(name)
        loads[lightest] += weights[name]
    return result


def plan(classes, table, jobs, processes, quiet, elsewhere=0.0):
    """For each job its parts and its quiet classes. `classes` maps a class to its number of tests; `elsewhere` is the
    seconds another step of the last job takes."""
    weights = {name: weight(name, tests, table) for name, tests in classes.items()}
    alone = sorted(name for name in classes if name in quiet)
    # A quiet class holds every process of its job for its whole time; the last job takes them.
    start = [0.0] * jobs
    start[-1] = (elsewhere + sum(weights[name] for name in alone)) * processes
    by_job = deal({n: w for n, w in weights.items() if n not in quiet}, jobs, start)
    result = [(deal({n: weights[n] for n in names}, processes), alone if job == jobs - 1 else [])
              for job, names in enumerate(by_job)]
    check_plan(classes, result)
    return result


def check_plan(classes, jobs):
    """Fails if a class is in no part or in two."""
    seen = collections.Counter(name for parts, alone in jobs for part in [*parts, alone] for name in part)
    lost = sorted(set(classes) - set(seen))
    twice = sorted(name for name, count in seen.items() if count > 1)
    unknown = sorted(set(seen) - set(classes))
    if lost or twice or unknown:
        raise PlanError(f"the plan is wrong: in no part {lost}, in two {twice}, not in the suite {unknown}")


def check_quiet(suite, classes, quiet):
    """Fails if a quiet class of this suite is none of its classes: renamed, it would run among the others."""
    gone = sorted(name for name in quiet if name.startswith(suite + ".") and name not in classes)
    if gone:
        raise PlanError(f"QUIET names no class of {suite}: {', '.join(gone)}")


def test_filter(classes):
    # The dot keeps a class from selecting another whose name only begins with it.
    return "|".join(f"FullyQualifiedName~{name}." for name in classes)


def classes_in_results(results_dir):
    """The classes that have a result in the .trx files of a folder."""
    return {name for path in trx.files(results_dir) for name, _ in trx.timed_rows(path)}


def missing(part, results_dir):
    return sorted(set(part) - classes_in_results(results_dir))


def assemblies(solution):
    """The built test assembly of a test project, or of the one test project a solution lists."""
    if solution.endswith(".csproj"):
        name = os.path.splitext(os.path.basename(solution))[0]
        return os.path.join(ROOT, "artifacts", "bin", name, "release", name + ".dll")
    folder = os.path.dirname(os.path.abspath(solution))
    paths = []
    for project in ET.parse(solution).getroot().iter("Project"):
        path = os.path.normpath(os.path.join(folder, project.get("Path").replace("\\", "/")))
        if os.path.relpath(path, ROOT).startswith("tests" + os.sep):
            name = os.path.splitext(os.path.basename(path))[0]
            paths.append(os.path.join(ROOT, "artifacts", "bin", name, "release", name + ".dll"))
    if len(paths) != 1:
        raise PlanError(f"{solution}: the planner takes a solution with one test project, found {len(paths)}")
    return paths[0]


def list_classes(assembly):
    """The classes of a built test assembly, each with its number of test methods."""
    if not os.path.exists(assembly):
        raise PlanError(f"{assembly} is not built: build the solution in Release first")
    with tempfile.TemporaryDirectory() as folder:
        listed = os.path.join(folder, "tests.txt")
        done = subprocess.run(["dotnet", "vstest", assembly, "--ListFullyQualifiedTests",
                               f"--ListTestsTargetPath:{listed}"], capture_output=True, text=True, check=False)
        if done.returncode != 0 or not os.path.exists(listed):
            raise PlanError(f"cannot list the tests of {assembly}:\n{done.stdout}{done.stderr}")
        with open(listed, encoding="utf-8-sig") as file:
            tests = sorted({line.strip() for line in file if line.strip()})
    classes = collections.Counter(class_of(test) for test in tests)
    if not classes:
        raise PlanError(f"{assembly} lists no test")
    return classes


def read_table():
    if not os.path.exists(TABLE):
        return {}
    with open(TABLE, encoding="utf-8") as file:
        return json.load(file)


def part_environment(temporary):
    """A temporary folder and a data folder of the part's own. Nalix keeps its config files in the data folder: a part
    that wrote a shared one made the others read it again, and each lost the options its tests had set. A test that
    starts a host gives it its own XDG_DATA_HOME; NALIX_CONFIG_PATH would win over that one."""
    return {**os.environ, "TMPDIR": temporary, "XDG_DATA_HOME": os.path.join(temporary, "data")}


def start_part(assembly, classes, results, temporary, threads):
    os.makedirs(results, exist_ok=True)
    environment = part_environment(temporary)
    # .NET gives no local application data folder where the variable names one that does not exist.
    os.makedirs(environment["XDG_DATA_HOME"], exist_ok=True)
    command = ["dotnet", "test", assembly, "--filter", test_filter(classes), "--results-directory", results,
               "--logger", "trx", "--logger", "console;verbosity=minimal"]
    if threads:
        command += ["--", f"xUnit.MaxParallelThreads={threads}"]
    log = open(os.path.join(results, "output.log"), "w+", encoding="utf-8", errors="replace")
    process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT,
                               env=environment)
    return process, log


def finish_part(title, classes, results, process, log, started):
    """Prints the whole output of a part and returns what is wrong with it."""
    code = process.wait()
    print(f"::group::{title}" if os.environ.get("GITHUB_ACTIONS") else f"--- {title}")
    log.seek(0)
    sys.stdout.write(log.read())
    log.close()
    if os.environ.get("GITHUB_ACTIONS"):
        print("::endgroup::")
    print(f"{title}: ended with {code} after {time.monotonic() - started:.0f} s")
    wrong = [f"{title}: dotnet test ended with {code}"] if code != 0 else []
    if lost := missing(classes, results):
        wrong.append(f"{title}: no result of {len(lost)} classes: {', '.join(lost[:trx.NAMED])}")
    return wrong


def run_parts(assembly, parts, results, threads, temporary):
    """Runs the parts at the same time and prints their outputs one after the other."""
    started = time.monotonic()
    running = []
    for name, classes in parts:
        folder = os.path.join(results, name)
        print(f"{name}: {len(classes)} classes", flush=True)
        running.append((name, classes, folder,
                        *start_part(assembly, classes, folder, os.path.join(temporary, name), threads)))
    wrong = []
    try:
        for name, classes, folder, process, log in running:
            wrong += finish_part(name, classes, folder, process, log, started)
            sys.stdout.flush()
    finally:
        # A cancelled or timed out step still shows what a part that hangs has said.
        for name, _, _, process, log in running:
            if not log.closed:
                process.kill()
                log.seek(0)
                print(f"--- {name}, stopped before its end\n{log.read()}", flush=True)
                log.close()
    return wrong


def run(arguments):
    suite = os.path.splitext(os.path.basename(arguments.solution))[0]
    processes, threads = SHAPES.get(suite, DEFAULT_SHAPE)
    processes = arguments.processes or processes
    threads = threads if arguments.threads is None else arguments.threads
    job, jobs = (int(part) for part in arguments.job.split("/"))
    if not 1 <= job <= jobs:
        raise PlanError(f"--job {arguments.job} is not one of the jobs")
    assembly = assemblies(arguments.solution)
    classes = list_classes(assembly)
    check_quiet(suite, classes, QUIET)
    table = read_table()
    excluded = {name for name in classes if name.startswith(tuple(arguments.exclude))}
    classes = {name: tests for name, tests in classes.items() if name not in excluded}
    parts, alone = plan(classes, table, jobs, processes, QUIET)[job - 1]
    results = os.path.abspath(arguments.results or os.path.join(ROOT, "artifacts", "test-results", suite))
    shutil.rmtree(results, ignore_errors=True)
    print(f"{suite}: job {job} of {jobs}, {len(classes)} classes in the suite, {processes} processes of "
          f"{threads or 'all'} threads", flush=True)

    with tempfile.TemporaryDirectory(prefix="shards-") as temporary:
        wrong = run_parts(assembly, [(f"part-{i + 1}", part) for i, part in enumerate(parts) if part],
                          results, threads, temporary)
        if alone:
            # One thread: nothing beside a quiet class, another quiet class included.
            wrong += run_parts(assembly, [("alone", alone)], results, 1, temporary)

    executed, failed, _ = trx.read(results) or (0, [], False)
    print(f"{suite}: executed {executed}, failed {len(failed)}")
    for line in wrong + [f"failed: {name}" for name in failed]:
        print(line)
    return 1 if wrong or failed else 0


def weigh(directories):
    seconds = collections.Counter()
    for directory in directories:
        for path in trx.files(directory):
            for name, taken in trx.timed_rows(path):
                seconds[name] += taken
    if not seconds:
        raise PlanError("no result in the given folders")
    return {name: round(value, 1) for name, value in sorted(seconds.items())}


def self_test():
    ours, theirs = part_environment("a"), part_environment("b")
    assert all(ours[name] != theirs[name] for name in ("TMPDIR", "XDG_DATA_HOME")), "nothing shared by two parts"

    classes = {f"N.C{i}": 1 for i in range(20)}
    classes |= {"N.Heavy": 1, "N.Mail": 2, "N.MailBox": 2, "N.New": 40}
    table = {f"N.C{i}": i + 1.0 for i in range(20)} | {"N.Heavy": 900.0, "N.Mail": 5.0, "N.MailBox": 5.0}

    def every(result):
        return sorted(name for parts, alone in result for part in [*parts, alone] for name in part)

    first = plan(classes, table, 2, 3, {})
    assert every(first) == sorted(classes), "every class once"
    assert plan(dict(reversed(list(classes.items()))), table, 2, 3, {}) == first, "the same plan twice"
    # A class that is not in the table is in the plan and weighs by its tests.
    assert weight("N.New", classes["N.New"], table) == 40 * SECONDS_PER_TEST
    # A class heavier than a whole part takes a part to itself, and the rest share the others.
    assert ["N.Heavy"] in [part for parts, _ in first for part in parts]
    assert deal({"a": 2.0, "b": 2.0, "c": 1.0}, 2) == [["a", "c"], ["b"]], "ties go by name"
    quiet = plan(classes, table, 2, 3, {"N.Mail": "times a process"})
    assert every(quiet) == sorted(classes) and quiet[1][1] == ["N.Mail"] and not quiet[0][1]
    assert "N.Mail" not in [name for parts, _ in quiet for part in parts for name in part]
    busy = plan(classes, table, 2, 3, {}, elsewhere=10_000.0)
    assert every(busy) == sorted(classes) and not any(busy[1][0]), "another step's time leaves the last job room"
    for wrong in ([([["N.Mail"]], [])], [([sorted(classes), ["N.Mail"]], [])], [([[*classes, "N.Gone"]], [])]):
        try:
            check_plan(classes, wrong)
        except PlanError:
            continue
        raise AssertionError(f"a wrong plan passed: {wrong}")

    check_quiet("N", classes, {"N.Mail": "", "Other.Gone": ""})
    try:
        check_quiet("N", classes, {"N.Renamed": ""})
    except PlanError as error:
        assert "N.Renamed" in str(error)
    else:
        raise AssertionError("a quiet name without a class passed")

    # One name begins with another: neither filter selects the other's tests.
    chosen = test_filter(["N.Mail"]).split("~", 1)[1]
    assert chosen in "N.Mail.Sends" and chosen not in "N.MailBox.Sends"
    assert class_of("N.Mail.Sends(x: 1.5)") == "N.Mail"

    with tempfile.TemporaryDirectory() as folder:
        with open(os.path.join(folder, "run.trx"), "w", encoding="utf-8") as file:
            file.write(f'<TestRun xmlns="{trx.TRX["t"]}"><Results>'
                       '<UnitTestResult testId="1" testName="N.Mail.Sends" outcome="Passed" duration="00:01:02.5"/>'
                       '</Results><TestDefinitions><UnitTest id="1"><TestMethod className="N.Mail" name="Sends"/>'
                       '</UnitTest></TestDefinitions></TestRun>')
        assert missing(["N.Mail"], folder) == []
        assert missing(["N.Mail", "N.MailBox"], folder) == ["N.MailBox"], "a missing result"
        assert weigh([folder]) == {"N.Mail": 62.5}
        assert missing(["N.Mail"], os.path.join(folder, "absent")) == ["N.Mail"]
    assert assemblies("tests/engine/Carbon.Maps.Tests/Carbon.Maps.Tests.csproj").endswith(
        os.path.join("Carbon.Maps.Tests", "release", "Carbon.Maps.Tests.dll")
    )
    print("shards: self-test OK")


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    # No abbreviations: the guard of ci.yml reads "--job", so "--jo" must not mean it.
    runner = commands.add_parser("run", allow_abbrev=False)
    runner.add_argument("solution")
    runner.add_argument("--job", default="1/1")
    runner.add_argument("--processes", type=int, default=0)
    runner.add_argument("--threads", type=int)
    runner.add_argument("--results")
    runner.add_argument("--exclude", action="append", default=[])
    weigher = commands.add_parser("weigh")
    weigher.add_argument("directories", nargs="+")
    commands.add_parser("self-test")
    arguments = parser.parse_args(argv)
    signal.signal(signal.SIGTERM, signal.default_int_handler)
    try:
        if arguments.command == "run":
            sys.exit(run(arguments))
        if arguments.command == "weigh":
            table = weigh(arguments.directories)
            with open(TABLE, "w", encoding="utf-8") as file:
                json.dump(table, file, indent=1)
                file.write("\n")
            print(f"{TABLE}: {len(table)} classes")
        else:
            self_test()
    except PlanError as error:
        sys.exit(f"::error::{error}")


if __name__ == "__main__":
    main(sys.argv[1:])
