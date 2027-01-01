// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A class of <c>engine/</c>, <c>server/</c>, <c>graphics/</c>, <c>app/</c> or <c>desktop/</c> takes at most seven constructor
/// parameters; records, which only carry values, are not counted. A class that takes more does more than one job: split it by the groups it already holds.
/// The classes that were over when the rule came are listed, and that list only shrinks.
/// </summary>
public sealed class ConstructorSizeTests
{
    private const int MostParameters = 7;
    private const string AllowlistPath = "tests/architecture/Carbon.Architecture.Tests/ConstructorSizeAllowlist.txt";

    [Fact]
    public void Classes_ShouldTakeAtMostSevenConstructorParameters()
    {
        HashSet<string> allowed = ReadAllowlist();

        Violations.ShouldBeEmpty(
            OversizedClasses().Where(name => !allowed.Contains(name)),
            "a class takes at most seven constructor parameters: split it by the groups it holds, do not add it to the list");
    }

    [Fact]
    public void Allowlist_ShouldNameOnlyClassesStillOverTheLimit()
    {
        HashSet<string> oversized = [.. OversizedClasses()];

        Violations.ShouldBeEmpty(
            ReadAllowlist().Where(name => !oversized.Contains(name)),
            $"the list only shrinks: remove from {AllowlistPath} what is no longer over the limit");
    }

    [Theory]
    [InlineData(typeof(EightTaken), true)]
    [InlineData(typeof(SevenTaken), false)]
    [InlineData(typeof(EightCarried), false)]
    public void Guard_CountsTheParametersOfAClassThatIsNoRecord(Type type, bool oversized)
    {
        ArgumentNullException.ThrowIfNull(type);

        IsOversized(type).Should().Be(oversized);
    }

    private static IEnumerable<string> OversizedClasses() =>
        RepositoryLayout.AssembliesIn("engine", "server", "graphics", "app", "desktop")
            .SelectMany(a => RepositoryLayout.GetTypesSafe(a.Assembly))
            .Where(IsOversized)
            .Select(type => type.FullName!);

    private static bool IsOversized(Type type) =>
        type.IsClass
        && !type.IsDefined(typeof(CompilerGeneratedAttribute), false)
        && !typeof(Delegate).IsAssignableFrom(type)
        && type.GetMethod("<Clone>$") is null
        && type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Any(constructor => constructor.GetParameters().Length > MostParameters);

    private static HashSet<string> ReadAllowlist() =>
        [.. File.ReadAllLines(Path.Combine(RepositoryLayout.Root, AllowlistPath))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))];

    private sealed class EightTaken
    {
        public EightTaken(int a, int b, int c, int d, int e, int f, int g, int h) => this.Sum = a + b + c + d + e + f + g + h;

        public int Sum { get; }
    }

    private sealed class SevenTaken
    {
        public SevenTaken(int a, int b, int c, int d, int e, int f, int g) => this.Sum = a + b + c + d + e + f + g;

        public int Sum { get; }
    }

    private sealed record EightCarried(int A, int B, int C, int D, int E, int F, int G, int H);
}
