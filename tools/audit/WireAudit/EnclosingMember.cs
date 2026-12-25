// Copyright (c) 2026 PPN Systems. All rights reserved.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace WireAudit;

/// <summary>The member a syntax node stands in: what a use is attributed to.</summary>
internal static class EnclosingMember
{
    public static ISymbol? Of(SemanticModel model, SyntaxNode node)
    {
        for (SyntaxNode? n = node.Parent; n is not null; n = n.Parent)
        {
            switch (n)
            {
                case BaseMethodDeclarationSyntax or BasePropertyDeclarationSyntax:
                    return model.GetDeclaredSymbol(n);
                case VariableDeclaratorSyntax v when v.Parent?.Parent is BaseFieldDeclarationSyntax:
                    return model.GetDeclaredSymbol(v);
                case BaseTypeDeclarationSyntax t:
                    return model.GetDeclaredSymbol(t);
                default:
                    break;
            }
        }

        return null;
    }
}
