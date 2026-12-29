# Audit tools

Audit scripts and analyzers originally built during the [November 2026 audits](../../docs/archive/2026-11-audits.md).
`WireAudit/` is referenced by `ContractUsageTests`, and `stale_doc_refs.py --instructions` checks `AGENTS.md` and
`.claude/skills/`; the rest are dev-only tools that report **candidates** for a person to check against the ADRs before
deleting or moving anything.

| Tool | What it finds | Run |
| :--- | :--- | :--- |
| `i18n_keys.py` | Locale keys no C# builds, beyond what `LocalizationTests` already guards; in-flight keys listed separately | `python3 -I tools/audit/i18n_keys.py` |
| `art_entries.py` | Orphan or missing art, catalog ids without art, catalog fields the loader never reads | `python3 -I tools/audit/art_entries.py` |
| `find_duplicate_rules.py` | Identical method bodies (`bodies`), the same gameplay constant in several files (`consts`), `resources/` walk-up loops (`walkup`) | `python3 -I tools/audit/find_duplicate_rules.py consts` |
| `field_clusters.py` | Per class: which members read and write which private fields; hub fields; clusters of members that share fields | `python3 -I tools/audit/field_clusters.py MultiplayerSession desktop/Carbon.Desktop.Networking/Session/MultiplayerSession*.cs` |
| `stale_doc_refs.py` | History report: paths and symbols that ADRs, execution prompts and the archive name and the tree no longer holds (living documents are checked by `LivingDocumentTests`) | `python3 -I tools/audit/stale_doc_refs.py` |
| `stale_doc_refs.py --instructions` | What the guard does not check in AGENTS.md and the skills, exit code 1 on any finding: files named in shell blocks, front matter, and the skill table | `python3 -I tools/audit/stale_doc_refs.py --instructions` |
| `DeadCode/` | Source-declared types and members that no code references, or that only tests or generated code reference. Also unused parameters of non-virtual methods that are not delegate targets. Covers the public and internal surface that IDE0051/IDE0052/IDE0060/CA1823 cannot see, because those already fail the product build for private members. | `dotnet run --project tools/audit/DeadCode -c Release -- . /tmp/deadcode.tsv` (about 2 minutes, after a restore) |

`DeadCode` loads every `*.csproj` with Roslyn's MSBuildWorkspace and binds every expression once. A type counts as used only
when something **outside** its own declaration names it, so a class whose members only call each other is still
reported. The projects under `tools/` are not candidates, but what they call counts as used; `tools/audit/` itself does not.
Known blind spots:

- reflection and JSON property binding;
- members that only Nalix's packet generator uses (`StaticOpCode`, `[SerializeOrder]` members). Members with any
  attribute are skipped.
- an interface that is implemented but never consumed. The base list counts as a use.

`DeadCode/` has its own `Directory.Build.props` and `Directory.Packages.props`, so the Roslyn workspace packages never
reach the product's central package list. `WireAudit/` inspects live packet opcodes and field coverage
([archived Nov 2026 wire audit](../../docs/archive/2026-11-audits.md)).
`dotnet run --project tools/audit/WireAudit -c Release -- --self-test` checks how it classifies an expression and how it
spreads sides and reachability over callers; `--reverse` reads the sources backwards, and the report must not change.
`dotnet run --project tools/audit/DeadCode -c Release -- --self-test` compiles small sources held in the tool and
expects exactly their rows.

What each tool is made of:

- `DeadCode/`: `SolutionLoader` loads, `UseBinder` binds into `SymbolUses`, `Candidates` picks what is judged and
  `DeadCodeReport` writes the TSV; `Program` calls `SolutionLoader`, and `DeadCodeAudit` runs the others in that order.
- `WireAudit/`: `SourceTree` and `AuditCompilation` read, `ContractDeclarations`, `CallGraph` and `UseCollector`
  (with `FieldAccess`) find who uses what, `WireReport` writes the Markdown; `Program` calls `SourceTree`, and `AuditRun`
  runs the others in that order.
