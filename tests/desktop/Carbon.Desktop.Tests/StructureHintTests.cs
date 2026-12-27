// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Build;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Structures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the build palette says a structure does (ADR-125).</summary>
[Collection(GameTextGroup.Name)]
public sealed class StructureHintTests
{
    private const float Pad = 8f;

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryPieceButWallsDoorsAndFloors_SaysWhatItDoesOnOneLine(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale), 1f);
            RectangleF panel = BuildPaletteLayout.ComputePanelBounds(1280, 720);
            float room = BuildPaletteLayout.GetInspectorRect(in panel).Width - (Pad * 2f);
            foreach (StructureDefinition piece in Pieces())
            {
                string hint = piece.Cosiness > 0 && GameText.StructureHint(piece.Type).Length == 0
                    ? GameText.Format("build.palette.decoration", new TextArg("n", piece.Cosiness))
                    : GameText.StructureHint(piece.Type);

                hint.Should().NotBeEmpty($"{piece.Type} has neither a hint nor cosiness");

                // A player without the hammer reads why on the same line.
                string need = GameText.Format("build.palette.need_hammer", new TextArg("tier", ItemRules.RequiredBuildToolTier(piece.ToolTier)));
                float used = Width(font, hint) + Width(font, need) + Pad;
                used.Should().BeLessThanOrEqualTo(room, $"{piece.Type}: {hint}");
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryStation_HasAHintOfItsOwn(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);

            foreach (StructureDefinition piece in Pieces().Where(static piece => piece.Category == StructureCategory.Station))
            {
                GameText.StructureHint(piece.Type).Should().NotBeEmpty($"{piece.Type} is a station");
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    [Fact]
    public void AWall_ShowsNoHint() => GameText.StructureHint(StructureKind.WoodWall).Should().BeEmpty();

    [Fact]
    public void TheMarketStall_IsADecoration()
    {
        StructureCatalog.LoadEmbedded().TryGet(StructureKind.MarketStall, out StructureDefinition stall).Should().BeTrue();

        stall.Category.Should().Be(StructureCategory.Furniture);
        stall.Cosiness.Should().Be(2);
    }

    private static StructureDefinition[] Pieces() =>
    [
        .. StructureCatalog.LoadEmbedded().Definitions
            .Where(static piece => piece.Buildable && piece.Category is not (StructureCategory.Wall or StructureCategory.Door or StructureCategory.Floor)),
    ];

    private static float Width(BitmapFont font, string text) =>
        font.MeasureString(text, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;
}
