// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace WireAudit;

/// <summary>
/// Mechanical wire-protocol audit. Compiles every production source file (contracts, engine, graphics, server,
/// desktop, wasm) into one Roslyn compilation and reports, for every packet and every <c>[SerializeOrder]</c>
/// field, which side writes it and which side reads it; for every opcode, which side sends it and which side
/// handles it; and which contract enum values and types nobody outside <c>contracts/</c> references.
/// <para>
/// A reference inside contracts/ or engine/ is attributed to the side(s) whose code calls the enclosing member,
/// transitively, so a mapper in engine/ that fills a packet counts for whoever calls the mapper. graphics/ is
/// client code.
/// </para>
/// </summary>
internal static class AuditRun
{
    /// <summary>Audits the sources and returns the report; <see cref="AuditCompilation.Create"/> explains the arguments.</summary>
    public static string Render(string? root, IEnumerable<(string Path, string Source)> sources)
    {
        CSharpCompilation compilation = AuditCompilation.Create(root, sources);
        ContractDeclarations declarations = ContractDeclarations.Read(compilation);
        CallGraph graph = CallGraph.Build(compilation);
        UseCollector uses = new(declarations, graph);
        foreach (SyntaxTree tree in compilation.SyntaxTrees)
        {
            uses.Collect(compilation.GetSemanticModel(tree), tree);
        }

        return new WireReport(declarations, graph).Render();
    }
}
