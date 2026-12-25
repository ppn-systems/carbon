// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DeadCode;

/// <summary>Binds every expression of a project once and records in <see cref="SymbolUses"/> what it names.</summary>
internal sealed class UseBinder(SourcePaths paths, SymbolUses uses)
{
    public void Bind(AuditProject project) => Parallel.ForEach(project.Compilation.SyntaxTrees, tree =>
    {
        SemanticModel model = project.Compilation.GetSemanticModel(tree);
        Origin origin = paths.IsGenerated(tree.FilePath) ? Origin.Generated : project.IsTest ? Origin.Test : Origin.Product;
        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            if (node is not (SimpleNameSyntax or ObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax
                or ConstructorInitializerSyntax or ElementAccessExpressionSyntax or CommonForEachStatementSyntax
                or PrimaryConstructorBaseTypeSyntax or ImplicitElementAccessSyntax or AttributeSyntax))
            {
                continue;
            }

            SymbolInfo info = model.GetSymbolInfo(node);
            uses.Record(info.Symbol, node, origin);
            foreach (ISymbol candidate in info.CandidateSymbols)
            {
                uses.Record(candidate, node, origin);
            }

            if (node is CommonForEachStatementSyntax loop)
            {
                ForEachStatementInfo each = model.GetForEachStatementInfo(loop);
                uses.Record(each.GetEnumeratorMethod, node, origin);
                uses.Record(each.MoveNextMethod, node, origin);
                uses.Record(each.CurrentProperty, node, origin);
            }
        }
    });
}
