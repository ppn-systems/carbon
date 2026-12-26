// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-170 D4: the source generator sets every <c>init</c> property when it builds an object, so a key that
/// is left out replaces the property's initializer with the default of its type.
/// </summary>
public sealed class DocumentDefaultGuardTests
{
    private const string Remedy =
        "the source generator writes the default of the type over the initializer of an init property whose key is left out (ADR-170 D4). "
        + "Write `[JsonInclude] public T Name { get; internal set; } = value;`, or drop an initializer that is the default of its type";

    [Fact]
    public void DocumentProperties_ShouldNotGiveAnInitPropertyAnInitializer()
    {
        IReadOnlyList<Type> types = DocumentTypes.Reachable(DocumentTypes.Roots());
        types.Should().NotBeEmpty("the contexts of the repository read documents");
        HashSet<string> read = [.. types.Select(SourceName)];

        List<string> violations = [];
        HashSet<string> declared = [];
        foreach (ProductionProject project in RepositoryLayout.Projects)
        {
            foreach (string path in RepositoryLayout.SourceFiles(project))
            {
                SyntaxNode root = CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path).GetRoot();
                foreach (TypeDeclarationSyntax type in root.DescendantNodes().OfType<TypeDeclarationSyntax>())
                {
                    string name = SourceName(type);
                    if (read.Contains(name))
                    {
                        declared.Add(name);
                        violations.AddRange(Defaulted(type).Select(p => $"{RepositoryLayout.Relative(path)}: {type.Identifier.Text}.{p}"));
                    }
                }
            }
        }

        read.Except(declared).Should().BeEmpty("every type a context reads is found in the source, so none goes unchecked");
        Violations.ShouldBeEmpty(violations, Remedy);
    }

    [Theory]
    [InlineData("public int A { get; init; } = 5;", true)]
    [InlineData("public int A { get; init; }", false)]
    [InlineData("public int A { get; internal set; } = 5;", false)]
    [InlineData("private int _a = 5; public int A { get => _a; init => _a = value; }", true)]
    [InlineData("private int _a; public int A { get => _a; init => _a = value; }", false)]
    [InlineData("public int A { get => field; init => field = value; } = 5;", true)]
    [InlineData("[JsonIgnore] public int A { get; init; } = 5;", false)]
    [InlineData("[JsonIgnore(Condition = JsonIgnoreCondition.Always)] public int A { get; init; } = 5;", false)]
    [InlineData("[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int A { get; init; } = 5;", true)]
    public void Defaulted_InitPropertyWithAnInitializer_IsFound(string members, bool found)
    {
        TypeDeclarationSyntax type = CSharpSyntaxTree.ParseText($"class T {{ {members} }}").GetRoot()
            .DescendantNodes().OfType<TypeDeclarationSyntax>().Single();

        Defaulted(type).Should().HaveCount(found ? 1 : 0);
    }

    [Fact]
    public void Reachable_DocumentWithABaseClass_HasTheBaseClassToo() =>
        DocumentTypes.Reachable([typeof(Derived)]).Should().BeEquivalentTo([typeof(Derived), typeof(Base)]);

    private static IEnumerable<string> Defaulted(TypeDeclarationSyntax type)
    {
        HashSet<string> initializedFields = [.. type.Members.OfType<FieldDeclarationSyntax>()
            .SelectMany(f => f.Declaration.Variables)
            .Where(v => v.Initializer is not null)
            .Select(v => v.Identifier.Text)];

        foreach (PropertyDeclarationSyntax property in type.Members.OfType<PropertyDeclarationSyntax>())
        {
            AccessorDeclarationSyntax? init = property.AccessorList?.Accessors.FirstOrDefault(a => a.IsKind(SyntaxKind.InitAccessorDeclaration));
            if (init is not null
                && !IsIgnored(property)
                && (property.Initializer is not null
                    || init.DescendantNodes().OfType<IdentifierNameSyntax>().Any(i => initializedFields.Contains(i.Identifier.Text))))
            {
                yield return property.Identifier.Text;
            }
        }
    }

    // [JsonIgnore] without a condition, or with Always, keeps the property from the generator.
    private static bool IsIgnored(PropertyDeclarationSyntax property) =>
        property.AttributeLists.SelectMany(l => l.Attributes).Any(a =>
            a.Name.ToString().Split('.')[^1] is "JsonIgnore" or "JsonIgnoreAttribute"
            && (a.ArgumentList is null || a.ArgumentList.Arguments.All(x => x.ToString().EndsWith("Always", StringComparison.Ordinal))));

    // Both sides name a type as namespace, outer types and name, without type arguments.
    private static string SourceName(Type type) =>
        (type.DeclaringType is { } outer ? SourceName(outer) : type.Namespace) + "." + type.Name.Split('`')[0];

    private static string SourceName(TypeDeclarationSyntax type)
    {
        string name = type.Identifier.Text;
        for (SyntaxNode? parent = type.Parent; parent is not null; parent = parent.Parent)
        {
            name = parent switch
            {
                BaseNamespaceDeclarationSyntax space => space.Name + "." + name,
                TypeDeclarationSyntax outer => outer.Identifier.Text + "." + name,
                _ => name,
            };
        }

        return name;
    }

    private abstract class Base
    {
        public int A { get; init; }
    }

    private sealed class Derived : Base;
}
