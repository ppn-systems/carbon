#!/usr/bin/env python3
"""History report of the records, and the strict check of the agent instructions (read-only).

What a living document names is checked by the architecture suite (LivingDocumentTests). This script does the rest.

Without arguments it lists what the records (ADRs, execution prompts, the archive) name that is not in the tree any
more: paths, and PascalCase names that no tracked *.cs file holds. That is history, not a fault, so it exits 0.

With --instructions it checks AGENTS.md and the skills for what the guard does not: every file named in a shell block
exists, every skill has valid front matter, and the skill table in AGENTS.md lists exactly the skills that exist.
Untracked files count, so it can run before the commit.

Usage:  python3 -I tools/audit/stale_doc_refs.py [--repo PATH] [--instructions]
          --instructions   strict check of AGENTS.md and .claude/skills (exit 1 on any finding)
Stdlib only; makes no changes.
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
# Folders the instructions describe that exist only once something has been put into them.
ON_DEMAND = ("docs/execution", "resources/thirdparty", "artifacts", "deploy/.env")
RECORDS = ("docs/execution", "docs/archive", "docs/adr")
INSTRUCTIONS = ("AGENTS.md", ".claude/skills")
SKILLS_DIR = ".claude/skills"
COMMAND_FILE_RE = re.compile(r"(?:csproj|slnx|sh|py)$")


def git_ls(repo: str, *patterns: str) -> list[str]:
    out = subprocess.run(["git", "-C", repo, "ls-files", "-z", "--", *patterns],
                         check=True, capture_output=True).stdout.decode()
    return sorted(p for p in out.split("\0") if p)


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
    findings: list[str] = []
    checked = {"command files": 0, "skills": 0}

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


def history(repo: str) -> int:
    """Lists what the records name that is not in the tree. A report, never a failure."""
    tracked = git_ls(repo)
    known = set(tracked) | {"/".join(p.split("/")[:i]) for p in tracked for i in range(1, p.count("/") + 1)}
    tops = {p.split("/", 1)[0] for p in tracked if "/" in p}
    idents: set[str] = set()
    for f in tracked:
        if f.endswith(".cs"):
            with open(os.path.join(repo, f), encoding="utf-8-sig", errors="replace") as handle:
                idents.update(IDENT_RE.findall(handle.read()))

    paths: list[str] = []
    symbols: dict[str, list[str]] = defaultdict(list)
    for doc in git_ls(repo, *(f"{r}/*.md" for r in RECORDS)):
        with open(os.path.join(repo, doc), encoding="utf-8", errors="replace") as handle:
            text = handle.read()
        for line, tok in tokens(text):
            raw = re.sub(r":\d+.*$", "", tok).rstrip("/.,;")
            if not raw or is_placeholder(raw):
                continue
            if "/" in raw and raw.split("/", 1)[0] in tops:
                if raw not in known:
                    paths.append(f"{doc}:{line}  `{tok}`")
                continue
            m = SYMBOL_RE.match(raw)
            if m and not raw.endswith(EXTS) and re.search(r"[a-z]", m.group(1)) and len(m.group(1)) >= 4:
                if m.group(1) not in idents:
                    symbols[m.group(1)].append(f"{doc}:{line}")

    print("== History: what ADRs, execution prompts and the archive name that is gone (not faults) ==")
    for p in paths:
        print("OLD-PATH", p)
    for sym in sorted(symbols):
        locs = symbols[sym]
        print(f"OLD-SYMBOL {sym}  ({len(locs)}x) " + ", ".join(locs[:6]) + (" ..." if len(locs) > 6 else ""))
    print(f"old paths: {len(paths)}, old symbols: {len(symbols)}")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--repo", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
    ap.add_argument("--instructions", action="store_true", help="strict check of AGENTS.md and the skills only")
    a = ap.parse_args()
    return check_instructions(a.repo) if a.instructions else history(a.repo)


if __name__ == "__main__":
    sys.exit(main())
