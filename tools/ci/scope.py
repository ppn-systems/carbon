#!/usr/bin/env python3
"""Decide which jobs of .github/workflows/ci.yml a change needs.

    python3 -I tools/ci/scope.py          prints `name=true|false` lines for $GITHUB_OUTPUT
    python3 -I tools/ci/scope.py self-test

It reads EVENT_NAME, BASE_SHA (the pull request's base, or `github.event.before` of a push) and DEDUP_HIT.
Every doubt runs everything: a scope that is too narrow lets a red change reach master unseen.
"""

import fnmatch
import os
import subprocess
import sys
import tempfile

TIERS = ("contracts", "engine", "graphics", "server", "desktop", "benchmarks", "architecture", "smoke")
EXTRAS = ("lint_workflows", "image")
# The tiers whose jobs read the build output.
BUILT = ("contracts", "engine", "graphics", "server", "desktop", "benchmarks", "architecture")
ALL = frozenset(TIERS + EXTRAS)
# A run of everything that a path asks for leaves the image and the workflow lint to their own rules.
EVERY_TIER = frozenset(TIERS)

# The first rule that matches a path wins. `*` also matches `/`.
RULES = (
    (("docs/*", "*.md", ".github/ISSUE_TEMPLATE/*", "LICENSE", ".gitignore", ".gitattributes"), frozenset()),
    (("Directory.Packages.props", "Directory.Build.props", "global.json", "NuGet.config", "*.slnx", "*.csproj",
      ".github/workflows/ci.yml", ".github/actions/*"), EVERY_TIER | {"lint_workflows"}),
    # The scripts that decide what runs and whether it ran are proven by a run of everything.
    (("tools/ci/scope.py", "tools/ci/trx.py"), EVERY_TIER),
    ((".github/*",), {"lint_workflows"}),
    (("contracts/*",), EVERY_TIER),
    (("engine/*",), {"engine", "graphics", "server", "desktop", "benchmarks", "architecture"}),
    (("deploy/*", ".dockerignore"), {"architecture"}),
    (("graphics/*",), {"graphics", "desktop", "architecture", "smoke"}),
    # Desktop tests reference Carbon.Host.
    (("server/*", "library/*"), {"server", "desktop", "architecture", "smoke"}),
    (("desktop/*", "tools/screenshots/*"), {"desktop", "architecture", "smoke"}),
    (("resources/*",), {"engine", "server", "desktop", "architecture"}),
    (("tools/balance-sim/*", "tools/worldgen-preview/*", "tools/mod-tool/*"), {"engine", "architecture"}),
    # Load bots play the real client against the real host, and their tests are built with the desktop tier.
    (("tools/load-bots/*", "tests/tools/Carbon.LoadBots.Tests/*"), {"desktop", "architecture"}),
    (("tools/benchmarks/*",), {"benchmarks", "architecture"}),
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
               "Directory.Packages.props", "server/*", "engine/*", "contracts/*", "resources/*")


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


def changed_paths(repo, event, base):
    """The paths that changed since base, or None when base cannot be trusted."""
    if not base or set(base) == {"0"}:
        return None
    if git(repo, "cat-file", "-e", f"{base}^{{commit}}").returncode != 0:
        return None
    # A push that rewrote master has no diff that says what is new.
    if event == "push" and git(repo, "merge-base", "--is-ancestor", base, "HEAD").returncode != 0:
        return None
    # Without renames a moved file is listed where it left and where it arrived.
    diff = git(repo, "diff", "--name-only", "--no-renames", "-z", base, "HEAD")
    if diff.returncode != 0:
        return None
    return [path for path in diff.stdout.decode("utf-8", "surrogateescape").split("\0") if path]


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

    check("docs/persistence.md", [])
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
    check(".github/workflows/release.yml", ["lint_workflows"])
    # A contract runs every layer.
    check("contracts/Carbon.Contracts.Common/A.cs", every_tier | {"image"})
    check("engine/Carbon.Maps/A.cs", ["engine", "server", "desktop", "graphics", "benchmarks", "architecture", "image"])
    check("deploy/Dockerfile.host", ["architecture", "image"])
    check(".dockerignore", ["architecture", "image"])
    check("graphics/Carbon.Graphics.Core/A.cs", ["graphics", "desktop", "architecture", "smoke"])
    check("server/Carbon.Host/A.cs", ["server", "desktop", "architecture", "smoke", "image"])
    check("library/x.dll", ["server", "desktop", "architecture", "smoke"])
    check("desktop/Carbon.Desktop/A.cs", ["desktop", "architecture", "smoke"])
    check("tools/screenshots/smoke.sh", ["desktop", "architecture", "smoke"])
    check("resources/config/items.json", ["engine", "server", "desktop", "architecture", "image"])
    for path in ("tools/balance-sim/A.cs", "tools/worldgen-preview/A.cs", "tools/mod-tool/A.cs"):
        check(path, ["engine", "architecture"])
    for path in ("tools/load-bots/A.cs", "tests/tools/Carbon.LoadBots.Tests/A.cs"):
        check(path, ["desktop", "architecture"])
    check("tools/benchmarks/A.cs", ["benchmarks", "architecture"])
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
    assert scope_of_paths(["docs/a.md", "desktop/a.cs"]) == {"desktop", "architecture", "smoke"}
    assert "any_code=false" in outputs(set()) and "any_code=false" in outputs({"lint_workflows", "image"})
    assert "any_code=true" in outputs({"architecture"})

    with tempfile.TemporaryDirectory() as repo:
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

        run("init", "-q")
        first = commit("docs/a.md", "a")
        second = commit("desktop/a.cs", "a")
        desktop = {"desktop", "architecture", "smoke"}
        assert decide(repo, "push", first, False) == desktop
        assert decide(repo, "pull_request", first, False) == desktop
        # A push without a usable base runs everything.
        for base in ("", "0" * 40, "1" * 40):
            assert decide(repo, "push", base, False) == everything, base
        run("checkout", "-q", "-b", "side", first)
        side = commit("docs/b.md", "b")
        run("checkout", "-q", second)
        assert decide(repo, "push", side, False) == everything, "not an ancestor"
        assert decide(repo, "schedule", first, False) == everything
        assert decide(repo, "workflow_dispatch", "", False) == everything
        assert decide(repo, "push", first, True) == set()
        os.makedirs(os.path.join(repo, "docs"), exist_ok=True)
        run("mv", "desktop/a.cs", "docs/a.cs")
        run("commit", "-q", "-m", "move")
        assert decide(repo, "push", second, False) == desktop, "a moved file counts where it left"
    print("scope: self-test OK")


def main(argv):
    if argv == ["self-test"]:
        self_test()
    elif not argv:
        selected = decide(os.getcwd(), os.environ.get("EVENT_NAME", ""), os.environ.get("BASE_SHA", ""),
                          os.environ.get("DEDUP_HIT") == "true")
        print(*outputs(selected), sep="\n")
    else:
        sys.exit(__doc__)


main(sys.argv[1:])
