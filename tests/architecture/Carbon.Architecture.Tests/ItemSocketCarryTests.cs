// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-093 D6: gems are never lost or copied because a border builds an item without them. Every packet that carries an
/// item's enchant lines carries its sockets, and so does every codec and store that writes them. The one-byte
/// <c>WeaponEnchantLines</c> glow of another player's weapon is not an item and is left out.
/// </summary>
public sealed partial class ItemSocketCarryTests
{
    private static readonly string[] s_layers = ["engine", "server", "app", "desktop"];

    [Fact]
    public void PacketsCarryingEnchantLines_ShouldCarrySockets()
    {
        string[] offenders = [.. RepositoryLayout.AssembliesIn("contracts")
            .SelectMany(a => RepositoryLayout.GetTypesSafe(a.Assembly))
            .Where(t => t.GetProperty("EnchantLines") is not null && t.GetProperty("Sockets") is null)
            .Select(t => t.FullName!)];

        Violations.ShouldBeEmpty(offenders, "a packet that shows an item without its sockets loses its gems on the other side (ADR-093)");
    }

    [Fact]
    public void CodecsAndStoresWritingEnchantLines_ShouldWriteSockets()
    {
        string[] offenders = [.. s_layers
            .SelectMany(RepositoryLayout.ScannedFiles)
            .Select(file => Path.Combine(RepositoryLayout.Root, file))
            .Where(path => File.Exists(path))
            .Where(path => path.EndsWith("Codec.cs", StringComparison.Ordinal) || path.EndsWith("Store.cs", StringComparison.Ordinal))
            .Where(path =>
            {
                string source = File.ReadAllText(path);
                return EnchantField().IsMatch(source) && !source.Contains("Sockets", StringComparison.Ordinal);
            })
            .Select(path => Path.GetRelativePath(RepositoryLayout.Root, path))];

        Violations.ShouldBeEmpty(offenders, "a codec or store that writes enchant lines without sockets loses the gems (ADR-093)");
    }

    [GeneratedRegex(@"\b(EnchantLines|PackedLines|enchant_lines)\b", RegexOptions.CultureInvariant)]
    private static partial Regex EnchantField();
}
