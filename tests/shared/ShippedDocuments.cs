// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Testing;

/// <summary>
/// The shipped config documents an economy cannot be built without, as <c>GameEconomy.Load</c> asks for them: the server's
/// optional ones are left out unless a test names them.
/// </summary>
internal static class ShippedDocuments
{
    private static readonly string[] s_needed =
    [
        "items.json", "recipes.json", "economy.json", "crafting_fees.json", "loot.json", "enhancement.json", "repair.json", "item_bags.json",
    ];

    /// <summary>Gets the shipped text of a document.</summary>
    public static string Read(string fileName) => File.ReadAllText(RepositoryPaths.ConfigFile(fileName));

    /// <summary>
    /// Gives the needed documents as shipped, with each of <paramref name="changes"/> in the place of its file; a change
    /// without a text leaves the file out.
    /// </summary>
    public static Func<string, string?> With(params (string File, string? Text)[] changes) => fileName =>
    {
        foreach ((string file, string? text) in changes)
        {
            if (string.Equals(file, fileName, StringComparison.Ordinal))
            {
                return text;
            }
        }

        return Array.IndexOf(s_needed, fileName) >= 0 ? Read(fileName) : null;
    };
}
