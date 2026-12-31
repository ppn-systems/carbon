// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// ADR-111 D3 and D6: a class of the client is handed what it uses. <c>IWorldSession</c>, <c>IWorldReadModel</c> and
/// <c>IGameplayController</c> gather everything, so the files of <c>desktop/</c> that name one of them only get fewer.
/// </summary>
public sealed class WideSessionPortTests
{
    private const string ListPath = "tests/architecture/Carbon.Architecture.Tests/WideSessionPortAllowlist.txt";
    private const string Abstractions = "desktop/Carbon.Desktop.Abstractions/";
    private const string Composition = "desktop/Carbon.Desktop.Hud/Composition/";
    private const string Declares = "it declares the interface";
    private const string HandsOut = "it composes the HUD and hands each part its ports";
    private const string Gameplay = "desktop/Carbon.Desktop/Gameplay/";
    private const string Desktop = "desktop/Carbon.Desktop/";
    private const string ComposesApp = "it composes the application and hands each part its ports";
    private const string HoldsSession = "it holds the session and hands it to the scenes that compose from it";
    private const string CapturesWorld = "the capture tool composes its world capture from the session";
    private const string ComposesScene = "it composes the world scene and hands each part its ports";
    private const string ComposesFeatures = "it composes the features between players and hands each its ports";
    private const string ComposesSound = "it composes the sound of the scene and hands the probe the session";
    private const string ComposesWindowSync = "it composes the parts that follow the session and hands each its ports";
    private const string ComposesPresses = "it composes the presses and hands each its ports";
    private const string ComposesPreviews = "it composes the capture previews and hands each its ports";
    private const string ComposesLooks = "it composes the looks of the sound frame and hands each its ports";

    private const string World = "desktop/Carbon.Desktop.Rendering/Composition/";

    private static readonly HashSet<string> s_wide = new(StringComparer.Ordinal) { "IWorldSession", "IWorldReadModel", "IGameplayController" };

    /// <summary>The files that name one of the interfaces by right. An entry says why.</summary>
    private static readonly Dictionary<string, string> s_byRight = new(StringComparer.Ordinal)
    {
        [Abstractions + "Session/IWorldSession.cs"] = Declares,
        ["desktop/Carbon.Desktop.Networking/Session/MultiplayerSession.cs"] = "it is the session",
        [Composition + "HudFramePainter.cs"] = HandsOut,
        [Composition + "HudFrameStepper.cs"] = HandsOut,
        [Composition + "HudInput.cs"] = HandsOut,
        [Composition + "HudOverlayRenderer.cs"] = HandsOut,
        [Composition + "HudWindows.cs"] = HandsOut,
        [Desktop + "DesktopApplication.cs"] = ComposesApp,
        [Desktop + "Menu/ICaptureSession.cs"] = CapturesWorld,
        [Desktop + "Menu/MenuFlow.cs"] = HoldsSession,
        [Desktop + "Scenes/InWorld/PlayerFeatures.cs"] = ComposesFeatures,
        [Desktop + "Scenes/InWorld/SceneSound.cs"] = ComposesSound,
        [Desktop + "Scenes/InWorld/WindowSync.cs"] = ComposesWindowSync,
        [Desktop + "Scenes/WorldGameplayScene.cs"] = ComposesScene,
        [Gameplay + "Audio/WorldSoundProbe.cs"] = ComposesLooks,
        [Gameplay + "Automation/SceneAutomation.cs"] = ComposesPreviews,
        [Gameplay + "Input/PressOrder.cs"] = ComposesPresses,
        [Gameplay + "Input/WorldInteractionInput.cs"] = ComposesPresses,
        [World + "WorldSceneRenderer.cs"] = "it composes the world's frame and hands each pass its ports",
        [World + "Passes/FrameClocks.cs"] = "it moves the frame's clocks on and hands the sky, the light and the hits their ports",
        [World + "Passes/ScreenPass.cs"] = "it composes what is drawn over the world and hands each part its ports",
    };

    [Fact]
    public void DesktopFiles_ShouldNotStartToNameAWidePort()
    {
        HashSet<string> listed = Listed();
        Violations.ShouldBeEmpty(
            Naming(DesktopSources()).Where(path => !listed.Contains(path) && !s_byRight.ContainsKey(path)),
            "take the narrowest port that answers what the class asks (ADR-111 D3), not the whole session or read model");
    }

    [Fact]
    public void Lists_ShouldNotContainStaleEntries()
    {
        HashSet<string> naming = [.. Naming(DesktopSources())];
        Violations.ShouldBeEmpty(
            Listed().Concat(s_byRight.Keys).Where(path => !naming.Contains(path)),
            "a file that no longer names a wide port leaves the list, so it cannot start again");
    }

    [Theory]
    [InlineData("class A { void F(IWorldSession session) { } }", true)]
    [InlineData("class A { private readonly IWorldReadModel? _world; }", true)]
    [InlineData("class A(Ports.IGameplayController game) { }", true)]
    [InlineData("class A { object F(object o) => (IWorldSession)o; }", true)]
    [InlineData("/// <summary>Not <see cref=\"IWorldSession\"/>.</summary>\nclass A { } // IWorldReadModel", false)]
    [InlineData("class A { string F() => \"IWorldSession\"; void G(IWorldTerrainView terrain) { } }", false)]
    public void Naming_ReportsAUseOfTheType_NotAMention(string text, bool names)
    {
        string[] found = [.. Naming([("New.cs", text)])];

        found.Should().Equal(names ? ["New.cs"] : []);
    }

    private static IEnumerable<string> Naming(IEnumerable<(string Path, string Text)> sources) =>
        sources.Where(s => CSharpSyntaxTree.ParseText(s.Text).GetRoot().DescendantNodes()
                .OfType<SimpleNameSyntax>()
                .Any(name => s_wide.Contains(name.Identifier.ValueText)))
            .Select(s => s.Path);

    private static HashSet<string> Listed() =>
        File.ReadAllLines(Path.Combine(RepositoryLayout.Root, ListPath))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<(string Path, string Text)> DesktopSources() =>
        RepositoryLayout.Projects
            .Where(p => p.Layer == "desktop")
            .SelectMany(RepositoryLayout.SourceFiles)
            .Select(path => (RepositoryLayout.Relative(path), File.ReadAllText(path)));
}
