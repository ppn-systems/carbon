// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace DeadCode;

/// <summary>
/// Binds every project once and records which source-declared symbols are referenced, and from where (product code,
/// tests, or generated code only). IDE0051/IDE0052/IDE0060/CA1823 already run as errors in the product build, so they
/// only see private members; this covers the internal and public surface they cannot. It reports candidates, not
/// verdicts: a symbol used by reflection, by a JSON document, or from outside the repository still shows as
/// unreferenced.
/// </summary>
internal static class DeadCodeAudit
{
    public static DeadCodeReport Run(SourcePaths paths, IReadOnlyList<AuditProject> projects)
    {
        SymbolUses uses = new();
        UseBinder binder = new(paths, uses);
        Candidates candidates = new(paths);
        foreach (AuditProject project in projects)
        {
            binder.Bind(project);
            if (project.IsProduct)
            {
                candidates.Add(project);
            }
        }

        return DeadCodeReport.Write(paths, candidates, uses);
    }
}
