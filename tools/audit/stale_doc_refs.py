#!/usr/bin/env python3
"""Stale documentation reference finder (read-only).

Extracts backticked tokens (`like/this.cs`, `TypeName`, `Type.Member()`) from:
    AGENTS.md, README.md, docs/*.md, docs/adr/*.md, .claude/skills/**/*.md
and reports tokens that do not resolve in the repository at HEAD:

  * PATH   tokens (contain '/' or end in a known file extension) must match a
           git-tracked file or directory: repo-relative, doc-relative, or (for a
           bare file name) any tracked file with that basename.  Globs (`*`) and
           placeholders (`<name>`, `{x}`, `...`) are skipped.
  * SYMBOL tokens (PascalCase identifiers, optionally dotted / generic / called)
           must have their leading PascalCase identifier occur somewhere in a
           tracked *.cs file.  Symbols absent from the source may be external
           (Nalix, .NET), so they are reported in a separate section with the
           file:line of every mention.

History is listed under a heading of its own and is not a fault: a symbol named by an ADR that is past
"Proposed", by an execution prompt or by the archive was true when it was written. So are the paths of
execution prompts and the archive; a path in an ADR is kept correct.

With --instructions only AGENTS.md and the skills are checked, and strictly: every PascalCase
identifier must exist in the tree or be listed in EXTERNAL_NAMES, links and files named in shell
blocks must exist, front matter must be valid, and the skill table in AGENTS.md must list exactly
the skills that exist.  Untracked files count, so it can run before the commit.

Usage:  python3 -I tools/audit/stale_doc_refs.py [--repo PATH] [--instructions]
          --instructions   strict check of AGENTS.md and .claude/skills (exit 1 on any finding)
Stdlib only; makes no changes.  Exit code 1 if a PATH token is missing.
"""
from __future__ import annotations

import argparse
import fnmatch
import os
import re
import subprocess
import sys
from collections import defaultdict

EXTS = (".cs", ".csproj", ".json", ".md", ".props", ".targets", ".slnx", ".sln", ".py", ".sh", ".ps1",
        ".yml", ".yaml", ".txt", ".png", ".glsl", ".vert", ".frag", ".toml", ".xml", ".dll", ".cvg.json")
TICK_RE = re.compile(r"(?<!`)`([^`\n]+)`(?!`)")
FENCE_RE = re.compile(r"^\s*```")
IDENT_RE = re.compile(r"[A-Za-z_][A-Za-z0-9_]*")
SYMBOL_RE = re.compile(r"^@?([A-Z][A-Za-z0-9_]*)(?:<[^>]*>)?(?:\.[A-Za-z_][\w]*(?:<[^>]*>)?)*(?:\([^)]*\))?;?$")
# Well-known framework/external names that are never expected in repo source.
EXTERNAL_HINT = {"Span", "ReadOnlySpan", "Memory", "Task", "ValueTask", "List", "Dictionary", "HashSet", "String",
                 "StringBuilder", "ArrayPool", "Interlocked", "Volatile", "CancellationToken", "IDisposable",
                 "FluentAssertions", "NSubstitute", "Xunit", "Fact", "Theory", "TreatWarningsAsErrors", "Nullable",
                 "ImplicitUsings", "LangVersion", "README", "AGENTS", "SKILL", "TODO", "FrozenDictionary",
                 "ConcurrentDictionary", "Lazy", "Func", "Action", "Vector2", "MathF", "Math", "GC", "LINQ",
                 "IsAotCompatible", "IsTrimmable", "PublishAot", "ThreadStatic", "Obsolete", "Flags", "Enum",
                 "BenchmarkDotNet", "SocketAsyncEventArgs", "IValueTaskSource", "ResourceManager", "Infinity",
                 "Proposed", "Accepted", "Superseded", "Disconnected", "MethodUnderTest_Scenario_ExpectedBehavior"}


# Strict mode only: real names the instructions use that no tracked file contains, because they belong to Git,
# GitHub, .NET, Nalix or the prompt template. A name of Carbon's own code never belongs here.
EXTERNAL_NAMES = {"HasFlag", "Haiku", "Sonnet", "Verification"}
# Folders the instructions describe that exist only once something has been put into them.
ON_DEMAND = ("docs/execution", "resources/thirdparty", "artifacts", "deploy/.env")
# Files the docs name that exist only on a running or built installation: the player's mod list, a mod pack's icon, and
# the native OpenAL library that its package puts next to the app.
RUNTIME_FILES = {"mods/mods.json", "pack.png", "soft_oal.dll"}
# Records of what was planned or done: neither their paths nor their symbols are maintained.
RECORDS = ("docs/execution/", "docs/archive/")
INSTRUCTIONS = ("AGENTS.md", ".claude/skills")
SKILLS_DIR = ".claude/skills"
LINK_RE = re.compile(r"\]\(([^)#\s]+)(?:#[^)]*)?\)")
PASCAL_RE = re.compile(r"\b[A-Z][A-Za-z0-9]*[a-z][A-Za-z0-9]*\b")
COMMAND_FILE_RE = re.compile(r"(?:csproj|slnx|sh|py)$")


def git_ls(repo: str, *patterns: str) -> list[str]:
    out = subprocess.run(["git", "-C", repo, "ls-files", "-z", "--", *patterns],
                         check=True, capture_output=True).stdout.decode()
    return sorted(p for p in out.split("\0") if p)


def doc_files(repo: str) -> list[str]:
    return git_ls(repo, "AGENTS.md", "README.md", "docs/*.md", "docs/adr/*.md", ".claude/skills/*.md")


def keeps_old_names(doc: str, text: str) -> bool:
    """Whether a symbol that no longer exists is history in this document: a record, or a decided ADR."""
    if doc.startswith(RECORDS):
        return True
    head = "\n".join(text.splitlines()[:12])
    return doc.startswith("docs/adr/") and not re.search(r"Status\W*Proposed", head)


def tokens(text: str):
    in_fence = False
    for n, line in enumerate(text.splitlines(), 1):
        if FENCE_RE.match(line):
            in_fence = not in_fence
            continue
        if in_fence:
            continue
        for m in TICK_RE.finditer(line):
            yield n, m.group(1).strip()


def is_placeholder(tok: str) -> bool:
    return any(c in tok for c in "*<>{}$|") or "..." in tok or "…" in tok or " " in tok.strip()


def check_instructions(repo: str) -> int:
    """Strict check of AGENTS.md and the skills. Prints findings and returns the exit code."""
    listed = subprocess.run(["git", "-C", repo, "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
                            check=True, capture_output=True).stdout.decode()
    files = sorted({p for p in listed.split("\0") if p and os.path.isfile(os.path.join(repo, p))})
    docs = [p for p in files if p.startswith(INSTRUCTIONS) and p.endswith(".md")]
    known = set(files) | {"/".join(p.split("/")[:i]) for p in files for i in range(1, p.count("/") + 1)}
    known |= {d for d in ("wasm", "analyzer") if os.path.isdir(os.path.join(repo, d))}
    names = {part for p in known for part in p.split("/")}

    words: set[str] = set(EXTERNAL_HINT) | EXTERNAL_NAMES
    for p in files:
        if p not in docs and p.endswith((".cs", ".csproj", ".props", ".yml", ".sh", ".py", ".json", ".editorconfig")):
            if p == "tools/audit/stale_doc_refs.py" or p.startswith("resources/art/"):
                continue
            with open(os.path.join(repo, p), encoding="utf-8-sig", errors="replace") as handle:
                words.update(IDENT_RE.findall(handle.read()))
    words.update(part for n in names for part in re.split(r"[^A-Za-z0-9_]+", n))

    findings: list[str] = []
    checked = {"paths": 0, "links": 0, "names": 0, "command files": 0, "skills": 0}

    def exists(path: str, base: str = "") -> bool:
        path = path.rstrip("/").removeprefix("./")
        if path.startswith(ON_DEMAND):
            return True
        local = os.path.normpath(os.path.join(base, path)).replace("\\", "/")
        candidates = (path, local)
        if "*" in path:
            return any(fnmatch.fnmatchcase(k, c) or fnmatch.fnmatchcase(k, "*/" + c) for k in known for c in candidates)
        return any(c in known for c in candidates) or any(k.endswith("/" + path) for k in known)

    skills = {p.split("/")[2] for p in docs if p.startswith(SKILLS_DIR + "/")}
    for doc in docs:
        base = os.path.dirname(doc)
        text = open(os.path.join(repo, doc), encoding="utf-8").read()
        fence = ""
        for n, line in enumerate(text.splitlines(), 1):
            opened = re.match(r"\s*(`{3,})(\w*)", line)
            if opened:
                if not fence:
                    fence = opened.group(1)
                elif len(opened.group(1)) >= len(fence) and not opened.group(2):
                    fence = ""
                continue
            if fence:
                for tok in line.split():
                    if COMMAND_FILE_RE.search(tok) and "/" in tok and not is_placeholder(tok):
                        checked["command files"] += 1
                        if not exists(tok):
                            findings.append(f"{doc}:{n}: command names a missing file: {tok}")
                continue
            for target in LINK_RE.findall(line):
                if "://" not in target:
                    checked["links"] += 1
                    if not exists(target, base):
                        findings.append(f"{doc}:{n}: link target does not exist: {target}")
            for m in TICK_RE.finditer(line):
                tok = m.group(1).strip()
                plain = re.sub(r"<[^<>]*>|NNN", "*", tok)
                if re.fullmatch(r"\*?\.\w+", tok) or tok in skills:
                    continue
                is_path = " " not in tok and not tok.startswith(("<", "-", "[", "~", "http", "ppn-systems/", "origin/")) and (
                    plain.endswith(EXTS) or (plain.split("/")[0] in known and "/" in plain))
                if is_path:
                    checked["paths"] += 1
                    if not exists(plain, base):
                        findings.append(f"{doc}:{n}: path does not exist: {tok}")
                    continue
                for word in PASCAL_RE.findall(re.sub(r"<[^<>]*>", " ", tok)):
                    if len(word) < 4:
                        continue
                    checked["names"] += 1
                    partial = "*" in tok or "..." in tok
                    if word not in words and not (partial and any(word in w for w in words)):
                        findings.append(f"{doc}:{n}: `{tok}` names something not in the tree: {word}")

    for name in sorted(skills):
        rel = f"{SKILLS_DIR}/{name}/SKILL.md"
        if rel not in files:
            findings.append(f"{SKILLS_DIR}/{name}: no SKILL.md")
            continue
        checked["skills"] += 1
        text = open(os.path.join(repo, rel), encoding="utf-8").read()
        front = re.match(r"---\n(.*?)\n---\n", text, re.S)
        if not front:
            findings.append(f"{rel}: no front matter")
            continue
        declared = re.search(r"^name:\s*(\S+)\s*$", front.group(1), re.M)
        if not declared or declared.group(1) != name or not re.fullmatch(r"[a-z0-9]+(-[a-z0-9]+)*", name):
            findings.append(f"{rel}: name must equal the folder name")
        folded = re.search(r"^description:\s*>-\n((?:[ \t]+.*\n?)+)", front.group(1) + "\n", re.M)
        length = len(" ".join(folded.group(1).split())) if folded else 0
        if not 40 <= length <= 1024:
            findings.append(f"{rel}: description must be folded (>-) and 40 to 1024 characters, found {length}")

    agents = open(os.path.join(repo, "AGENTS.md"), encoding="utf-8").read()
    table = set(re.findall(r"^\|.*\| `([a-z0-9-]+)` \|$", agents, re.M))
    findings += [f"AGENTS.md: skill `{n}` has no row in the skills table" for n in sorted(skills - table)]
    findings += [f"AGENTS.md: the skills table names `{n}`, which does not exist" for n in sorted(table - skills)]
    # A checker that scanned nothing proves nothing.
    findings += [f"nothing to check: 0 {kind} found" for kind, count in checked.items() if count == 0]

    for finding in findings:
        print(finding)
    print(f"checked {len(docs)} files: " + ", ".join(f"{c} {k}" for k, c in checked.items()) + f"; {len(findings)} finding(s)")
    return 1 if findings else 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--repo", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
    ap.add_argument("--instructions", action="store_true", help="strict check of AGENTS.md and the skills only")
    a = ap.parse_args()
    repo = a.repo
    if a.instructions:
        return check_instructions(repo)

    tracked = git_ls(repo)
    tracked_set = set(tracked)
    dirs = {"/".join(p.split("/")[:i]) for p in tracked for i in range(1, p.count("/") + 1)}
    top_dirs = {p.split("/", 1)[0] for p in tracked if "/" in p} | {"wasm", "analyzer", "docs", "tools"}
    by_base = defaultdict(list)
    for p in tracked:
        by_base[os.path.basename(p)].append(p)
    idents: set[str] = set()
    for f in tracked:
        if f.endswith(".cs"):
            try:
                idents.update(IDENT_RE.findall(open(os.path.join(repo, f), encoding="utf-8-sig", errors="replace").read()))
            except OSError:
                pass

    missing_paths: list[str] = []
    old_paths: list[str] = []
    missing_symbols: dict[str, list[str]] = defaultdict(list)
    old_symbols: dict[str, list[str]] = defaultdict(list)
    for doc in doc_files(repo):
        text = open(os.path.join(repo, doc), encoding="utf-8", errors="replace").read()
        paths = old_paths if doc.startswith(RECORDS) else missing_paths
        symbols = old_symbols if keeps_old_names(doc, text) else missing_symbols
        ddir = os.path.dirname(doc)
        for line, tok in tokens(text):
            raw = tok.split(":")[0] if re.search(r":\d", tok) else tok  # strip file:line suffixes
            raw = raw.rstrip("/.,;")
            if not raw or raw.startswith(("http", "dotnet ", "git ", "-", "--")):
                continue
            base = raw.rsplit("/", 1)[-1]
            first = raw.split("/", 1)[0]
            has_ext = raw.endswith(EXTS) and not base.startswith(".")
            rooted = "/" in raw and (first in top_dirs or first.startswith("."))
            looks_path = (has_ext or rooted) and not raw.startswith("@")
            if looks_path:
                if raw.startswith(("~", "/")) or "=" in raw:
                    continue
                if is_placeholder(raw):
                    # Check the fixed prefix of a placeholder path, e.g. `engine/Systems/<Domain>/` -> engine/Systems.
                    cut = min([i for i in (raw.find(c) for c in "*<>{}$|") if i >= 0] or [len(raw)])
                    prefix = raw[:cut].rsplit("/", 1)[0] if "/" in raw[:cut] else ""
                    if prefix and "/" in prefix and prefix not in dirs and not any(d.endswith("/" + prefix) for d in dirs):
                        paths.append(f"{doc}:{line}  `{tok}` (prefix {prefix}/ missing)")
                    continue
                cand = raw[2:] if raw.startswith("./") else raw
                norm = os.path.normpath(os.path.join(ddir, cand)).replace("\\", "/")
                ok = (cand in tracked_set or cand in dirs or norm in tracked_set or norm in dirs
                      or ("/" not in cand and cand in by_base)
                      or any(p.endswith("/" + cand) for p in tracked) or any(d.endswith("/" + cand) for d in dirs))
                if not ok and cand not in RUNTIME_FILES:
                    paths.append(f"{doc}:{line}  `{tok}`")
                continue
            m = SYMBOL_RE.match(raw)
            if m and not is_placeholder(raw.split("(")[0]):
                head = m.group(1)
                if len(head) < 4 or head in EXTERNAL_HINT or head.isupper():
                    continue
                if not re.search(r"[a-z]", head) or not re.search(r"[A-Z].*[A-Z]|[a-z]", head[1:]):
                    continue
                if head not in idents:
                    symbols[head].append(f"{doc}:{line}")

    def print_symbols(found: dict[str, list[str]]) -> None:
        for sym in sorted(found):
            locs = found[sym]
            print(f"MISSING-SYMBOL {sym}  ({len(locs)}x) " + ", ".join(locs[:6]) + (" ..." if len(locs) > 6 else ""))

    print("== PATH references that do not exist at HEAD ==")
    for p in missing_paths:
        print("MISSING-PATH", p)
    print(f"missing paths: {len(missing_paths)}")
    print("\n== SYMBOL references not found in any tracked .cs (stale or external) ==")
    print_symbols(missing_symbols)
    print(f"missing symbols: {len(missing_symbols)}")
    print("\n== History: accepted ADRs, execution prompts and the archive (not faults) ==")
    for p in old_paths:
        print("OLD-PATH", p)
    print_symbols(old_symbols)
    print(f"old paths: {len(old_paths)}, old symbols: {len(old_symbols)}")
    return 1 if missing_paths else 0


if __name__ == "__main__":
    sys.exit(main())
