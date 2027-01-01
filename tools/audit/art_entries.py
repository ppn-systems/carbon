#!/usr/bin/env python3
"""Dead-data audit: vector art (resources/art) versus the game data that selects it.

Run (read-only, standard library only):

    python3 -I tools/audit/art_entries.py            # markdown report
    python3 -I tools/audit/art_entries.py --tsv
    python3 -I tools/audit/art_entries.py --root /path/to/carbon

The client (``CarbonVectorArtLibrary``) loads only what ``resources/art/catalog.cvg.json``,
``resources/art/mounts/catalog.cvg.json`` and ``resources/art/boats/catalog.cvg.json`` list and looks art up by a numeric key, never by file name:

=========== ======================== ==========================================================
section     lookup key               source of live keys
=========== ======================== ==========================================================
characters  ``preset``               every preset in the catalog (no other source; listed only)
monsters    ``archetypeId``          ``resources/config/monsters.json`` ``monsters[].archetypeId``
npcs        ``archetypeId``          ``resources/config/npcs.json`` ``npcs[].archetypeId`` (and ``code``)
items       ``itemId``               ``resources/config/items.json`` ``items[].id`` (and ``code``)
props       ``propType``             ``enum MapPropKind`` (``None`` excluded)
biomes      ``biomeId``              ``enum BiomeKind``
structures  ``structureType``        ``enum StructureKind`` (``None`` excluded)
uiIcons     ``id`` (string)          ``TryGetUiIcon("x")`` literals + ``status_effects.json`` ``effects[].icon``
houses      ``id`` (string)          no key in the game data: every listed thing is used
mounts      ``itemId``               ``items.json`` ``items[]`` with a ``mountSpeed`` (second catalogue)
boats       ``itemId``               ``items.json`` ``items[]`` with a ``boatSpeed`` (third catalogue)
=========== ======================== ==========================================================

Findings
--------
* ``orphan-file``     a ``.cvg.json`` that no catalog entry, other art file or C# literal names (never loaded).
* ``missing-file``    a catalog entry whose ``file`` does not exist.
* ``dead-entry``      a catalog entry whose key no live data produces (art never shown).
* ``no-art``          a live key with no catalog entry (client falls back: default rig / no icon).
* ``id-mismatch``     catalog string ``id`` differs from the data's name for the same key (art drawn for the wrong
                      thing, or a stale name).
* ``unread-field``    a catalog entry field whose DTO property is never read outside ``CvgJsonModels.cs``.
* ``no-arrival``      a monster rig whose ``arrival`` is missing or not one of the four ways (the client refuses it).
* ``no-build``        a hero or monster rig that names no build the catalogue lists (ADR-179; the client refuses it).
"""

from __future__ import annotations

import argparse
import glob
import json
import os
import re
import sys


def snake(name: str) -> str:
    return re.sub(r"(?<!^)(?<! )(?=[A-Z])", "_", name).replace(" ", "_").lower()


def parse_enum(text: str, enum: str) -> dict[int, str]:
    m = re.search(r"enum\s+" + enum + r"\b[^{]*\{(.*?)\}", text, re.S)
    out: dict[int, str] = {}
    if not m:
        return out
    body = re.sub(r"//[^\n]*|/\*.*?\*/|\[[^\]]*\]", "", m.group(1), flags=re.S)
    value = -1
    for part in body.split(","):
        part = part.strip()
        if not part:
            continue
        mm = re.match(r"(\w+)\s*(?:=\s*(\d+))?", part)
        if not mm:
            continue
        value = int(mm.group(2)) if mm.group(2) else value + 1
        out[value] = mm.group(1)
    return out


def read_cs(root: str, dirs=("engine", "app", "desktop", "graphics", "server", "contracts", "wasm")) -> dict[str, str]:
    out: dict[str, str] = {}
    for d in dirs:
        base = os.path.join(root, d)
        if not os.path.isdir(base):
            continue
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [x for x in dirnames if x not in ("obj", "bin")]
            for f in filenames:
                if f.endswith(".cs") and not f.endswith((".g.cs", ".Designer.cs")):
                    p = os.path.join(dirpath, f)
                    rel = os.path.relpath(p, root).replace(os.sep, "/")
                    with open(p, encoding="utf-8", errors="replace") as fh:
                        out[rel] = fh.read()
    return out


def snake_lower(name: str) -> str:
    """CvgCatalogDto property name → catalog JSON key (camelCase): ``UiIcons`` → ``uiIcons``."""
    return name[0].lower() + name[1:]


def enclosing_block_end(text: str, idx: int) -> int:
    """Index of the ``}`` closing the block that contains ``idx``."""
    depth = 0
    for i in range(idx, len(text)):
        if text[i] == "{":
            depth += 1
        elif text[i] == "}":
            if depth == 0:
                return i
            depth -= 1
    return len(text)


def _split_args(arg_text: str) -> list[str]:
    """Split a C# argument or parameter list at top-level commas."""
    args: list[str] = []
    depth = 0
    in_str = False
    escape = False
    start = 0
    for i, ch in enumerate(arg_text):
        if in_str:
            if escape:
                escape = False
            elif ch == "\\":
                escape = True
            elif ch == '"':
                in_str = False
            continue
        if ch == '"':
            in_str = True
        elif ch in "([":
            depth += 1
        elif ch in ")]":
            depth -= 1
        elif ch == "," and depth == 0:
            args.append(arg_text[start:i].strip())
            start = i + 1
    tail = arg_text[start:].strip()
    if tail:
        args.append(tail)
    return args


def _collect_ui_icons(sources: dict[str, str], cfg: str) -> dict[str, str]:
    """Collect live uiIcons ids from TryGetUiIcon (direct, helper-forwarded, const/helper-returned) and status_effects.json."""
    icons: dict[str, str] = {}
    for rel, text in sources.items():
        for name in re.findall(r'TryGetUiIcon\(\s*"(\w+)"', text):
            icons[name] = rel

    method_decl_re = re.compile(
        r"(?:private|internal|public|protected)\s+(?:static\s+)?[\w<>\[\]?.,()\s]+\s+(\w+)\s*\(([^)]*)\)\s*\{"
    )
    for rel, text in sources.items():
        if "TryGetUiIcon" not in text:
            continue
        consts = dict(re.findall(r'\bconst\s+string\s+(\w+)\s*=\s*"(\w+)"', text))
        for m in method_decl_re.finditer(text):
            mname = m.group(1)
            params = _split_args(m.group(2))
            str_params = []
            for idx, p in enumerate(params):
                pm = re.search(r"\bstring\??\s+(\w+)\b", p)
                if pm:
                    str_params.append((idx, pm.group(1)))
            if not str_params:
                continue
            body_start = m.end() - 1
            body_end = enclosing_block_end(text, body_start + 1)
            body = text[body_start:body_end]
            for idx, pname in str_params:
                if not re.search(r"\bTryGetUiIcon\(\s*" + re.escape(pname) + r"\s*,", body):
                    continue
                for call in re.finditer(r"\b" + re.escape(mname) + r"\s*\(", text):
                    if call.start() == m.start(1):
                        continue
                    depth = 1
                    i = call.end()
                    in_str = False
                    esc = False
                    while i < len(text) and depth > 0:
                        c = text[i]
                        if in_str:
                            if esc:
                                esc = False
                            elif c == "\\":
                                esc = True
                            elif c == '"':
                                in_str = False
                        elif c == '"':
                            in_str = True
                        elif c == "(":
                            depth += 1
                        elif c == ")":
                            depth -= 1
                        i += 1
                    call_args = _split_args(text[call.end():i - 1])
                    if idx < len(call_args):
                        arg = call_args[idx]
                        lm = re.fullmatch(r'"(\w+)"', arg)
                        if lm:
                            icons[lm.group(1)] = rel
                        elif arg in consts:
                            icons[consts[arg]] = rel

        for m in method_decl_re.finditer(text):
            body_start = m.end() - 1
            body_end = enclosing_block_end(text, body_start + 1)
            body = text[body_start:body_end]
            if not re.search(r"\bTryGetUiIcon\(\s*[A-Za-z_]\w*\s*,", body):
                continue
            for cname, cval in consts.items():
                if re.search(r"\b" + re.escape(cname) + r"\b", body):
                    icons[cval] = rel
            for hm in re.finditer(
                r"(?:private|internal|public|protected)\s+static\s+string\??\s+(\w+)\s*\([^)]*\)\s*(?:=>([^;]+);|\{)",
                text,
            ):
                hname = hm.group(1)
                if not re.search(r"\b" + re.escape(hname) + r"\s*\(", body):
                    continue
                if hm.group(2) is not None:
                    hbody = hm.group(2)
                else:
                    hend = enclosing_block_end(text, hm.end())
                    hbody = text[hm.end():hend]
                for lit in re.findall(r'"(\w+)"', hbody):
                    icons[lit] = rel
                for cname, cval in consts.items():
                    if re.search(r"\b" + re.escape(cname) + r"\b", hbody):
                        icons[cval] = rel

    with open(os.path.join(cfg, "status_effects.json"), encoding="utf-8") as fh:
        for e in json.load(fh).get("effects", []):
            if e.get("icon"):
                icons[e["icon"]] = "resources/config/status_effects.json"
    return icons


def find_text(sources: dict[str, str], needle: str) -> str:
    for rel, text in sources.items():
        if needle in text:
            return rel
    return ""


ARRIVALS = ("rise", "leap", "gather", "burn")


def arrival_findings(root: str) -> list[tuple[str, str, str, str, str]]:
    """Every monster rig of the catalogue names one of the four ways to arrive (ADR-134)."""
    art = os.path.join(root, "resources", "art")
    with open(os.path.join(art, "catalog.cvg.json"), encoding="utf-8") as fh:
        entries = json.load(fh)["monsters"]
    rows = []
    for entry in entries:
        path = os.path.join(art, entry["file"])
        if not os.path.isfile(path):
            continue
        with open(path, encoding="utf-8") as fh:
            way = json.load(fh).get("arrival")
        if way not in ARRIVALS:
            rows.append(("no-arrival", "monsters", entry.get("id", entry["file"]), f"resources/art/{entry['file']}",
                         f"arrival {way!r} is not one of {', '.join(ARRIVALS)}"))
    return rows


def build_findings(root: str) -> list[tuple[str, str, str, str, str]]:
    """Every hero and monster rig of the catalogue names one of the builds it lists (ADR-179)."""
    art = os.path.join(root, "resources", "art")
    with open(os.path.join(art, "catalog.cvg.json"), encoding="utf-8") as fh:
        catalog = json.load(fh)
    builds = [entry["id"] for entry in catalog.get("builds", [])]
    rows = []
    for section in ("characters", "monsters"):
        for entry in catalog[section]:
            path = os.path.join(art, entry["file"])
            if not os.path.isfile(path):
                continue
            with open(path, encoding="utf-8") as fh:
                build = json.load(fh).get("build")
            if build not in builds:
                rows.append(("no-build", section, entry.get("id", entry["file"]), f"resources/art/{entry['file']}",
                             f"build {build!r} is not one of {', '.join(builds)}"))
    return rows


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="Vector art dead-data audit")
    ap.add_argument("--root", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..")))
    ap.add_argument("--tsv", action="store_true")
    args = ap.parse_args()
    root = args.root
    art = os.path.join(root, "resources", "art")
    cfg = os.path.join(root, "resources", "config")
    with open(os.path.join(art, "catalog.cvg.json"), encoding="utf-8") as fh:
        catalog = json.load(fh)
    sources = read_cs(root)
    all_cs = "\n".join(sources.values())
    rows: list[tuple[str, str, str, str, str]] = []  # kind, section, item, where, evidence

    def enum_from(file_hint: str, enum: str) -> tuple[dict[int, str], str]:
        for rel, text in sources.items():
            if re.search(r"enum\s+" + enum + r"\b", text):
                return parse_enum(text, enum), rel
        return {}, "?"

    live: dict[str, dict[object, str]] = {}
    live_where: dict[str, str] = {}
    with open(os.path.join(cfg, "monsters.json"), encoding="utf-8") as fh:
        live["monsters"] = {m["archetypeId"]: m["id"] for m in json.load(fh)["monsters"]}
    live_where["monsters"] = "resources/config/monsters.json"
    with open(os.path.join(cfg, "items.json"), encoding="utf-8") as fh:
        live["items"] = {i["id"]: i["code"] for i in json.load(fh)["items"]}
    live_where["items"] = "resources/config/items.json"
    with open(os.path.join(cfg, "npcs.json"), encoding="utf-8") as fh:
        live["npcs"] = {n["archetypeId"]: n["code"] for n in json.load(fh)["npcs"]}
    live_where["npcs"] = "resources/config/npcs.json"
    for section, enum in (("props", "MapPropKind"), ("biomes", "BiomeKind"), ("structures", "StructureKind")):
        values, rel = enum_from("", enum)
        live[section] = {k: snake(v) for k, v in values.items() if v != "None"}
        live_where[section] = rel
    icons = _collect_ui_icons(sources, cfg)
    live["uiIcons"] = {k: k for k in icons}
    live_where["uiIcons"] = "TryGetUiIcon + status_effects.json"

    key_field = {"characters": "file", "monsters": "archetypeId", "npcs": "archetypeId", "items": "itemId",
                 "props": "propType", "biomes": "biomeId", "structures": "structureType", "uiIcons": "id"}
    referenced_files: set[str] = set()
    for section, entries in catalog.items():
        if isinstance(entries, dict) and "file" in entries:
            f = entries.get("file", "")
            if f:
                referenced_files.add(f.replace("\\", "/"))
                if not os.path.exists(os.path.join(art, f)):
                    rows.append(("missing-file", section, str(entries.get("id", "?")),
                                 f"catalog.cvg.json → {f}", "file not on disk"))
            continue
        if not isinstance(entries, list):
            continue
        kf = key_field.get(section)
        seen_keys = set()
        for e in entries:
            f = e.get("file", "")
            referenced_files.add(f.replace("\\", "/"))
            label = f"{e.get('id', '?')} ({kf}={e.get(kf)})"
            if f and not os.path.exists(os.path.join(art, f)):
                rows.append(("missing-file", section, label, f"catalog.cvg.json → {f}", "file not on disk"))
            if section not in live or kf is None:
                continue
            key = e.get(kf)
            seen_keys.add(key)
            data = live[section]
            if key not in data:
                rows.append(("dead-entry", section, label, f"resources/art/{f}",
                             f"no {kf} {key} in {live_where[section]}"))
            elif section != "uiIcons" and data[key] != e.get("id"):
                rows.append(("id-mismatch", section, label, live_where[section],
                             f"data name for {kf} {key} is '{data[key]}', art id is '{e.get('id')}'"))
        if section in live:
            for key, name in sorted(live[section].items(), key=lambda kv: str(kv[0])):
                if key not in seen_keys:
                    rows.append(("no-art", section, f"{name} ({kf}={key})", live_where[section],
                                 "no catalog.cvg.json entry; client falls back"))

    for folder, speed, doing in (("mounts", "mountSpeed", "rider is drawn on foot"),
                                 ("boats", "boatSpeed", "sailor is drawn without a boat")):
        with open(os.path.join(art, folder, "catalog.cvg.json"), encoding="utf-8") as fh:
            entries_of = json.load(fh)[folder]
        with open(os.path.join(cfg, "items.json"), encoding="utf-8") as fh:
            ridden = {i["id"]: i["code"] for i in json.load(fh)["items"] if i.get(speed, 0) > 0}
        referenced_files.add(f"{folder}/catalog.cvg.json")
        for e in entries_of:
            label = f"{e.get('id', '?')} (itemId={e.get('itemId')})"
            for f in (e.get("file", ""), e.get("frontFile", "")):
                referenced_files.add(f.replace("\\", "/"))
                if not f or not os.path.exists(os.path.join(art, f)):
                    rows.append(("missing-file", folder, label, f"{folder}/catalog.cvg.json → {f}", "file not on disk"))
            if e.get("itemId") not in ridden:
                rows.append(("dead-entry", folder, label, f"resources/art/{folder}", f"no item with a {speed} has this id"))
            elif ridden[e["itemId"]] != e.get("id"):
                rows.append(("id-mismatch", folder, label, "resources/config/items.json",
                             f"data name is '{ridden[e['itemId']]}', art id is '{e.get('id')}'"))
        for key, name in sorted(ridden.items()):
            if all(e.get("itemId") != key for e in entries_of):
                rows.append(("no-art", folder, f"{name} (itemId={key})", "resources/config/items.json",
                             f"no {folder}/catalog.cvg.json entry; {doing}"))

    for p in sorted(glob.glob(os.path.join(art, "**", "*.cvg.json"), recursive=True)):
        rel = os.path.relpath(p, art).replace(os.sep, "/")
        if rel == "catalog.cvg.json" or rel in referenced_files:
            continue
        stem = os.path.basename(rel)[: -len(".cvg.json")]
        hit = find_text(sources, os.path.basename(rel)) or find_text(sources, f'"{stem}"')
        rows.append(("orphan-file", rel.split("/")[0], stem, f"resources/art/{rel}",
                     f"not in catalog; C# mention: {hit or 'none'}"))

    # Catalog entry fields the loader never reads. Reads are scoped per section: the DTO type of each
    # CvgCatalogDto list property, and variables declared with that type (``CvgItemCatalogDto entry = ...``).
    models = next((r for r in sources if r.endswith("CvgJsonModels.cs")), "")
    section_type = dict((snake_lower(n), t) for t, n in
                        re.findall(r"public\s+List<(\w+)>\s+(\w+)\s*\{", sources.get(models, "")))
    for section, entries in catalog.items():
        if not isinstance(entries, list) or section not in section_type:
            continue
        dto = section_type[section]
        regions: list[str] = []
        for rel, text in sources.items():
            if rel == models:
                continue
            for m in re.finditer(r"\b" + dto + r"\??\s+(\w+)\s*(?:=|in\b)", text):
                var = m.group(1)
                block_end = enclosing_block_end(text, m.start())
                regions.append((var, text[m.start():block_end]))
            sec = section[0].upper() + section[1:]
            for m in re.finditer(r"\.\s*" + sec + r"\[[^\]]+\]", text):
                regions.append(("", text[m.end():m.end() + 80]))
        fields = sorted({k for e in entries for k in e})
        for field in fields:
            prop = field[0].upper() + field[1:]
            read = False
            whole = False
            for var, region in regions:
                if var:
                    if re.search(r"\b" + var + r"\s*\.\s*" + prop + r"\b(?!\s*=[^=>])", region):
                        read = True
                    if re.search(r"[(,]\s*" + var + r"\s*[,)]", region):
                        whole = True
                elif re.match(r"\s*\.\s*" + prop + r"\b", region):
                    read = True
            if not read:
                rows.append(("unread-field", section, field, f"{models} ({dto})",
                             f"loaded from all {len(entries)} entries, never read"
                             + ("; entry is also passed whole to a method (verify)" if whole else "")))

    rows.extend(arrival_findings(root))
    rows.extend(build_findings(root))

    if args.tsv:
        print("kind\tsection\titem\twhere\tevidence")
        for r in rows:
            print("\t".join(r))
        return 0
    print("# Vector art audit\n")
    for kind in ("orphan-file", "missing-file", "dead-entry", "no-art", "id-mismatch", "unread-field", "no-arrival", "no-build"):
        sel = [r for r in rows if r[0] == kind]
        print(f"## {kind} — {len(sel)}\n")
        if sel:
            print("| section | item | where | evidence |\n|---|---|---|---|")
            for _, section, item, where, ev in sel:
                print(f"| {section} | `{item}` | {where} | {ev} |")
            print()
    return 0


if __name__ == "__main__":
    sys.exit(main())
