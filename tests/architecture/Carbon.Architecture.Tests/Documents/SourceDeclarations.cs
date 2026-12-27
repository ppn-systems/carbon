// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis;

namespace Carbon.Architecture.Tests.Documents;

/// <summary>Reads what C# sources declare, without compiling them.</summary>
internal static class SourceDeclarations
{
    // Documentation comments declare nothing, and reading them costs as much as reading the code.
    private static readonly CSharpParseOptions s_options = new(documentationMode: DocumentationMode.None);

    public static TypeCatalog Read(IEnumerable<string> sources)
    {
        TypeCatalog catalog = new();
        foreach (SyntaxNode root in sources.AsParallel().Select(static s => CSharpSyntaxTree.ParseText(s, s_options).GetRoot()).ToList())
        {
            // Bodies hold no declaration a document could name, so the walk stays at namespaces and types.
            foreach (SyntaxNode node in root.DescendantNodes(static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax))
            {
                switch (node)
                {
                    case BaseNamespaceDeclarationSyntax space:
                        catalog.AddNamespace(space.Name.ToString());
                        break;
                    case TypeDeclarationSyntax type:
                        IEnumerable<string> parameters = type.ParameterList?.Parameters.Select(static p => p.Identifier.Text) ?? [];
                        catalog.AddType(type.Identifier.Text, type.Members.SelectMany(Names).Concat(parameters), Bases(type));
                        break;
                    case EnumDeclarationSyntax values:
                        catalog.AddType(values.Identifier.Text, values.Members.Select(static m => m.Identifier.Text), []);
                        break;
                    case DelegateDeclarationSyntax action:
                        catalog.AddType(action.Identifier.Text, [], []);
                        break;
                    default:
                        break;
                }
            }
        }

        return catalog;
    }

    private static IEnumerable<string> Bases(TypeDeclarationSyntax type) =>
        type.BaseList?.Types.Select(static b => b.Type switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.Text,
            SimpleNameSyntax simple => simple.Identifier.Text,
            _ => b.Type.ToString(),
        }) ?? [];

    private static IEnumerable<string> Names(MemberDeclarationSyntax member) => member switch
    {
        MethodDeclarationSyntax method => [method.Identifier.Text],
        PropertyDeclarationSyntax property => [property.Identifier.Text],
        EventDeclarationSyntax raised => [raised.Identifier.Text],
        BaseFieldDeclarationSyntax field => field.Declaration.Variables.Select(static v => v.Identifier.Text),
        BaseTypeDeclarationSyntax nested => [nested.Identifier.Text],
        DelegateDeclarationSyntax action => [action.Identifier.Text],
        _ => [],
    };
}
