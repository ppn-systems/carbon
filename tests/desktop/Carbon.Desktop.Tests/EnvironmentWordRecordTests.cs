// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What every variable of the client's start comes to. <c>TestData/environment-words.txt</c> holds the expected report:
/// each case names only what differs from a start with no variable set.
/// </summary>
public sealed partial class EnvironmentWordRecordTests
{
    private static readonly string s_expected = Path.Combine(
        RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "TestData", "environment-words.txt");

    [Fact]
    public void Every_variable_comes_to_what_it_came_to()
    {
        Dictionary<string, string> unset = Read(_ => null);
        StringBuilder report = new();
        foreach ((string variable, string[] values) in EnvironmentWordTable.Rows())
        {
            foreach (string value in values)
            {
                Dictionary<string, string> env = variable.Contains('=', StringComparison.Ordinal)
                    ? variable.Split(';').Select(pair => pair.Split('=', 2)).ToDictionary(pair => pair[0], pair => pair[1])
                    : new() { [variable] = value };
                string[] changed = [.. Read(name => env.GetValueOrDefault(name))
                    .Where(read => read.Value != unset[read.Key])
                    .Select(read => $"{read.Key}={read.Value}")];
                _ = report.Append(variable).Append(" '").Append(value).Append("' -> ")
                    .Append(changed.Length == 0 ? "-" : string.Join("; ", changed)).Append('\n');
            }
        }

        report.ToString().Should().Be(File.ReadAllText(s_expected).ReplaceLineEndings("\n"));
    }

    private static string Text(object? value) => value switch
    {
        null => "null",
        string text => $"'{text}'",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString()!,
    };
}
