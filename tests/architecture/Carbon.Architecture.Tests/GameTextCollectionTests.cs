// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// <c>GameText.Current</c> is process-wide state, and xUnit runs test classes in parallel. A desktop test that assigns it
/// must join the "GameText" collection, or the live-host collection, which never runs beside another one.
/// </summary>
public sealed partial class GameTextCollectionTests
{
    [Fact]
    public void DesktopTests_AssigningGameTextCurrent_ShouldJoinASerialCollection()
    {
        Violations.ShouldBeEmpty(
            RepositoryLayout.TrackedFiles("tests/desktop")
                .Where(file => file.EndsWith(".cs", System.StringComparison.Ordinal))
                .Where(file =>
                {
                    string source = File.ReadAllText(Path.Combine(RepositoryLayout.Root, file));
                    return Assignment().IsMatch(source) && !SerialCollection().IsMatch(source);
                }),
            "a test that swaps the process-wide GameText.Current needs [Collection(\"GameText\")], or it races with other classes");
    }

    [GeneratedRegex(@"\bGameText\.Current\s*=(?!=)")]
    private static partial Regex Assignment();

    [GeneratedRegex(@"\[Collection\((""GameText""|LiveHostGroup\.Name)\)\]")]
    private static partial Regex SerialCollection();
}
