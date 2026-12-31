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
/// A local world can be opened to friends (ADR-203 D5), so "singleplayer" is two questions, and the client asks each by its
/// own name. <c>IsOwnWorld</c>: the world runs on this machine, whoever is in it (saving, the menu, its settings, its rules).
/// <c>IsAlone</c>: nobody else can be here, so what takes two is hidden. Every file that asks either is named here.
/// </summary>
public sealed class OwnWorldAndAloneTests
{
    // Whether the world is on this machine, open or not.
    private static readonly string[] s_ownWorld =
    [
        "Carbon.Desktop.Hud/Character/ClassSkillsModalWidget.cs",
        "Carbon.Desktop.Hud/Character/Skills/SkillMasterModalWidget.cs",
        "Carbon.Desktop.Hud/Character/Skills/SkillMomentStyle.cs",
        "Carbon.Desktop.Hud/Elements/Bars/PingLineElement.cs",
        "Carbon.Desktop.Hud/Elements/HudSurface.cs",
        "Carbon.Desktop.Hud/Elements/HudUiState.cs",
        "Carbon.Desktop.Hud/Settings/SettingsChrome.cs",
        "Carbon.Desktop.Hud/Settings/Pages/SettingsDisplayPage.cs",
        "Carbon.Desktop.Hud/Settings/Pages/SettingsGameMenuPage.cs",
        "Carbon.Desktop.Hud/Settings/SettingsModalWidget.cs",
        "Carbon.Desktop.Hud/Settings/Pages/SettingsModsView.cs",
        "Carbon.Desktop.Hud/Settings/SettingsPageView.cs",
        "Carbon.Desktop.Hud/Windows/Menus/SettingsWindow.cs",
        "Carbon.Desktop/Diagnostics/DebugFactsSource.cs",
        "Carbon.Desktop/Gameplay/LocalWorldSettings.cs",
        "Carbon.Desktop/Menu/MenuFlow.cs",
        "Carbon.Desktop/Menu/RememberedSignIns.cs",
        "Carbon.Desktop/Scenes/InWorld/ScenePause.cs",
        "Carbon.Desktop/Scenes/InWorld/WorldExit.cs",
        "Carbon.Desktop/Scenes/WorldGameplayScene.cs",
    ];

    // Whether anybody else can be here.
    private static readonly string[] s_alone =
    [
        "Carbon.Desktop.Hud/Elements/Notices/DuelBannerElement.cs",
        "Carbon.Desktop.Hud/Elements/Notices/GuildWarElement.cs",
        "Carbon.Desktop.Hud/Elements/Bars/PartyFrameElement.cs",
        "Carbon.Desktop.Hud/Elements/Bars/PlayerTargetElement.cs",
        "Carbon.Desktop.Hud/Composition/HudFrameStepper.cs",
        "Carbon.Desktop.Hud/Composition/HudInput.cs",
        "Carbon.Desktop.Hud/Elements/Notices/InvitationFeed.cs",
        "Carbon.Desktop.Hud/Activities/Rift/RiftOpenPage.cs",
        "Carbon.Desktop.Hud/Windows/Menus/SocialWindow.cs",
        "Carbon.Desktop/Gameplay/Automation/SceneAutomation.cs",
        "Carbon.Desktop/Gameplay/Input/HudPresses/ChatInput.cs",
        "Carbon.Desktop/Gameplay/Input/HudPresses/ChatSessionActions.cs",
        "Carbon.Desktop/Gameplay/Input/GameplayHotkeyRouter.cs",
        "Carbon.Desktop/Gameplay/Input/HudPresses/HudButtonPresses.cs",
        "Carbon.Desktop/Scenes/InWorld/PlayerFeatures.cs",
        "Carbon.Desktop/Scenes/InWorld/WindowSync.cs",
    ];

    [Fact]
    public void EveryFileThatAsksAboutTheWorld_IsNamedUnderTheQuestionItAsks()
    {
        string desktop = Path.Combine(RepositoryLayout.Root, "desktop");
        List<string> ownWorld = [];
        List<string> alone = [];
        List<string> old = [];
        foreach (string relative in RepositoryLayout.TrackedFiles("desktop").Where(static f => f.EndsWith(".cs", StringComparison.Ordinal)))
        {
            HashSet<string> names = [.. CSharpSyntaxTree.ParseText(File.ReadAllText(Path.Combine(RepositoryLayout.Root, relative)))
                .GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>()
                .Select(static n => n.Identifier.ValueText)];
            string file = Path.GetRelativePath(desktop, Path.Combine(RepositoryLayout.Root, relative)).Replace('\\', '/');
            if (names.Contains("IsOwnWorld"))
            {
                ownWorld.Add(file);
            }

            if (names.Contains("IsAlone"))
            {
                alone.Add(file);
            }

            if (names.Contains("IsSingleplayer"))
            {
                old.Add(file);
            }
        }

        old.Should().BeEmpty("\"singleplayer\" no longer says whether others can be here: ask IsOwnWorld or IsAlone");
        ownWorld.Should().BeEquivalentTo(s_ownWorld, "a new use names which of the two questions it means");
        alone.Should().BeEquivalentTo(s_alone, "a new use names which of the two questions it means");
    }
}
