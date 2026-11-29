// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// Single-type-per-file rule (audit F-1, F-2): every production C# file declares one top-level type whose name matches
/// the file name (<c>&lt;TypeName&gt;.cs</c>, or <c>&lt;TypeName&gt;.&lt;Part&gt;.cs</c> for partials).
/// </summary>
public sealed partial class NamingConventionTests
{
    [Fact]
    public void ProductionFiles_ShouldDeclareOneTopLevelTypeMatchingFileName()
    {
        List<string> violations = [];
        foreach (ProductionProject project in RepositoryLayout.Projects)
        {
            foreach (string file in SourceFiles(project.ProjectDirectory))
            {
                string relative = RepositoryLayout.Relative(file);
                SyntaxNode root = CSharpSyntaxTree.ParseText(File.ReadAllText(file), path: relative).GetRoot();

                List<(string Name, bool IsPartial)> types = [];
                foreach (MemberDeclarationSyntax member in root.DescendantNodes(descendIntoChildren: static n => n is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax).OfType<MemberDeclarationSyntax>())
                {
                    if (member.Parent is not (CompilationUnitSyntax or BaseNamespaceDeclarationSyntax))
                    {
                        continue;
                    }

                    SyntaxTokenList modifiers = member switch
                    {
                        BaseTypeDeclarationSyntax bt => bt.Modifiers,
                        DelegateDeclarationSyntax dt => dt.Modifiers,
                        _ => default,
                    };

                    if (modifiers.Any(SyntaxKind.FileKeyword))
                    {
                        continue;
                    }

                    string? name = member switch
                    {
                        BaseTypeDeclarationSyntax bt => bt.Identifier.ValueText,
                        DelegateDeclarationSyntax dt => dt.Identifier.ValueText,
                        _ => null,
                    };

                    if (name is not null)
                    {
                        types.Add((name, modifiers.Any(SyntaxKind.PartialKeyword)));
                    }
                }

                if (types.Count > 1)
                {
                    violations.Add($"{relative}: declares {types.Count} top-level types ({string.Join(", ", types.Select(static t => t.Name))})");
                    continue;
                }

                if (types.Count == 1)
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);
                    (string typeName, bool isPartial) = types[0];
                    bool matches = string.Equals(fileName, typeName, StringComparison.Ordinal) ||
                        (isPartial && fileName.StartsWith(typeName + ".", StringComparison.Ordinal));
                    if (!matches)
                    {
                        violations.Add($"{relative}: file is named '{fileName}', but declares '{typeName}'");
                    }
                }
            }
        }

        Violations.ShouldBeEmpty(violations, "every production file must hold one top-level type matching its file name (or <TypeName>.<Part>.cs for partials)");
    }
}
