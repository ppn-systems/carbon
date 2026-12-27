// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Testing;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>
/// ADR-191 D3: the golden files hold the wire. A change of a number, a field, an order, a type or an enum value fails
/// here until the file says the same, so the review reads it. <c>CARBON_WRITE_WIRE_GOLDEN=1</c> writes the files.
/// </summary>
public sealed class WireManifestTests
{
    [Fact]
    public void Packets_ShouldBeWhatTheGoldenFileHolds() => Check("wire-manifest.v1.txt", WireManifest.Packets());

    [Fact]
    public void RowsAndEnums_ShouldBeWhatTheGoldenFileHolds() => Check("wire-dto-manifest.v1.txt", WireManifest.DataTypes());

    private static void Check(string file, IEnumerable<string> lines)
    {
        string path = Path.Combine(RepositoryPaths.Root, "tests", "contracts", "Carbon.Contracts.Tests", file);
        string[] found = [.. lines];
        if (Environment.GetEnvironmentVariable("CARBON_WRITE_WIRE_GOLDEN") == "1")
        {
            File.WriteAllText(path, string.Join('\n', found) + '\n');
        }

        string[] held = File.Exists(path) ? File.ReadAllLines(path) : [];
        string[] differences =
        [
            .. held.Except(found, StringComparer.Ordinal).Select(static line => "- " + line),
            .. found.Except(held, StringComparer.Ordinal).Select(static line => "+ " + line),
        ];
        Assert.True(
            differences.Length == 0 && held.SequenceEqual(found, StringComparer.Ordinal),
            $"{file} does not hold the wire; write it with CARBON_WRITE_WIRE_GOLDEN=1 and have the lines reviewed:\n{string.Join('\n', differences)}");
    }
}
