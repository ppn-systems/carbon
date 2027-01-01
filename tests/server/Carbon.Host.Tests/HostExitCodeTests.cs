// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Carbon.Hosting.Lifecycle;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The codes the host ends with are the ones the operator's table names.</summary>
public sealed class HostExitCodeTests
{
    [Fact]
    public void Codes_AreTheRowsOfTheOperatorsTable()
    {
        string[] table =
        [
            .. File.ReadAllLines(Path.Combine(RepositoryPaths.Root, "docs", "technical", "persistence.md"))
                .SkipWhile(static line => line != "## Exit codes")
                .Where(static line => line.StartsWith("| ", StringComparison.Ordinal) && char.IsAsciiDigit(line[2])),
        ];

        table.Should().Equal(Enum.GetValues<HostExitCode>().Select(static code =>
            string.Create(CultureInfo.InvariantCulture, $"| {(int)code} | {code.Sentence()} |")));
    }
}
