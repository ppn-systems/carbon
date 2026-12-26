// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The operator's document lists every variable the server reads, once, and no other.</summary>
public sealed partial class LaunchDocumentTests
{
    [Fact]
    public void ServerSettings_ListsEveryVariableTheCodeReads_Once()
    {
        string server = Path.Combine(RepositoryPaths.Root, "server");
        HashSet<string> read = [.. Directory.EnumerateFiles(server, "*.cs", SearchOption.AllDirectories)
            .SelectMany(static file => NamesInCode(File.ReadAllText(file)))];
        List<string> listed = [.. NamesListed(File.ReadAllText(Path.Combine(RepositoryPaths.Root, "docs", "technical", "server-settings.md")))];

        read.Should().HaveCountGreaterThan(40, "the scan has to see the names");
        listed.Should().OnlyHaveUniqueItems();
        listed.Should().BeEquivalentTo(read);
    }

    [Fact]
    public void Scan_FindsTheNamesAndOnlyThem()
    {
        NamesInCode("""Read("CARBON_ONE"); Write($"CARBON_HOST_READY tcp={port}"); // CARBON_TWO""").Should().Equal("CARBON_ONE");
        NamesListed("| `CARBON_ONE` | `CARBON_TWO` |\nSee `CARBON_THREE`.").Should().Equal("CARBON_ONE");
    }

    private static IEnumerable<string> NamesInCode(string code) => Literal().Matches(code).Select(static m => m.Groups[1].Value);

    private static IEnumerable<string> NamesListed(string document) => Row().Matches(document).Select(static m => m.Groups[1].Value);

    [GeneratedRegex("\"(CARBON_[A-Z0-9_]+)\"")]
    private static partial Regex Literal();

    [GeneratedRegex(@"^\| `(CARBON_[A-Z0-9_]+)` \|", RegexOptions.Multiline)]
    private static partial Regex Row();
}
