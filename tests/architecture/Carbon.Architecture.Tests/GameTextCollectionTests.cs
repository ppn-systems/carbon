// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// <c>GameText.Current</c> is process-wide state, and xUnit runs test classes in parallel. A desktop test that changes it,
/// directly or through the UI, must join the "GameText" or live-host collection, and both must disable parallelization:
/// classes that only read localized text are in neither, so a shared collection name does not protect them.
/// </summary>
public sealed partial class GameTextCollectionTests
{
    // The module initializer that reads the words once, before the first test of the run, when no test runs beside it.
    // Only this file: another of the same name is checked like any other.
    private const string WordsOfTheRun = "tests/desktop/Carbon.Desktop.Tests/TestMachine.cs";

    [Fact]
    public void DesktopTests_ChangingGameText_ShouldJoinASerialCollection()
    {
        Violations.ShouldBeEmpty(
            RepositoryLayout.TrackedFiles("tests/desktop")
                .Where(file => file.EndsWith(".cs", System.StringComparison.Ordinal) && file != WordsOfTheRun)
                .Where(file =>
                {
                    string source = File.ReadAllText(Path.Combine(RepositoryLayout.Root, file));
                    return Change().IsMatch(source) && !SerialCollection().IsMatch(source);
                }),
            "a test that changes the process-wide GameText.Current needs [Collection(\"GameText\")], or other classes read its language");
    }

    [Theory]
    [InlineData("GameTextGroup.cs")]
    [InlineData("LiveHostGroup.cs")]
    public void SerialCollections_ShouldNeverRunBesideAnotherCollection(string file)
    {
        string source = File.ReadAllText(Path.Combine(RepositoryLayout.Root, "tests/desktop/Carbon.Desktop.Tests", file));

        source.Should().Contain("[CollectionDefinition(Name, DisableParallelization = true)]");
    }

    [Theory]
    [InlineData("GameText.Current = localizer;")]
    [InlineData("_ = GameText.Current.SetLanguage(\"vi\");")]
    [InlineData("_ = GameText.Initialize(\"en\");")]
    [InlineData("GameText.Load(resources);")]
    [InlineData("GameText.ApplyModOverlays(directories);")]
    [InlineData("language.SelectLocale(vi);")]
    [InlineData("SettingsRects.MenuLanguage(1280, 720)")]
    [InlineData("flow.ReloadLocalModAssets();")]
    public void ChangePattern_MatchesEveryWayToChangeGameText(string source) => Change().IsMatch(source).Should().BeTrue();

    [Theory]
    [InlineData("if (GameText.Current == previous)")]
    [InlineData("string language = GameText.Current.Language;")]
    [InlineData("localizer.SetLanguage(\"vi\");")]
    public void ChangePattern_IgnoresReadsAndPrivateLocalizers(string source) => Change().IsMatch(source).Should().BeFalse();

    [GeneratedRegex(
        @"\bGameText\.Current\s*=(?!=)|\bGameText\.Current\.(SetLanguage|ApplyOverlays|ApplyModOverlays)\("
        + @"|\bGameText\.(Initialize|Load|ApplyModOverlays)\(|\.(SelectLocale|ReloadLocalModAssets)\(|\bSettingsRects\.MenuLanguage\(")]
    private static partial Regex Change();

    [GeneratedRegex(@"\[Collection\((""GameText""|GameTextGroup\.Name|LiveHostGroup\.Name)\)\]")]
    private static partial Regex SerialCollection();
}
