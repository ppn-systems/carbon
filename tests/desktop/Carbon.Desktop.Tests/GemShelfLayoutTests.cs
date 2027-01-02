// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Crafting.Drilling;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The gem pages hold together with one, two and twelve kinds of gem: the shelf's words share one left edge close to its
/// cells, nothing overlaps or leaves the page, and the longest texts fit in both languages (prompt 491).
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class GemShelfLayoutTests
{
    private const float NearCells = 24f;

    public static TheoryData<int, int> Bags => new()
    {
        { 1, 1 }, { 1, Gem.Levels }, { 2, 1 }, { 2, 3 }, { Gem.Kinds, 1 }, { Gem.Kinds, Gem.Levels },
    };

    [Theory]
    [MemberData(nameof(Bags))]
    public void ShelfWords_ShareOneLeftEdge_RightAfterTheCells(int kinds, int levels)
    {
        ShelfShape shape = new(kinds, levels);
        RectangleF[] words = Words(shape);

        words.Select(word => word.X).Distinct().Should().ContainSingle();
        SocketLayout.ShelfOpenRect(0f, 0f, shape).X.Should().Be(words[0].X);
        float lastCell = Cells(shape).Max(cell => cell.Right);
        (words[0].X - lastCell).Should().BeInRange(1f, NearCells);
    }

    [Theory]
    [MemberData(nameof(Bags))]
    public void ShelfRows_FollowWhatTheBagHolds(int kinds, int levels)
    {
        ShelfShape shape = new(kinds, levels);
        float lastKindRow = SocketLayout.KindRect(0f, 0f, kinds - 1).Bottom;

        (SocketLayout.LevelRect(0f, 0f, shape, 0).Y - lastKindRow).Should().BeInRange(ItemCell.Gap + 1f, UiMetrics.Space3, "the levels stand apart from the kinds");
    }

    [Theory]
    [MemberData(nameof(Bags))]
    public void NothingOnTheShelf_Overlaps_OrLeavesThePage(int kinds, int levels)
    {
        ShelfShape shape = new(kinds, levels);
        List<RectangleF> parts =
        [
            .. Cells(shape),
            .. Words(shape),
            SocketLayout.ShelfOpenRect(0f, 0f, shape),
            ForgeAnvilLayout.GetForgeButtonRect(0f, 0f),
            ForgeAnvilLayout.GetReasonRect(0f, 0f),
            ForgeAnvilLayout.GetStageRect(0f, 0f),
        ];

        ApartAndInside(parts, ForgeAnvilLayout.GetDetailCardRect(0f, 0f));
    }

    [Fact]
    public void TheNotesBesideTheStage_LeaveTheWayToCombineItsOwnPlace()
    {
        List<RectangleF> parts =
        [
            ForgeAnvilLayout.GetNoteRect(0f, 0f, 0f, 40f),
            SocketLayout.SocketWordRect(0f, 0f, 0),
            SocketLayout.SocketWordRect(0f, 0f, 1),
            DrillPaneView.ToldRect(0f, 0f),
            SocketLayout.CombineOpenRect(0f, 0f),
        ];

        ApartAndInside(parts, ForgeAnvilLayout.GetDetailCardRect(0f, 0f));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(Gem.Kinds, Gem.Levels)]
    public void CombinePage_KeepsTheTitleOnTheLineOfTheLevels_AndNothingOverlaps(int kinds, int levels)
    {
        RectangleF title = CombineLayout.TitleRect(0f, 0f, levels);
        RectangleF last = CombineLayout.LevelRect(0f, 0f, levels - 1);
        List<RectangleF> parts =
        [
            .. Enumerable.Range(0, kinds).Select(place => CombineLayout.KindRect(0f, 0f, place)),
            .. Enumerable.Range(0, levels).Select(place => CombineLayout.LevelRect(0f, 0f, place)),
            title,
            CombineLayout.RoughWordRect(0f, 0f, kinds),
            CombineLayout.RoughRect(0f, 0f, kinds),
            CombineLayout.CutRect(0f, 0f, kinds),
            CombineLayout.CutHintRect(0f, 0f, kinds),
            CombineLayout.StageRect(0f, 0f),
            CombineLayout.EffectRect(0f, 0f, 0, 0),
            CombineLayout.EffectRect(0f, 0f, 1, 2),
            CombineLayout.OneRect(0f, 0f),
            CombineLayout.AllRect(0f, 0f),
            CombineLayout.ReasonRect(0f, 0f),
        ];

        title.Y.Should().Be(last.Y);
        title.Height.Should().Be(last.Height);
        (title.X - last.Right).Should().BeInRange(1f, NearCells);
        CombineLayout.LevelRect(0f, 0f, 0).X.Should().Be(CombineLayout.StageRect(0f, 0f).X);
        ApartAndInside(parts, ForgeAnvilLayout.GetWideCardRect(0f, 0f));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(Gem.Kinds)]
    public void RoughGems_StandRightUnderTheLastRowOfKinds(int kinds)
    {
        float lastRow = CombineLayout.KindRect(0f, 0f, kinds - 1).Bottom;

        (CombineLayout.RoughWordRect(0f, 0f, kinds).Y - lastRow).Should().BeInRange(ItemCell.Gap, NearCells);
    }

    [Fact]
    public void TheArrow_PointsFromTheTakenGemsToTheMadeOne_AndIsLarge()
    {
        RectangleF arrow = CombineLayout.ArrowRect(0f, 0f);

        arrow.X.Should().BeGreaterThan(CombineLayout.TakenRect(0f, 0f, 2).Right);
        arrow.Right.Should().BeLessThan(CombineLayout.MadeRect(0f, 0f).X);
        arrow.Width.Should().BeGreaterThanOrEqualTo(ItemCell.Large * 1.5f);
        arrow.Height.Should().BeGreaterThanOrEqualTo(ItemCell.Small);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void LongestWords_FitTheNarrowestRoom(string code)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            SyncedItemCatalog items = new();
            items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
            LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(locale), 1f);

            ShelfShape full = new(Gem.Kinds, Gem.Levels);
            float words = SocketLayout.KindWordRect(0f, 0f, full).Width;
            float title = CombineLayout.TitleRect(0f, 0f, Gem.Levels).Width;
            float column = CombineLayout.EffectRect(0f, 0f, 0, 0).Width;

            Fits(font, GameText.Format("forge.socket.carried", new TextArg("count", 999)), words, UiMetrics.CaptionScale);
            Fits(font, GameText.Get("forge.combine.open"), SocketLayout.ShelfOpenRect(0f, 0f, full).Width, UiMetrics.BodyScale);
            Fits(font, GameText.Get("forge.combine.open"), SocketLayout.CombineOpenRect(0f, 0f).Width, UiMetrics.BodyScale);
            FitsTwoLines(font, GameText.Get("forge.socket.remove_hint"), words, UiMetrics.CaptionScale);
            FitsTwoLines(font, GameText.Get("forge.combine.none"), SocketLayout.NoGemRect(0f, 0f).Width, UiMetrics.BodyScale);
            foreach (GemKind kind in Enum.GetValues<GemKind>())
            {
                // The shelf names the shown kind under its key of the same spelling.
                Fits(font, GameText.Get($"gem.kind.{kind.ToString().ToLowerInvariant()}"), words, UiMetrics.BodyScale);
                for (int level = 1; level <= Gem.Levels; level++)
                {
                    string name = items.GetDisplayName(items.Rules.Gems.ItemOf(Gem.Of(kind, level)));
                    TextArg gem = new("gem", name);
                    TextArg have = new("have", 999);
                    Fits(font, GameText.Format("forge.combine.have", gem, have, new TextArg("need", 3)), title, UiMetrics.BodyScale);
                    Fits(font, GameText.Format("forge.combine.last", gem, have), title, UiMetrics.BodyScale);
                    Fits(font, $"{GameText.Get("forge.combine.now")}: {name}", column, UiMetrics.CaptionScale);
                    Fits(font, $"{GameText.Get("forge.combine.next")}: {name}", column, UiMetrics.CaptionScale);
                }
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static RectangleF[] Words(ShelfShape shape) =>
        [SocketLayout.KindWordRect(0f, 0f, shape), SocketLayout.CarriedRect(0f, 0f, shape), SocketLayout.EffectRect(0f, 0f, shape)];

    private static IEnumerable<RectangleF> Cells(ShelfShape shape) =>
        Enumerable.Range(0, shape.Kinds).Select(place => SocketLayout.KindRect(0f, 0f, place))
            .Concat(Enumerable.Range(0, shape.Levels).Select(place => SocketLayout.LevelRect(0f, 0f, shape, place)));

    private static void ApartAndInside(List<RectangleF> parts, RectangleF page)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            parts[i].Width.Should().BePositive();
            (parts[i].X >= page.X && parts[i].Y >= page.Y && parts[i].Right <= page.Right && parts[i].Bottom <= page.Bottom)
                .Should().BeTrue($"{parts[i]} stays inside {page}");
            for (int j = i + 1; j < parts.Count; j++)
            {
                bool meet = parts[i].X < parts[j].Right && parts[j].X < parts[i].Right && parts[i].Y < parts[j].Bottom && parts[j].Y < parts[i].Bottom;
                meet.Should().BeFalse($"{parts[i]} and {parts[j]} do not overlap");
            }
        }
    }

    private static void Fits(BitmapFont font, string text, float room, float scale) =>
        font.MeasureString(text, scale: scale).Width.Should().BeLessThanOrEqualTo(room, text);

    private static void FitsTwoLines(BitmapFont font, string text, float room, float scale)
    {
        bool fits = font.MeasureString(text, scale: scale).Width <= room;
        for (int i = text.IndexOf(' ', StringComparison.Ordinal); !fits && i >= 0; i = text.IndexOf(' ', i + 1))
        {
            fits = font.MeasureString(text.AsSpan(0, i), TextLayoutOptions.Default, scale).Width <= room
                && font.MeasureString(text.AsSpan(i + 1), TextLayoutOptions.Default, scale).Width <= room;
        }

        fits.Should().BeTrue(text);
    }
}
