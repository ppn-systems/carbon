// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// A number a player reads is written with the marks of their language (ADR-141): <c>NumberText</c> writes it and
/// <c>DurationTextFormatter</c> writes a time. No other desktop code picks a culture or a numeric format.
/// </summary>
public sealed partial class NumberWritingTests
{
    /// <summary>The owners, and the files whose numbers no player reads or a player typed, each with its reason.</summary>
    private static readonly Dictionary<string, string> s_allowed = new(StringComparer.Ordinal)
    {
        ["app/Carbon.App.Abstractions/Localization/Text/NumberText.cs"] = "owner: every number a player reads",
        ["app/Carbon.App.Abstractions/Localization/Text/DurationTextFormatter.cs"] = "owner: every time a player reads",
        ["app/Carbon.App.Abstractions/Localization/TextArg.cs"] = "reads a digit string of a server notice",
        ["app/Carbon.App.Abstractions/Localization/KeyNames.cs"] = "the number in the name of a mouse button",
        ["app/Carbon.App.Abstractions/Localization/LocaleManifest.cs"] = "reads a file",
        ["app/Carbon.App.Abstractions/Configuration/Profiles/CharacterFacts.cs"] = "character id in a file",
        ["app/Carbon.App.Abstractions/Configuration/Launch/EnvironmentWords.cs"] = "reads environment variables",
        ["app/Carbon.App.Abstractions/Configuration/Launch/LaunchOptionsBuilder.cs"] = "reads environment variables",
        ["app/Carbon.App.Abstractions/Configuration/Profiles/HeroStore.cs"] = "character id in a file",
        ["app/Carbon.App.Abstractions/Configuration/Profiles/IdList.cs"] = "ids in a settings file",
        ["app/Carbon.App.Abstractions/Configuration/Profiles/IniEntries.cs"] = "entry names in a file",
        ["app/Carbon.App.Abstractions/Configuration/Settings/PixelArtPolicy.cs"] = "value in a settings file",
        ["app/Carbon.App.Abstractions/Configuration/Servers/FileUserServerStore.cs"] = "server file",
        ["app/Carbon.App.Abstractions/Configuration/Servers/ServerAddress.cs"] = "reads a typed address",
        ["app/Carbon.App.Abstractions/Configuration/Servers/ServerDirectory.cs"] = "server file and ids",
        ["app/Carbon.App.Abstractions/Configuration/SettingText.cs"] = "value in a settings file",
        ["app/Carbon.App.Abstractions/Configuration/Settings/UiScale.cs"] = "value in a settings file",
        ["app/Carbon.App.Abstractions/Configuration/Settings/WindowFileGroup.cs"] = "value in a settings file",
        ["app/Carbon.App.Abstractions/Diagnostics/LogFile.cs"] = "a log line",
        ["app/Carbon.App.Abstractions/Identity/FileRememberedAccountStore.cs"] = "account file",
        ["app/Carbon.App.Abstractions/Singleplayer/Storage/FileLocalWorldStore.cs"] = "world file",
        ["app/Carbon.App.Abstractions/Singleplayer/Storage/LocalWorldBackup.cs"] = "a backup file name",
        ["app/Carbon.App.Abstractions/Singleplayer/LocalWorldEnd.cs"] = "reads the day in the world's end file",
        ["app/Carbon.App.Abstractions/Singleplayer/WorldSeed.cs"] = "reads a typed seed",
        ["app/Carbon.App.Hud/Economy/Auction/Selling/AuctionSale.cs"] = "reads a typed price",
        ["app/Carbon.App.Hud/Economy/Auction/Browsing/AuctionBrowsing.cs"] = "compares strings",
        ["app/Carbon.App.Hud/Activities/Bounties/Rendering/BountyTextFormatter.cs"] = "id of an unnamed target",
        ["app/Carbon.App.Hud/Character/Skills/SkillGlyphRenderer.cs"] = "reads a colour",
        ["app/Carbon.App.Hud/Chat/Autocomplete/Sources/CoordinateSource.cs"] = "reads a typed coordinate",
        ["app/Carbon.App.Hud/Chat/Autocomplete/Sources/NumberSource.cs"] = "reads a typed number",
        ["app/Carbon.App.Hud/Settings/Diagnostics/DebugPanelText.cs"] = "a time of day of a log line",
        ["app/Carbon.App.Hud/Activities/Festivals/FestivalShopLabels.cs"] = "a date",
        ["app/Carbon.App.Hud/Social/Mail/LetterDraft.cs"] = "reads a typed amount",
        ["app/Carbon.App.Hud/Social/Mail/MailLabels.cs"] = "reads a typed amount",
        ["app/Carbon.App.Hud/Minimap/Exploration/ExploredMapFileName.cs"] = "a file name",
        ["app/Carbon.App.Hud/Economy/Storage/GuildVaultText.cs"] = "a time of day of a log line",
        ["app/Carbon.App.Networking/Singleplayer/LocalHostLaunchOptions.cs"] = "arguments and environment of the server process",
        ["app/Carbon.App.Rendering/Capture/PictureFolder.cs"] = "a file name",
        ["app/Carbon.App.Rendering/PostProcessing/CompositeShader.cs"] = "writes a shader constant",
        ["app/Carbon.App.Rendering/World/Terrain/ChunkTerrainRenderer.cs"] = "a log line",
        ["app/Carbon.App.Rendering/World/Terrain/TerrainShader.cs"] = "reads a shader constant",
        ["app/Carbon.App.VectorArt/Compilation/CvgGeometryParser.cs"] = "reads a colour",
        ["app/Carbon.App.VectorArt/Compilation/Rigs/RigLookCompiler.cs"] = "reads a colour",
        ["app/Carbon.App.VectorArt/Items/EnhancementTierStyles.cs"] = "badge of an enhancement level, below a thousand",
        ["desktop/Carbon.Desktop/Menu/DebugFactsSource.cs"] = "a port in an address",
        ["desktop/Carbon.Desktop/Diagnostics/FrameStatsSampler.cs"] = "a log line",
        ["desktop/Carbon.Desktop/Gameplay/Automation/RepairAutomation.cs"] = "environment variable and a log line",
        ["desktop/Carbon.Desktop/Gameplay/Automation/ForgeAutomation.cs"] = "environment variable and a log line",
        ["desktop/Carbon.Desktop/Menu/Browsing/LocalWorldList.cs"] = "searches by world seed",
        ["desktop/Carbon.Desktop/Menu/Browsing/Servers/ServerEntry.cs"] = "a port in an address",
        ["desktop/Carbon.Desktop/Menu/Browsing/Worlds/WorldDraft.cs"] = "a world seed",
        ["desktop/Carbon.Desktop/Menu/PlayTarget.cs"] = "id of a server",
        ["desktop/Carbon.Desktop/Scenes/Menus/LocalWorldRowPainter.cs"] = "a world seed",
        ["desktop/Carbon.Desktop/Scenes/WorldSceneTelemetry.cs"] = "a log line",
    };

    [Fact]
    public void DesktopCode_WritesNoNumberOutsideTheOwners()
    {
        Dictionary<string, List<string>> found = LocalizationStore.ParseSources("app", "desktop")
            .Select(source => (source.Path, Lines: Formatting(source.Tree).ToList()))
            .Where(source => source.Lines.Count > 0)
            .ToDictionary(source => source.Path, source => source.Lines, StringComparer.Ordinal);

        Violations.ShouldBeEmpty(
            found.Where(file => !s_allowed.ContainsKey(file.Key)).SelectMany(file => file.Value.Select(line => $"{file.Key}:{line}")),
            "write a number with GameText.Numbers or a TextArg and a time with DurationTextFormatter (ADR-141); " +
            "add a file to the list only when no player reads its number, with the reason");
        s_allowed.Keys.Where(path => !found.ContainsKey(path)).Should().BeEmpty("a file that formats nothing leaves the list");
    }

    [Theory]
    [InlineData("""gold.ToString("N0", CultureInfo.InvariantCulture)""", true)]
    [InlineData("""gold.ToString("N0")""", true)]
    [InlineData("""gold.ToString(CultureInfo.CurrentCulture)""", true)]
    [InlineData("""$"{share:F1}%" """, true)]
    [InlineData("""string.Format("{0:N0} gold", gold)""", true)]
    [InlineData("""gold.TryFormat(text, out int length, "0.##")""", true)]
    [InlineData("""when.ToString("dd/MM")""", false)]
    [InlineData("""$"{name}: {count}" """, false)]
    public void Guard_FindsANumericFormat(string expression, bool expected)
    {
        SyntaxTree tree = CSharpSyntaxTree.ParseText($"class Window {{ object Text => {expression}; }}");

        Formatting(tree).Any().Should().Be(expected);
    }

    [Fact]
    public void Vietnamese_SpellsItsUnits()
    {
        // The label under a status icon has room for the letter of its unit only (ADR-141 D7).
        Violations.ShouldBeEmpty(
            LocalizationStore.Tables["vi"]
                .Where(entry => !entry.Key.StartsWith("status_effects.short.", StringComparison.Ordinal) && Abbreviation().IsMatch(entry.Value))
                .Select(entry => $"vi {entry.Key} = {entry.Value}"),
            "running text says giáp, máu, giây and kim cương, not DEF, KC, SKIN or a bare s");
    }

    /// <summary>The places of <paramref name="tree"/> that name a culture or a numeric format.</summary>
    private static IEnumerable<string> Formatting(SyntaxTree tree)
    {
        foreach (SyntaxNode node in tree.GetRoot().DescendantNodes())
        {
            bool found = node switch
            {
                IdentifierNameSyntax name => name.Identifier.ValueText is "InvariantCulture" or "CurrentCulture",
                InterpolationFormatClauseSyntax clause => NumericFormat().IsMatch(clause.FormatStringToken.ValueText),
                LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) =>
                    CompositeFormat().IsMatch(literal.Token.ValueText) ||
                    (IsFormatArgument(literal) && NumericFormat().IsMatch(literal.Token.ValueText)),
                _ => false,
            };

            if (found)
            {
                yield return $"{tree.GetLineSpan(node.Span).StartLinePosition.Line + 1} {node}";
            }
        }
    }

    private static bool IsFormatArgument(LiteralExpressionSyntax literal) =>
        literal.Parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax call } } &&
        call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToString" or "TryFormat" };

    [GeneratedRegex(@"^(?:[NnFfPpDdCcEeGgXx]\d*|[0#,.]*[0#][0#,.]*%?)$")]
    private static partial Regex NumericFormat();

    [GeneratedRegex(@"\{\d+(?:,-?\d+)?:[NnFfPpDdCcEeGg0#]")]
    private static partial Regex CompositeFormat();

    [GeneratedRegex(@"\b(?:DEF|SKIN|KC)\b|\{[a-z_]+\}s(?!\p{L})")]
    private static partial Regex Abbreviation();
}
