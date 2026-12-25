#!/usr/bin/env python3
"""Fail on a scene whose frame costs more than its budget.

    python3 -I check_frame_stats.py <frame-budgets.json> <scene>.framestats.log...
    python3 -I check_frame_stats.py --self-test

A log holds the [FrameStats] lines of one capture (capture.sh writes it beside the picture); the last full window of the
world scene is judged: its draw calls, vertices and managed bytes per frame. Milliseconds are printed and never judged.
The budgets name exactly the scenes that are measured.
"""

import json
import os
import re
import sys

WORLD_SCENE = "WorldGameplayScene"
SUFFIX = ".framestats.log"
ADVICE = "spend less, or raise the budget in tools/screenshots/frame-budgets.json in the same pull request with the reason"
# budget key, the field of a [FrameStats] line, what it counts
FIGURES = (
    ("draws", r"draws_per_frame avg=([0-9.]+)", "draw calls"),
    ("vertices", r"vertices_per_frame avg=([0-9.]+)", "vertices"),
    ("bytes", r"alloc_B_per_frame=([0-9.]+)", "bytes allocated"),
)


def last_window(lines):
    """Returns the last line of a full window of the world scene, or None."""
    windows = [line for line in lines if line.startswith(f"[FrameStats] scene={WORLD_SCENE} ")]
    return windows[-1].strip() if windows else None


def judge(scene, line, budget):
    """Returns the failures of one window against its budget, and the report of its figures."""
    failures = []
    report = []
    for key, pattern, name in FIGURES:
        found = re.search(pattern, line)
        if found is None:
            failures.append(f"{scene}: the log has no figure for {name}")
            continue
        value = float(found.group(1))
        limit = budget.get(key)
        if limit is None:
            failures.append(f"{scene}: no budget for '{key}', measured {value:g}: {ADVICE}")
            continue
        report.append(f"{key} {value:g}/{limit}")
        if value > limit:
            failures.append(f"{scene}: {value:g} {name} per frame, budget {limit}: {ADVICE}")

    milliseconds = re.search(r"cpu_ms avg=\S+ p50=(\S+) p95=(\S+)", line)
    if milliseconds:
        report.append(f"cpu_ms p50={milliseconds.group(1)} p95={milliseconds.group(2)} (not judged)")
    return failures, ", ".join(report)


def check(budgets, logs):
    """Judges each scene's log (scene name to lines); returns the failures and the report lines."""
    failures = []
    report = []
    for scene in sorted(set(budgets) | set(logs)):
        if scene not in logs:
            failures.append(f"{scene}: has a budget but was not measured")
            continue
        if scene not in budgets:
            failures.append(f"{scene}: was measured but has no budget: {ADVICE}")
            continue
        line = None if logs[scene] is None else last_window(logs[scene])
        if line is None:
            failures.append(f"{scene}: no full [FrameStats] window of {WORLD_SCENE} (is CARBON_FRAME_STATS set?)")
            continue
        found, figures = judge(scene, line, budgets[scene])
        failures += found
        report.append(f"{scene}: {figures}")
    return failures, report


def scene_of(path):
    name = os.path.basename(path)
    if not name.endswith(SUFFIX):
        sys.exit(f"check_frame_stats: {path}: a log is named <scene>{SUFFIX}")
    return name[: -len(SUFFIX)]


def read(path):
    """Returns the lines of a log, or None when the capture left none."""
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as file:
        return file.readlines()


def self_test():
    def window(draws, vertices, size, scene=WORLD_SCENE):
        return (
            f"[FrameStats] scene={scene} frames=120 cpu_ms avg=900.00 p50=800.00 p95=999.00 max=1.00 wall_ms p50=1.00 "
            f"p95=1.00 alloc_B_per_frame={size} draws_per_frame avg={draws} max=99 vertices_per_frame avg={vertices} "
            "max=999999 gen0_total=1\n"
        )

    budget = {"a": {"draws": 18, "vertices": 1000, "bytes": 400}}

    def failures(*lines):
        return check(budget, {"a": list(lines)})[0]

    assert failures(window("18.0", 1000, 400)) == [], "at the budget is inside it, and milliseconds are not judged"
    for over, name in ((("18.1", 1000, 400), "draw calls"), (("18.0", 1001, 400), "vertices"), (("18.0", 1000, 401), "bytes")):
        found = failures(window(*over))
        assert len(found) == 1 and name in found[0] and "budget" in found[0] and ADVICE in found[0], found

    assert failures(window("99.0", 9, 9), window("1.0", 9, 9)) == [], "only the last window counts"
    assert failures(window("1.0", 9, 9), window("99.0", 9, 9)), "the last window counts"
    assert failures(window("1.0", 9, 9), window("99.0", 9, 9, scene="StartScene")) == [], "only the world counts"
    assert "no full" in failures(window("1.0", 9, 9, scene="StartScene"))[0]
    assert "no full" in check(budget, {"a": None})[0][0]
    assert "not measured" in check(budget, {})[0][0]
    assert "has no budget" in check({}, {"a": [window("1.0", 9, 9)]})[0][0]
    assert "no budget for 'bytes'" in check({"a": {"draws": 9, "vertices": 9}}, {"a": [window("1.0", 9, 9)]})[0][0]
    assert scene_of("out/a" + SUFFIX) == "a"
    print("check_frame_stats: self-test OK")


def main(argv):
    if argv == ["--self-test"]:
        self_test()
        return
    if len(argv) < 2:
        sys.exit(__doc__)
    with open(argv[0], encoding="utf-8") as file:
        budgets = json.load(file)
    failures, report = check(budgets, {scene_of(path): read(path) for path in argv[1:]})
    for line in report:
        print(f"check_frame_stats: {line}")
    for failure in failures:
        print(f"check_frame_stats: FAIL {failure}", file=sys.stderr)
    if failures:
        sys.exit(1)


main(sys.argv[1:])
