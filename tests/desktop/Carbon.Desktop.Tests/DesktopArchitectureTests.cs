// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Hud;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Scenes;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Prediction.Reconciliation;
using Carbon.Items.Progression.Skills;
using Carbon.Desktop.VectorArt.Compilation;

namespace Carbon.Desktop.Tests;

public sealed class DesktopArchitectureTests
{
    [Fact]
    public void DesktopArchitecture_ShouldEnforceSegregatedInterfacesDipAndLauncherScriptInvariants()
    {
        // ISP: composite session implements all 4 focused role ports, and IWorldReadModel composes its sub-views.
        typeof(IWorldSession).Should().Implement<IAuthenticationGateway>();
        typeof(IWorldSession).Should().Implement<ICharacterRosterGateway>();
        typeof(IWorldSession).Should().Implement<IWorldReadModel>();
        typeof(IWorldSession).Should().Implement<IGameplayController>();
        typeof(IWorldReadModel).Should().Implement<IWorldTerrainView>();
        typeof(IWorldReadModel).Should().Implement<IWorldCombatView>();
        typeof(IWorldReadModel).Should().Implement<IWorldInventoryView>();
        typeof(IWorldReadModel).Should().Implement<IWorldEconomyView>();
        typeof(IWorldReadModel).Should().Implement<IWorldConstructionView>();
        typeof(MultiplayerSession).Should().Implement<IWorldSession>();

        Assembly[] renamedAssemblies =
        [
            typeof(WorldGameplayScene).Assembly,
            typeof(MultiplayerSession).Assembly,
            typeof(IWorldSession).Assembly,
            typeof(HudOverlayRenderer).Assembly,
            typeof(SkillCatalog).Assembly,
            typeof(TrueTypeFontLoader).Assembly,
            typeof(PredictionReconciler).Assembly,
        ];
        foreach (Assembly assembly in renamedAssemblies)
        {
            Type[] types = [.. assembly.GetTypes().Where(static t => !IsCompilerOrCoverageType(t))];
            types.Select(static t => t.Name)
                .Should().NotContain(
                    name => name.Contains("Nalix", StringComparison.Ordinal) || name.Contains("Client", StringComparison.Ordinal),
                    because: $"types in {assembly.GetName().Name} should use clean domain names without Nalix* or Client* prefixes");
            types.Select(static t => t.Namespace ?? string.Empty)
                .Should().NotContain(
                    ns => ns.EndsWith(".Client", StringComparison.Ordinal),
                    because: $"namespaces in {assembly.GetName().Name} should avoid trailing .Client segments");
        }

        // CQRS & ISP: renderers accept read-only IWorldReadModel instead of mutation session.
        MethodInfo? worldRender = typeof(WorldSceneRenderer).GetMethod(nameof(WorldSceneRenderer.Render));
        worldRender.Should().NotBeNull();
        worldRender!.GetParameters()[0].ParameterType.Should().Be<IWorldReadModel>();

        MethodInfo? hudRender = typeof(HudOverlayRenderer).GetMethod(nameof(HudOverlayRenderer.Render));
        hudRender.Should().NotBeNull();
        hudRender!.GetParameters()[0].ParameterType.Should().Be<IWorldReadModel>();

        // DIP: renderers accept IVectorArtLibrary injection.
        typeof(WorldSceneRenderer).GetConstructors()[0].GetParameters()
            .Should().Contain(p => p.ParameterType == typeof(IVectorArtLibrary));
        typeof(HudOverlayRenderer).GetConstructors()[0].GetParameters()
            .Should().Contain(p => p.ParameterType == typeof(IVectorArtLibrary));

        // Script folder strictly holds run-server.ps1 & run-client.ps1 only.
        string? artRoot = VectorArtValidator.TryFindArtRootDirectory();
        string repoRoot = DesktopTestPaths.FindRepoRoot(artRoot!);

        Type[] abstractionTypes = [.. typeof(IWorldSession).Assembly.GetTypes().Where(static t => !IsCompilerOrCoverageType(t))];
        abstractionTypes.Select(static t => t.Namespace ?? string.Empty)
            .Should().AllSatisfy(ns => ns.Should().StartWith("Carbon.Desktop.Abstractions."));
        Directory.GetFiles(Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Abstractions"), "*.cs", SearchOption.TopDirectoryOnly)
            .Should().BeEmpty("all abstractions should live inside domain subfolders");
        string scriptDir = Path.Combine(repoRoot, "script");
        string[] ps1Files =
        [
            .. Directory.GetFiles(scriptDir, "*.ps1")
                .Select(static f => Path.GetFileName(f)!)
                .OrderBy(static n => n, StringComparer.Ordinal),
        ];
        ps1Files.Should().Equal("run-client.ps1", "run-server.ps1");
        Directory.GetFiles(scriptDir, "*.bat").Should().BeEmpty();
        Directory.GetFiles(scriptDir, "*.cmd").Should().BeEmpty();
        Directory.GetFiles(scriptDir, "*.sh").Should().BeEmpty();
    }

    [Fact]
    public void Desktop_Assemblies_Have_Zero_Root_Files_And_No_Domain_Duplication()
    {
        string repoRoot = DesktopTestPaths.FindRepoRoot(AppContext.BaseDirectory);
        string[] guardedProjects =
        [
            Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Abstractions"),
            Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Networking"),
            Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Rendering"),
        ];

        foreach (string projDir in guardedProjects)
        {
            string[] rootCsFiles = Directory.GetFiles(projDir, "*.cs", SearchOption.TopDirectoryOnly);
            rootCsFiles.Should().BeEmpty($"domain files in {Path.GetFileName(projDir)} must live in domain subfolders");
        }

        string craftWidgetPath = Path.Combine(repoRoot, "desktop", "Carbon.Desktop.Hud", "Crafting", "CraftingModalWidget.cs");
        string craftWidgetSource = File.ReadAllText(craftWidgetPath);
        craftWidgetSource.Should().NotContain("CanCraftFromSpan", "crafting eligibility logic belongs in PlayerInventoryLayout");
        craftWidgetSource.Should().NotContain("CountBagItem", "bag counting logic belongs in PlayerInventoryLayout");
    }

    // Compiler-generated helpers (e.g. <PrivateImplementationDetails>+__StaticArrayInitTypeSize=16) and Coverlet (CI "XPlat Code Coverage") types.
    private static bool IsCompilerOrCoverageType(Type type)
    {
        for (Type? cursor = type; cursor is not null; cursor = cursor.DeclaringType)
        {
            if (cursor.Name.StartsWith('<') ||
                cursor.IsDefined(typeof(CompilerGeneratedAttribute), false) ||
                cursor.Namespace?.StartsWith("Coverlet.", StringComparison.Ordinal) == true)
            {
                return true;
            }
        }

        return false;
    }
}
