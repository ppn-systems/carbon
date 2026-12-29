#!/usr/bin/env python3
"""Decide which jobs of .github/workflows/ci.yml a change needs.

    python3 -I tools/ci/scope.py                    prints `name=true|false` lines for $GITHUB_OUTPUT
    python3 -I tools/ci/scope.py nothing-untested   prints `true` when a push may trust an already verified tree
    python3 -I tools/ci/scope.py self-test

It reads EVENT_NAME, DEDUP_HIT, BASE_SHA (the base of a pull request) and PROVEN_RUNS. The last is a file with
GitHub's answer for the successful push runs of ci.yml on master: a push is compared with the newest commit
before it that one of them proved, so the changes of a red, cancelled or dropped run stay in scope.
Every doubt runs everything: a scope that is too narrow lets a red change reach master unseen.
"""

import fnmatch
import json
import os
import subprocess
import sys
import tempfile

TIERS = ("contracts", "engine", "graphics", "server", "desktop", "architecture", "smoke")
EXTRAS = ("lint_workflows", "image")
# The tiers whose jobs read the build output.
BUILT = ("contracts", "engine", "graphics", "server", "desktop", "architecture")
ALL = frozenset(TIERS + EXTRAS)
# A run of everything that a path asks for leaves the image and the workflow lint to their own rules.
EVERY_TIER = frozenset(TIERS)

# The first rule that matches a path wins. `*` also matches `/`.
RULES = (
    (("docs/*", "*.md", ".github/ISSUE_TEMPLATE/*", "LICENSE", ".gitignore", ".gitattributes"), frozenset()),
    (("Directory.Packages.props", "Directory.Build.props", "global.json", "NuGet.config", "*.slnx", "*.csproj",
      ".github/workflows/ci.yml", ".github/actions/*"), EVERY_TIER | {"lint_workflows"}),
    # The scripts that decide what runs and whether it ran are proven by a run of everything.
    (("tools/ci/scope.py", "tools/ci/trx.py", "tools/ci/shards.py", "tools/ci/test-seconds.json"), EVERY_TIER),
    ((".github/*",), {"lint_workflows"}),
    (("contracts/*",), EVERY_TIER),
    (("engine/*",), {"engine", "graphics", "server", "desktop", "architecture"}),
    (("deploy/*", ".dockerignore"), {"architecture"}),
    (("graphics/*",), {"graphics", "desktop", "architecture", "smoke"}),
    # Desktop tests reference Carbon.Host.
    (("server/*", "library/*"), {"server", "desktop", "architecture", "smoke"}),
    (("desktop/*", "tools/screenshots/*"), {"desktop", "architecture", "smoke"}),
    (("resources/art/*", "resources/vfx/*", "resources/client/*"), {"desktop", "architecture", "smoke"}),
    (("resources/ui/app_icon.ico",), {"desktop", "architecture"}),
    (("resources/ui/*",), {"desktop", "architecture", "smoke"}),
    (("resources/audio/*", "resources/fonts/*"), {"graphics", "desktop", "architecture", "smoke"}),
    (("resources/localization/*",), {"server", "desktop", "architecture", "smoke"}),
    (("resources/config/*", "resources/maps/*", "resources/*"), {"engine", "server", "desktop", "architecture", "smoke"}),
    (("tools/balance-sim/*", "tools/worldgen-preview/*", "tools/mod-tool/*", "tools/installer/*"), {"engine", "architecture"}),
    # Load bots play the real client against the real host, and their tests are built with the desktop tier.
    (("tools/load-bots/*", "tests/tools/Carbon.LoadBots.Tests/*"), {"desktop", "architecture"}),
    (("tools/benchmarks/*",), {"architecture"}),
    (("tools/audit/*", "tools/assets/*", "tools/audio/*"), {"architecture"}),
    (("tools/ci/postgres_tests.py",), {"server", "architecture"}),
    (("tools/ci/*",), {"architecture"}),
    (("tests/contracts/*",), {"contracts", "architecture"}),
    (("tests/engine/*", "tests/tools/*"), {"engine", "architecture"}),
    (("tests/graphics/*",), {"graphics", "architecture"}),
    (("tests/server/*",), {"server", "architecture"}),
    (("tests/desktop/*",), {"desktop", "architecture"}),
    (("tests/architecture/*",), {"architecture"}),
)

# The server image is built from these alone: what deploy/Dockerfile.host copies, and the files that build it.
IMAGE_PATHS = ("deploy/*", ".dockerignore", ".editorconfig", "global.json", "Directory.Build.props",
               "Directory.Packages.props", "server/*", "library/*", "engine/*", "contracts/*",
               "resources/config/*", "resources/maps/*", "resources/localization/*", "resources/ui/app_icon.ico")


def matches(path, patterns):
    return any(fnmatch.fnmatchcase(path, pattern) for pattern in patterns)


def scope_of_path(path):
    selected = set()
    if not path.endswith(".md") and matches(path, IMAGE_PATHS):
        selected.add("image")
    for patterns, tiers in RULES:
        if matches(path, patterns):
            return selected | tiers
    print(f"Unclassified path '{path}' — running everything.", file=sys.stderr)
    return selected | EVERY_TIER


def scope_of_paths(paths):
    if not paths:
        print("Empty diff — running everything.", file=sys.stderr)
        return set(ALL)
    selected = set()
    for path in paths:
        selected |= scope_of_path(path)
    return selected


def git(repo, *args):
    return subprocess.run(["git", "-C", repo, *args], capture_output=True, check=False)


def proven_base(line, answer):
    """The first commit of line (newest first) that a successful run of the answer tested, or "" for none."""
    try:
        proven = {run["head_sha"] for run in json.loads(answer)["workflow_runs"] if run["conclusion"] == "success"}
    except (ValueError, KeyError, TypeError):
        print("The list of successful runs cannot be read.", file=sys.stderr)
        return ""
    return next((sha for sha in line if sha in proven), "")


def push_base(repo, runs_file):
    """The base of a push: the newest proven commit on the first-parent line of HEAD, HEAD itself left out."""
    try:
        with open(runs_file, encoding="utf-8") as file:
            answer = file.read()
    except (OSError, UnicodeError):
        print(f"No list of successful runs at '{runs_file}'.", file=sys.stderr)
        return ""
    line = git(repo, "rev-list", "--first-parent", "HEAD")
    if line.returncode != 0:
        return ""
    return proven_base(line.stdout.decode().split()[1:], answer)


def changed_paths(repo, event, base, head="HEAD"):
    """The paths that changed from base to head, or None when base cannot be trusted."""
    if not base or set(base) == {"0"}:
        return None
    if git(repo, "cat-file", "-e", f"{base}^{{commit}}").returncode != 0:
        return None
    # A push that rewrote master has no diff that says what is new.
    if event == "push" and git(repo, "merge-base", "--is-ancestor", base, head).returncode != 0:
        return None
    # Without renames a moved file is listed where it left and where it arrived.
    diff = git(repo, "diff", "--name-only", "--no-renames", "-z", base, head)
    if diff.returncode != 0:
        return None
    return [path for path in diff.stdout.decode("utf-8", "surrogateescape").split("\0") if path]


def nothing_untested(repo, base):
    """Whether the commits from base to the first parent of HEAD select no job.

    A pull request's run proves its tree only for the paths of that pull request.
    """
    paths = changed_paths(repo, "push", base, "HEAD^")
    return paths is not None and not any(scope_of_path(path) for path in paths)


def decide(repo, event, base, dedup_hit):
    if dedup_hit:
        print("Tree already verified — skipping all build and test jobs.", file=sys.stderr)
        return set()
    if event not in ("pull_request", "push"):
        return set(ALL)
    paths = changed_paths(repo, event, base)
    if paths is None:
        print(f"No usable base '{base}' — running everything.", file=sys.stderr)
        return set(ALL)
    print("Changed files:", *paths, sep="\n", file=sys.stderr)
    return scope_of_paths(paths)


def outputs(selected):
    lines = [f"{name}={'true' if name in selected else 'false'}" for name in TIERS + EXTRAS]
    lines.append(f"any_code={'true' if selected & set(BUILT) else 'false'}")
    return lines


def self_test():
    everything = set(ALL)
    every_tier = set(EVERY_TIER)

    def check(path, expected):
        actual = scope_of_path(path)
        assert actual == set(expected), f"{path}: {sorted(actual)} != {sorted(expected)}"

    check("docs/technical/persistence.md", [])
    check("README.md", [])
    check("engine/Carbon.Maps/README.md", [])
    check(".github/ISSUE_TEMPLATE/bug.yml", [])
    check("LICENSE", [])
    check(".gitignore", [])
    check(".gitattributes", [])
    for path in ("NuGet.config", "Carbon.slnx", "tests/engine/X/X.csproj", ".github/workflows/ci.yml",
                 ".github/actions/prepare-tests/action.yml"):
        check(path, every_tier | {"lint_workflows"})
    for path in ("Directory.Packages.props", "Directory.Build.props", "global.json"):
        check(path, every_tier | {"lint_workflows", "image"})
    check(".editorconfig", every_tier | {"image"})
    check("server/Carbon.Host/Carbon.Host.csproj", every_tier | {"lint_workflows", "image"})
    check("tools/ci/scope.py", every_tier)
    check("tools/ci/trx.py", every_tier)
    check("tools/ci/shards.py", every_tier)
    check("tools/ci/test-seconds.json", every_tier)
    check(".github/workflows/release.yml", ["lint_workflows"])
    # A contract runs every layer.
    check("contracts/Carbon.Contracts.Common/A.cs", every_tier | {"image"})
    check("engine/Carbon.Maps/A.cs", ["engine", "server", "desktop", "graphics", "architecture", "image"])
    check("deploy/Dockerfile.host", ["architecture", "image"])
    check(".dockerignore", ["architecture", "image"])
    check("graphics/Carbon.Graphics.Core/A.cs", ["graphics", "desktop", "architecture", "smoke"])
    check("server/Carbon.Host/A.cs", ["server", "desktop", "architecture", "smoke", "image"])
    check("library/x.dll", ["server", "desktop", "architecture", "smoke", "image"])
    check("desktop/Carbon.Desktop/A.cs", ["desktop", "architecture", "smoke"])
    check("tools/screenshots/smoke.sh", ["desktop", "architecture", "smoke"])
    check("resources/config/items.json", ["engine", "server", "desktop", "architecture", "smoke", "image"])
    check("resources/art/hero.cvg.json", ["desktop", "architecture", "smoke"])
    check("resources/vfx/hit.json", ["desktop", "architecture", "smoke"])
    check("resources/client/binds.ini", ["desktop", "architecture", "smoke"])
    check("resources/ui/app_icon.ico", ["desktop", "architecture", "image"])
    check("resources/ui/theme.json", ["desktop", "architecture", "smoke"])
    check("resources/audio/hit.ogg", ["graphics", "desktop", "architecture", "smoke"])
    check("resources/fonts/main.ttf", ["graphics", "desktop", "architecture", "smoke"])
    check("resources/localization/en.ini", ["server", "desktop", "architecture", "smoke", "image"])
    check("resources/maps/world.json", ["engine", "server", "desktop", "architecture", "smoke", "image"])
    for path in ("tools/balance-sim/A.cs", "tools/worldgen-preview/A.cs", "tools/mod-tool/A.cs", "tools/installer/A.cs"):
        check(path, ["engine", "architecture"])
    for path in ("tools/load-bots/A.cs", "tests/tools/Carbon.LoadBots.Tests/A.cs"):
        check(path, ["desktop", "architecture"])
    check("tools/benchmarks/A.cs", ["architecture"])
    check("tools/audit/art_entries.py", ["architecture"])
    check("tools/assets/gem_art.py", ["architecture"])
    check("tools/audio/master_audio.py", ["architecture"])
    check("tools/ci/postgres_tests.py", ["server", "architecture"])
    check("tools/ci/verify.sh", ["architecture"])
    check("tests/contracts/A.cs", ["contracts", "architecture"])
    check("tests/engine/A.cs", ["engine", "architecture"])
    check("tests/tools/A.cs", ["engine", "architecture"])
    check("tests/graphics/A.cs", ["graphics", "architecture"])
    check("tests/server/A.cs", ["server", "architecture"])
    check("tests/desktop/A.cs", ["desktop", "architecture"])
    check("tests/architecture/A.cs", ["architecture"])
    check("examples/new/thing.json", every_tier)

    assert scope_of_paths([]) == everything
    assert scope_of_paths(["docs/README.md", "desktop/a.cs"]) == {"desktop", "architecture", "smoke"}
    assert "any_code=false" in outputs(set()) and "any_code=false" in outputs({"lint_workflows", "image"})
    assert "any_code=true" in outputs({"architecture"})

    def runs(*heads, conclusion="success"):
        return json.dumps({"workflow_runs": [{"head_sha": head, "conclusion": conclusion} for head in heads]})

    line = ["p", "c3", "c2", "c1", "c0"]
    assert proven_base(line, runs()) == "", "nothing proven"
    assert proven_base(line, runs("c0", "p")) == "p", "the parent proven, whatever the order of the answer"
    assert proven_base(line, runs("c1", "c0")) == "c1", "three commits skipped"
    assert proven_base(line, runs("side", "c2")) == "c2", "a proven sha that is no ancestor is passed over"
    assert proven_base(line, runs("side")) == "", "a proven sha that is no ancestor"
    assert proven_base(line, runs("p", conclusion="cancelled")) == "", "only a green run proves"
    for answer in ("", "not json", "[]", "{}", '{"message": "Bad credentials"}', '{"workflow_runs": [{}]}',
                   '{"workflow_runs": null}'):
        assert proven_base(line, answer) == "", f"cannot be read: {answer}"

    def run(*args):
        done = git(repo, "-c", "user.name=t", "-c", "user.email=t@localhost", "-c", "commit.gpgsign=false", *args)
        assert done.returncode == 0, done.stderr
        return done.stdout.decode().strip()

    def commit(path, text):
        full = os.path.join(repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w", encoding="utf-8") as file:
            file.write(text)
        run("add", "-A")
        run("commit", "-q", "-m", path)
        return run("rev-parse", "HEAD")

    with tempfile.TemporaryDirectory() as repo:
        run("init", "-q")
        first = commit("docs/README.md", "a")
        second = commit("desktop/a.cs", "a")
        desktop = {"desktop", "architecture", "smoke"}
        assert decide(repo, "push", first, False) == desktop
        assert decide(repo, "pull_request", first, False) == desktop
        # A push without a usable base runs everything.
        for base in ("", "0" * 40, "1" * 40):
            assert decide(repo, "push", base, False) == everything, base
        run("checkout", "-q", "-b", "side", first)
        side = commit("docs/technical/architecture.md", "b")
        run("checkout", "-q", second)
        assert decide(repo, "push", side, False) == everything, "not an ancestor"
        assert decide(repo, "schedule", first, False) == everything
        assert decide(repo, "workflow_dispatch", "", False) == everything
        assert decide(repo, "push", first, True) == set()
        os.makedirs(os.path.join(repo, "docs", "archive"), exist_ok=True)
        run("mv", "desktop/a.cs", "docs/archive/README.md")
        run("commit", "-q", "-m", "move")
        assert decide(repo, "push", second, False) == desktop, "a moved file counts where it left"

    with tempfile.TemporaryDirectory() as repo, tempfile.TemporaryDirectory() as out:
        run("init", "-q")
        green = commit("docs/README.md", "a")
        red = commit("server/a.cs", "a")
        notes = commit("docs/technical/architecture.md", "b")
        head = commit("desktop/a.cs", "a")
        answer = os.path.join(out, "runs.json")
        with open(answer, "w", encoding="utf-8") as file:
            file.write(runs(head, green))
        assert push_base(repo, answer) == green, "HEAD itself is left out"
        assert push_base(repo, os.path.join(out, "absent.json")) == ""
        assert "server" in decide(repo, "push", push_base(repo, answer), False), "an unproven change stays in scope"
        assert not nothing_untested(repo, green), "a server change before HEAD is untested"
        assert nothing_untested(repo, red), "only documents between the base and the parent"
        assert nothing_untested(repo, notes), "the parent proven"
        for base in ("", head, "1" * 40):
            assert not nothing_untested(repo, base), f"no usable base: {base}"
    print("scope: self-test OK")


def main(argv):
    if argv == ["self-test"]:
        self_test()
    elif argv == ["nothing-untested"]:
        base = push_base(os.getcwd(), os.environ.get("PROVEN_RUNS", ""))
        print("true" if nothing_untested(os.getcwd(), base) else "false")
    elif not argv:
        event = os.environ.get("EVENT_NAME", "")
        base = os.environ.get("BASE_SHA", "")
        if event == "push":
            base = push_base(os.getcwd(), os.environ.get("PROVEN_RUNS", ""))
            print(f"Proven base of master: '{base}'.", file=sys.stderr)
        selected = decide(os.getcwd(), event, base, os.environ.get("DEDUP_HIT") == "true")
        print(*outputs(selected), sep="\n")
    else:
        sys.exit(__doc__)


main(sys.argv[1:])
