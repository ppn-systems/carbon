#!/usr/bin/env python3
"""Plan repository labels for a pull request from its metadata and changed files.

    python3 -I tools/ci/pr_labels.py plan <input.json>
    python3 -I tools/ci/pr_labels.py self-test

Uses only the Python standard library so it runs under `python3 -I` in CI without extra packages.
"""

import fnmatch
import glob
import json
import os
import re
import sys

PRIMARY_TYPES = (
    "feature",
    "bug",
    "performance",
    "refactor",
    "documentation",
    "test",
    "ci",
    "build",
    "dependencies",
    "chore",
    "revert",
)

LAYER_LABELS = (
    "layer:contracts",
    "layer:engine",
    "layer:graphics",
    "layer:server",
    "layer:app",
    "layer:desktop",
    "layer:resources",
    "layer:tools",
)

SIZE_LABELS = ("size:S", "size:M", "size:L", "size:XL")

AUTO_STRUCTURAL = ("adr", "schema", "exec")

STICKY_LABELS = (
    "blocked",
    "discussion",
    "duplicate",
    "wontfix",
    "breaking-change",
    "security",
    "owner-review",
)

ALL_KNOWN_LABELS = frozenset(PRIMARY_TYPES + LAYER_LABELS + SIZE_LABELS + AUTO_STRUCTURAL + STICKY_LABELS)

CONVENTIONAL_TITLE_RE = re.compile(r"^(?P<type>[A-Za-z]+)(?:\((?P<scope>[^)]*)\))?(?P<bang>!)?\s*:")
EXEC_TITLE_RE = re.compile(r"\[exec/\d+\]", re.IGNORECASE)
EXEC_BRANCH_RE = re.compile(r"^[a-z]+/\d+-", re.IGNORECASE)
HTML_COMMENT_RE = re.compile(r"<!--[\s\S]*?-->")
FENCED_CODE_RE = re.compile(r"```[\s\S]*?```")
CHECKED_LINE_RE = re.compile(r"^\s*-\s*\[[xX]\]\s*(.+)$", re.MULTILINE)
BACKTICK_TOKEN_RE = re.compile(r"`([a-z0-9:-]+)`")
BREAKING_BODY_RE = re.compile(r"(?m)^BREAKING[ -]CHANGE\s*:")

DOC_PATTERNS = (
    "docs/*",
    "*.md",
    "LICENSE",
    ".github/ISSUE_TEMPLATE/*",
    ".github/pull_request_template.md",
)
CI_PATTERNS = (
    ".github/workflows/*",
    ".github/actions/*",
    ".github/labels.yml",
    ".github/release-drafter.yml",
    "tools/ci/*",
)
DEPENDENCY_PATTERNS = (
    "Directory.Packages.props",
    "NuGet.config",
    ".github/dependabot.yml",
    "library/*",
)
BUILD_PATTERNS = (
    "Directory.Build.props",
    "global.json",
    ".editorconfig",
    ".dockerignore",
    "deploy/*",
    "script/*",
    "tools/installer/*",
    "*.slnx",
    "*.csproj",
)
BENCHMARK_PATTERNS = ("tools/benchmarks/*",)
TEST_PATTERNS = ("tests/*",)

SCHEMA_PATTERNS = (
    "server/Carbon.Application/Data/CarbonDatabase.cs",
    "server/Carbon.Application/Data/CarbonDatabaseContext.cs",
    "server/Carbon.Application/Data/Tables/*",
    "server/Carbon.Application/Data/DatabaseGuard.cs",
    "server/Carbon.Abstractions/Persistence/SchemaVersionException.cs",
)
SECURITY_PATTERNS = (
    ".github/workflows/security-*",
    "server/Carbon.Runtime/Security/*",
    "server/Carbon.Runtime/Identity/*",
)
OWNER_REVIEW_PATTERNS = (
    "contracts/*",
    "docs/adr/*",
    ".github/workflows/*",
    ".github/actions/*",
    ".github/CODEOWNERS",
    "server/Carbon.Host/*",
    "server/Carbon.Runtime/*",
    "Directory.Build.props",
    "Directory.Packages.props",
    "NuGet.config",
    "global.json",
    "*.csproj",
    "*.slnx",
    "library/*",
)

LOW_WEIGHT_PATTERNS = (
    "*.md",
    "resources/art/*",
    "tools/ci/test-seconds.json",
    "tests/server/Carbon.Host.Tests/Schema/*.txt",
)
MEDIUM_WEIGHT_PATTERNS = (
    "resources/config/*.json",
    "resources/localization/*",
    "resources/maps/*",
    "resources/ui/*",
    "resources/vfx/*",
)

LAYER_RULES = (
    ("layer:contracts", ("contracts/*", "tests/contracts/*"), ()),
    ("layer:engine", ("engine/*", "tests/engine/*"), ()),
    ("layer:graphics", ("graphics/*", "tests/graphics/*"), ()),
    ("layer:server", ("server/*", "tests/server/*", "deploy/*"), ()),
    ("layer:app", ("app/*",), ()),
    ("layer:desktop", ("desktop/*", "tests/desktop/*"), ()),
    ("layer:resources", ("resources/*",), ()),
    ("layer:tools", ("tools/*", "tests/tools/*"), ("tools/ci/*",)),
)


def matches(path, patterns):
    return any(fnmatch.fnmatchcase(path, pattern) for pattern in patterns)


def extract_paths(files):
    paths = []
    seen = set()
    for entry in files:
        for key in ("filename", "previous_filename"):
            value = (entry.get(key) or "").strip()
            if value and value not in seen:
                seen.add(value)
                paths.append(value)
    return paths


def strip_markdown_noise(body):
    cleaned = FENCED_CODE_RE.sub("", body or "")
    cleaned = HTML_COMMENT_RE.sub("", cleaned)
    return cleaned


def pure_file_type(paths):
    if not paths:
        return None
    if all(matches(p, DOC_PATTERNS) for p in paths):
        return "documentation"
    if all(matches(p, TEST_PATTERNS) for p in paths):
        return "test"
    if all(matches(p, CI_PATTERNS) or matches(p, DOC_PATTERNS) for p in paths) and any(
        matches(p, CI_PATTERNS) for p in paths
    ):
        return "ci"
    if all(matches(p, DEPENDENCY_PATTERNS) or matches(p, DOC_PATTERNS) for p in paths) and any(
        matches(p, DEPENDENCY_PATTERNS) for p in paths
    ):
        return "dependencies"
    if all(matches(p, BUILD_PATTERNS) or matches(p, DOC_PATTERNS) for p in paths) and any(
        matches(p, BUILD_PATTERNS) for p in paths
    ):
        return "build"
    if all(matches(p, BENCHMARK_PATTERNS) or matches(p, DOC_PATTERNS) for p in paths) and any(
        matches(p, BENCHMARK_PATTERNS) for p in paths
    ):
        return "performance"
    return None


def map_prefix_token(token, scope, paths):
    t = token.strip().lower()
    if t in ("feat", "feature"):
        return "feature", False
    if t in ("fix", "bug", "bugfix", "hotfix"):
        return "bug", False
    if t in ("perf", "performance"):
        return "performance", False
    if t == "refactor":
        return "refactor", False
    if t in ("docs", "doc"):
        return "documentation", False
    if t in ("test", "tests"):
        return "test", False
    if t == "ci":
        return "ci", False
    if t == "build":
        return "build", False
    if t == "deps":
        return "dependencies", False
    if t == "revert":
        return "revert", False
    if t in ("sec", "security"):
        return None, True
    if t == "chore":
        if (scope or "").strip().lower() == "deps":
            return "dependencies", False
        refined = pure_file_type(paths)
        if refined in ("documentation", "ci", "dependencies", "build", "test"):
            return refined, False
        return "chore", False
    return None, False


def detect_checked_boxes(cleaned_body, paths):
    primary = None
    has_breaking = False
    has_security = False
    for line_match in CHECKED_LINE_RE.finditer(cleaned_body):
        line_text = line_match.group(1)
        tokens = BACKTICK_TOKEN_RE.findall(line_text)
        if "breaking-change" in tokens:
            has_breaking = True
        if "security" in tokens:
            has_security = True
        if primary is None:
            if "ci" in tokens and "build" in tokens:
                primary = "ci" if any(p.startswith(".github/") or p.startswith("tools/ci/") for p in paths) else "build"
            else:
                for tok in tokens:
                    if tok in PRIMARY_TYPES:
                        primary = tok
                        break
    return primary, has_breaking, has_security


def detect_layers(paths):
    found = []
    for label, includes, excludes in LAYER_RULES:
        if any(matches(p, includes) and not matches(p, excludes) for p in paths):
            found.append(label)
    return found


def compute_weighted_lines(files):
    total = 0.0
    for entry in files:
        path = (entry.get("filename") or "").strip()
        lines = int(entry.get("additions") or 0) + int(entry.get("deletions") or 0)
        if matches(path, LOW_WEIGHT_PATTERNS):
            weight = 0.1
        elif matches(path, MEDIUM_WEIGHT_PATTERNS):
            weight = 0.25
        else:
            weight = 1.0
        total += weight * lines
    return int(round(total))


def size_label_for_lines(weighted):
    if weighted <= 80:
        return "size:S"
    if weighted <= 300:
        return "size:M"
    if weighted <= 800:
        return "size:L"
    return "size:XL"


def plan(pr_data):
    title = (pr_data.get("title") or "").strip()
    body = pr_data.get("body") or ""
    head_ref = (pr_data.get("head_ref") or "").strip()
    author = (pr_data.get("author") or "").strip()
    current_labels = list(pr_data.get("current_labels") or [])
    files = list(pr_data.get("files") or [])

    paths = extract_paths(files)
    cleaned_body = strip_markdown_noise(body)
    reasons = {}

    is_dependabot = author.lower() in ("dependabot[bot]", "app/dependabot", "dependabot") or head_ref.startswith(
        "dependabot/"
    )

    primary = None
    primary_reason = ""
    extra_primary_ci = False
    has_security = False
    has_breaking = False

    # 1. Revert
    title_match = CONVENTIONAL_TITLE_RE.match(title)
    if title.startswith('Revert "') or (title_match and title_match.group("type").lower() == "revert") or head_ref.startswith("revert/"):
        primary = "revert"
        primary_reason = "revert title or branch prefix"
    # 2. Dependabot
    elif is_dependabot:
        primary = "dependencies"
        primary_reason = "Dependabot PR"
        if any(p.startswith(".github/") for p in paths):
            extra_primary_ci = True
            reasons["ci"] = "Dependabot touches .github/"
    # 3. Conventional title
    elif title_match:
        t_type = title_match.group("type")
        t_scope = title_match.group("scope")
        if title_match.group("bang") == "!":
            has_breaking = True
            reasons["breaking-change"] = "conventional title `!` marker"
        mapped, sec_flag = map_prefix_token(t_type, t_scope, paths)
        if sec_flag:
            has_security = True
            reasons["security"] = f"title prefix `{t_type.lower()}`"
        elif mapped:
            primary = mapped
            primary_reason = f"title prefix `{t_type.lower()}`"
            if t_type.lower() == "chore" and mapped != "chore":
                primary_reason = f"title prefix `chore` refined to `{mapped}` from changed paths"

    # 4. Branch prefix fallback
    if primary is None and not has_security and "/" in head_ref:
        branch_prefix = head_ref.split("/", 1)[0]
        mapped, sec_flag = map_prefix_token(branch_prefix, None, paths)
        if sec_flag:
            has_security = True
            reasons["security"] = f"branch prefix `{branch_prefix}/`"
        elif mapped:
            primary = mapped
            primary_reason = f"branch prefix `{branch_prefix}/`"

    # 5. PR body checked boxes
    box_primary, box_breaking, box_security = detect_checked_boxes(cleaned_body, paths)
    if box_breaking and not has_breaking:
        has_breaking = True
        reasons["breaking-change"] = "checked box in PR body"
    if box_security and not has_security:
        has_security = True
        reasons["security"] = "checked box in PR body"
    if primary is None and box_primary is not None:
        primary = box_primary
        primary_reason = "checked box in PR body"

    # 6. Pure file-diff fallback
    if primary is None and not has_security:
        inferred = pure_file_type(paths)
        if inferred is not None:
            primary = inferred
            primary_reason = f"100% of changed files match `{inferred}` paths"

    if primary is not None:
        reasons[primary] = primary_reason

    # Breaking body marker
    if not has_breaking and BREAKING_BODY_RE.search(cleaned_body):
        has_breaking = True
        reasons["breaking-change"] = "`BREAKING CHANGE:` in PR body"

    # Security path detection
    sec_paths = [p for p in paths if matches(p, SECURITY_PATTERNS)]
    if sec_paths and not has_security:
        has_security = True
        reasons["security"] = f"touches security path `{sec_paths[0]}`"

    # Layers
    layers = detect_layers(paths)
    for layer in layers:
        reasons[layer] = f"changed files under `{layer.split(':', 1)[1]}/`"

    # Governance & structural
    structural = set()
    if EXEC_TITLE_RE.search(title) or EXEC_BRANCH_RE.match(head_ref):
        structural.add("exec")
        reasons["exec"] = "execution prompt PR (`[exec/N]`)"

    if any(matches(p, ("docs/adr/*",)) for p in paths):
        structural.add("adr")
        reasons["adr"] = "touches `docs/adr/`"

    if any(matches(p, SCHEMA_PATTERNS) for p in paths):
        structural.add("schema")
        reasons["schema"] = "touches persistence schema or schema snapshot"

    owner_paths = [p for p in paths if matches(p, OWNER_REVIEW_PATTERNS)]
    has_owner_review = False
    if owner_paths:
        has_owner_review = True
        reasons["owner-review"] = f"touches protected path `{owner_paths[0]}`"
    elif "schema" in structural:
        has_owner_review = True
        reasons["owner-review"] = "persistence schema change (ADR-119)"
    elif has_security:
        has_owner_review = True
        reasons["owner-review"] = "security-sensitive change"
    elif has_breaking:
        has_owner_review = True
        reasons["owner-review"] = "breaking change"

    # Weighted size
    weighted_lines = compute_weighted_lines(files)
    size_label = size_label_for_lines(weighted_lines) if files else None
    if size_label is not None:
        reasons[size_label] = f"{weighted_lines} weighted lines across {len(files)} file(s)"

    # Reconcile against current_labels
    current_set = set(current_labels)
    desired_set = set()

    # Preserve sticky labels already present + add newly detected sticky labels
    for lbl in current_labels:
        if lbl in STICKY_LABELS:
            desired_set.add(lbl)
            reasons.setdefault(lbl, "preserved sticky label")
    if has_breaking:
        desired_set.add("breaking-change")
    if has_security:
        desired_set.add("security")
    if has_owner_review:
        desired_set.add("owner-review")

    # Sync primary type
    if primary is not None:
        desired_set.add(primary)
        if extra_primary_ci:
            desired_set.add("ci")
    elif not has_security:
        for lbl in current_labels:
            if lbl in PRIMARY_TYPES:
                desired_set.add(lbl)
                reasons.setdefault(lbl, "preserved existing type label")

    # Sync layers, structural, and size
    desired_set.update(layers)
    desired_set.update(structural)
    if size_label is not None:
        desired_set.add(size_label)
    else:
        for lbl in current_labels:
            if lbl in SIZE_LABELS:
                desired_set.add(lbl)
                reasons.setdefault(lbl, "preserved size label (no file diff)")

    # Preserve unknown custom labels not managed by this tool
    for lbl in current_labels:
        if lbl not in ALL_KNOWN_LABELS:
            desired_set.add(lbl)
            reasons.setdefault(lbl, "preserved unmanaged label")

    ordered_all = PRIMARY_TYPES + LAYER_LABELS + AUTO_STRUCTURAL + SIZE_LABELS + STICKY_LABELS
    order_index = {lbl: idx for idx, lbl in enumerate(ordered_all)}
    desired = sorted(desired_set, key=lambda l: (order_index.get(l, 999), l))
    to_add = [l for l in desired if l not in current_set]
    to_remove = sorted(l for l in current_set if l not in desired_set)

    pr_num = pr_data.get("number", "?")
    lines = [
        f"### PR #{pr_num}: `{title}`",
        "",
        f"- **Weighted diff**: `{weighted_lines}` lines ({len(files)} file(s))",
        f"- **Add**: {', '.join(f'`{l}`' for l in to_add) if to_add else '_none_'}",
        f"- **Remove**: {', '.join(f'`{l}`' for l in to_remove) if to_remove else '_none_'}",
        "",
        "| Label | Reason |",
        "| :--- | :--- |",
    ]
    for l in desired:
        lines.append(f"| `{l}` | {reasons.get(l, 'applied')} |")
    if to_remove:
        for l in to_remove:
            lines.append(f"| ~~`{l}`~~ | removed (no longer matches PR signals) |")

    return {
        "desired": desired,
        "to_add": to_add,
        "to_remove": to_remove,
        "reasons": reasons,
        "weighted_lines": weighted_lines,
        "summary_markdown": "\n".join(lines),
    }


def _repo_root():
    return os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def _verify_repo_label_sync():
    root = _repo_root()
    labels_path = os.path.join(root, ".github", "labels.yml")
    with open(labels_path, encoding="utf-8") as f:
        yml_labels = set(re.findall(r'^-\s+name:\s*"([^"]+)"\s*$', f.read(), re.MULTILINE))

    assert yml_labels == ALL_KNOWN_LABELS, (
        f".github/labels.yml mismatch with pr_labels.py: "
        f"only_in_yml={sorted(yml_labels - ALL_KNOWN_LABELS)}, "
        f"only_in_script={sorted(ALL_KNOWN_LABELS - yml_labels)}"
    )

    # release-drafter.yml (v8)
    drafter_path = os.path.join(root, ".github", "release-drafter.yml")
    drafter_labels = []
    with open(drafter_path, encoding="utf-8") as f:
        in_labels = False
        labels_indent = 0
        for line in f:
            stripped = line.strip()
            indent = len(line) - len(line.lstrip())
            if stripped.startswith(("change-template:", "pr-template:")):
                for legacy in ("$TITLE", "$NUMBER", "@$AUTHOR"):
                    assert legacy not in stripped, f"release-drafter.yml uses legacy v7 placeholder '{legacy}' in {stripped}"
            single = re.match(r"^(?:-\s+)?label:\s*['\"]([^'\"]+)['\"]", stripped)
            if single:
                drafter_labels.append(single.group(1))
                in_labels = False
                continue
            if re.match(r"^(?:-\s+)?labels:\s*$", stripped):
                in_labels = True
                labels_indent = indent
                continue
            if in_labels:
                m = re.match(r"^-\s+['\"]([^'\"]+)['\"]", stripped)
                if m and indent >= labels_indent:
                    drafter_labels.append(m.group(1))
                elif stripped and not stripped.startswith("#"):
                    in_labels = False
    assert len(drafter_labels) >= 10, f"Expected >= 10 labels in release-drafter.yml, found {len(drafter_labels)}"
    for lbl in drafter_labels:
        assert lbl in yml_labels, f"release-drafter.yml references unknown label '{lbl}'"

    # dependabot.yml
    dep_path = os.path.join(root, ".github", "dependabot.yml")
    with open(dep_path, encoding="utf-8") as f:
        in_labels = False
        for line in f:
            stripped = line.strip()
            if stripped == "labels:":
                in_labels = True
                continue
            if in_labels:
                m = re.match(r'^-\s+["\']([^"\']+)["\']', stripped)
                if m:
                    assert m.group(1) in yml_labels, f"dependabot.yml references unknown label '{m.group(1)}'"
                elif stripped and not stripped.startswith("#"):
                    in_labels = False

    # ISSUE_TEMPLATE/*.md
    for tpl_path in glob.glob(os.path.join(root, ".github", "ISSUE_TEMPLATE", "*.md")):
        with open(tpl_path, encoding="utf-8") as f:
            for line in f:
                m = re.match(r'^labels:\s*"([^"]+)"', line.strip())
                if m:
                    for lbl in (s.strip() for s in m.group(1).split(",")):
                        assert lbl in yml_labels, f"{os.path.basename(tpl_path)} references unknown label '{lbl}'"

    # pull_request_template.md (only the Type of Change section lists label tokens)
    pr_tpl_path = os.path.join(root, ".github", "pull_request_template.md")
    with open(pr_tpl_path, encoding="utf-8") as f:
        in_type_section = False
        for line in f:
            stripped = line.strip()
            if stripped == "## Type of Change":
                in_type_section = True
                continue
            if in_type_section and stripped.startswith("## "):
                break
            if in_type_section and line.lstrip().startswith("- ["):
                for tok in BACKTICK_TOKEN_RE.findall(line):
                    assert tok in yml_labels, f"pull_request_template.md references unknown label '{tok}'"


def self_test():
    _verify_repo_label_sync()

    # 1. Feature PR with tests and docs: primary must stay `feature` only (no `test` or `documentation` noise)
    res = plan(
        {
            "number": 867,
            "title": "feat(world): after the banner falls [exec/378]",
            "body": "## Summary\nAdds banner logic.",
            "head_ref": "feat/378-banner",
            "author": "agent",
            "current_labels": [],
            "files": [
                {"filename": "engine/Carbon.World/Banner.cs", "additions": 100, "deletions": 20},
                {"filename": "tests/engine/Carbon.World.Tests/BannerTests.cs", "additions": 50, "deletions": 0},
                {"filename": "docs/technical/architecture.md", "additions": 40, "deletions": 0},
            ],
        }
    )
    assert res["desired"] == ["feature", "layer:engine", "exec", "size:M"], res
    assert res["weighted_lines"] == 174

    # 2. Pure test PR without conventional title
    res = plan(
        {
            "number": 10,
            "title": "Add coverage for crafting",
            "body": "",
            "head_ref": "add-crafting-tests",
            "author": "dev",
            "current_labels": [],
            "files": [
                {"filename": "tests/server/Carbon.Host.Tests/CraftingTests.cs", "additions": 40, "deletions": 5},
            ],
        }
    )
    assert res["desired"] == ["test", "layer:server", "size:S"], res

    # 3. Pure docs PR + ADR triggers adr + owner-review
    res = plan(
        {
            "number": 11,
            "title": "chore(adr): record ADR-119",
            "body": "",
            "head_ref": "chore/adr-119",
            "author": "dev",
            "current_labels": [],
            "files": [
                {"filename": "docs/adr/ADR-119-no-readers-for-old-data.md", "additions": 120, "deletions": 0},
            ],
        }
    )
    assert res["desired"] == ["documentation", "adr", "size:S", "owner-review"], res

    # 4. Dependabot PR touching .github/workflows -> dependencies + ci + owner-review (no `major`)
    res = plan(
        {
            "number": 12,
            "title": "ci(deps): bump actions/checkout from 6 to 7",
            "body": "",
            "head_ref": "dependabot/github_actions/actions/checkout-7",
            "author": "dependabot[bot]",
            "current_labels": ["dependencies", "ci"],
            "files": [
                {"filename": ".github/workflows/ci.yml", "additions": 2, "deletions": 2},
            ],
        }
    )
    assert res["desired"] == ["ci", "dependencies", "size:S", "owner-review"], res
    assert res["to_add"] == ["size:S", "owner-review"], res

    # 5. Persistence schema change + rename from contracts -> schema + owner-review + layer:contracts + layer:server
    res = plan(
        {
            "number": 13,
            "title": "refactor(server)!: raise schema version",
            "body": "<!-- - [x] `bug` -->\n```\nBREAKING CHANGE: ignored in code block\n```",
            "head_ref": "refactor/schema-v5",
            "author": "dev",
            "current_labels": ["chore", "layer:desktop", "blocked"],
            "files": [
                {
                    "filename": "server/Carbon.Application/Data/CarbonDatabase.cs",
                    "additions": 5,
                    "deletions": 5,
                },
                {
                    "filename": "tests/server/Carbon.Host.Tests/Schema/expected.txt",
                    "additions": 200,
                    "deletions": 100,
                },
                {
                    "filename": "engine/Carbon.Maps/Moved.cs",
                    "previous_filename": "contracts/Carbon.Contracts/Old.cs",
                    "additions": 10,
                    "deletions": 0,
                },
            ],
        }
    )
    assert set(res["desired"]) == {
        "refactor",
        "layer:contracts",
        "layer:engine",
        "layer:server",
        "schema",
        "size:S",
        "blocked",
        "breaking-change",
        "owner-review",
    }, res
    assert set(res["to_remove"]) == {"chore", "layer:desktop"}, res

    # 6. Checkbox override when title & branch are non-conventional
    res = plan(
        {
            "number": 14,
            "title": "Update login flow",
            "body": "- [x] Security (`security`)\n- [x] Bug fix (`bug`)",
            "head_ref": "login-work",
            "author": "dev",
            "current_labels": [],
            "files": [
                {"filename": "desktop/Carbon.Desktop/Login.cs", "additions": 900, "deletions": 10},
            ],
        }
    )
    assert res["desired"] == ["bug", "layer:desktop", "size:XL", "security", "owner-review"], res

    assert "layer:app" in plan(
        {"number": 14, "title": "fix: a bar", "files": [{"filename": "app/Carbon.App.Hud/Bar.cs", "additions": 1, "deletions": 0}]}
    )["desired"]

    # 7. Resources weighting: 1000 lines of vector art = 100 weighted -> size:M, layer:resources
    res = plan(
        {
            "number": 15,
            "title": "chore(art): add gem vectors",
            "body": "",
            "head_ref": "chore/gem-art",
            "author": "dev",
            "current_labels": [],
            "files": [
                {"filename": "resources/art/gems.svg", "additions": 1000, "deletions": 0},
            ],
        }
    )
    assert res["desired"] == ["chore", "layer:resources", "size:M"], res

    # 8. Revert PR
    res = plan(
        {
            "number": 16,
            "title": 'Revert "feat(engine): broken tick"',
            "body": "",
            "head_ref": "revert-800-feat/tick",
            "author": "dev",
            "current_labels": ["feature"],
            "files": [{"filename": "engine/Tick.cs", "additions": 3, "deletions": 3}],
        }
    )
    assert res["desired"] == ["revert", "layer:engine", "size:S"], res
    assert res["to_remove"] == ["feature"], res

    print("pr_labels: self-test OK")


def main(argv):
    if argv == ["self-test"]:
        self_test()
    elif len(argv) == 2 and argv[0] == "plan":
        with open(argv[1], encoding="utf-8") as f:
            data = json.load(f)
        print(json.dumps(plan(data), ensure_ascii=False))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main(sys.argv[1:])
