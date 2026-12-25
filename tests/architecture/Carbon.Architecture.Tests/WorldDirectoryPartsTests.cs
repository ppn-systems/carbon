// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-111: <c>WorldDirectory</c> builds, ticks, saves and stops the worlds. What else crosses worlds is a class of its
/// own, so the list of its partial files may only shrink.
/// </summary>
public sealed class WorldDirectoryPartsTests
{
    /// <summary>Remove a name when its file goes. A new feature is a class in its folder, not a new name here.</summary>
    private static readonly string[] s_partialFiles =
    [
        "WorldDirectory.Achievements.cs",
        "WorldDirectory.Auction.cs",
        "WorldDirectory.GuildVault.cs",
        "WorldDirectory.Mail.cs",
        "WorldDirectory.Parties.cs",
        "WorldDirectory.Quests.cs",
        "WorldDirectory.SystemMail.cs",
        "WorldDirectory.WorldBoss.cs",
        "WorldDirectory.cs",
    ];

    [Fact]
    public void WorldDirectory_PartialFiles_ShouldBeExactlyTheListedOnes()
    {
        string[] found = [.. Directory
            .EnumerateFiles(Path.Combine(RepositoryLayout.Root, "server"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !RepositoryLayout.Relative(file).Contains("/obj/", StringComparison.Ordinal))
            .Where(file => DeclaresDirectory(File.ReadAllText(file)))
            .Select(file => Path.GetFileName(file))
            .OrderBy(file => file, StringComparer.Ordinal)];

        Violations.ShouldBeEmpty(
            found.Except(s_partialFiles, StringComparer.Ordinal),
            "what crosses worlds is a class of its own that the directory composes (ADR-111 D1), not one more partial file");
        Violations.ShouldBeEmpty(
            s_partialFiles.Except(found, StringComparer.Ordinal),
            "the file is gone, so take it off the list: the list may only shrink (ADR-111 D8)");
    }

    [Fact]
    public void PartsRule_WhenASourceDeclaresTheDirectory_SeesIt()
    {
        DeclaresDirectory("public sealed partial class WorldDirectory { }").Should().BeTrue();
        DeclaresDirectory("internal sealed class WorldDirectoryParts { }").Should().BeFalse();
    }

    private static bool DeclaresDirectory(string source) =>
        CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes()
            .OfType<ClassDeclarationSyntax>()
            .Any(type => type.Identifier.ValueText == "WorldDirectory");
}
