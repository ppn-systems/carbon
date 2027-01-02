// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Hud.Codex;
using Carbon.App.Hud.Codex.Compendium;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Hud.Crafting;
using Carbon.App.Hud.Crafting.Enchanting;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Hud.Crafting.Recipes;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the enchanting, gem and crafting panes write is whole, in both languages.</summary>
[Collection(GameTextGroup.Name)]
public sealed class MakingWindowTextTests
{
    private const float LinePad = 8f;

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EnchantLine_NameAndEffect_EachStayInsideTheRow(string code) => In(code, (font, items) =>
    {
        float room = EnchantingLayout.LineRect(0f, 0f, 0).Width - (LinePad * 2f);
        foreach (EnchantDefinition def in items.Rules.Enchantments.All.ToArray())
        {
            string name = EnchantLineText.Name(def, def.MaxRank);
            string effect = EnchantLineText.Effect(items.Rules, StarterGameCatalog.IronSword, def, def.MaxRank);
            Width(font, name, UiMetrics.BodyScale).Should().BeLessThanOrEqualTo(room, name);
            Width(font, effect, UiMetrics.BodyScale).Should().BeLessThanOrEqualTo(room, effect);
        }
    });

    [Theory]
    [InlineData((byte)13, "+7 max health")] // Hale Heart: 0.6 a level, 7.2 on a level-8 piece.
    [InlineData((byte)14, "+11 max mana")] // Arcane Lining: 0.9 a level, 10.8.
    public void EnchantLine_OfALevelScaledEnchant_SaysWhatThePieceGrants_Rounded(byte enchant, string text) => In("en", (_, items) =>
    {
        items.Rules.Enchantments.TryGet(enchant, out EnchantDefinition def).Should().BeTrue();

        EnchantLineText.Effect(items.Rules, 17u, def, def.MaxRank).Should().Be(text);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void GemEffect_OfEveryGem_StandsOnTwoLines(string code) => In(code, (font, items) =>
    {
        // Twelve kinds leave the words their narrowest room.
        float room = SocketLayout.EffectRect(0f, 0f, new ShelfShape(12, Gem.Levels)).Width;
        float socket = SocketLayout.SocketWordRect(0f, 0f, 0).Width;
        foreach (GemKind kind in Enum.GetValues<GemKind>())
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                Gem gem = Gem.Of(kind, level);
                for (int side = 0; side < 2; side++)
                {
                    string effect = GemText.Effect(items.Rules, gem, side == 0);
                    string line = GameText.Format("tooltip.socket", new TextArg("gem", GemText.Name(items.Rules, gem)), new TextArg("effect", effect));
                    FitsTwoLines(font, effect, room, UiMetrics.CaptionScale).Should().BeTrue(effect);
                    FitsTwoLines(font, line, socket, UiMetrics.CaptionScale).Should().BeTrue(line);
                }
            }
        }
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryForgeWord_FitsItsRoom(string code) => In(code, (font, items) =>
    {
        float notes = ForgeAnvilLayout.InfoWidth;
        float reason = ForgeAnvilLayout.GetReasonRect(0f, 0f).Width;
        foreach (ItemArchetype item in items.Rules.Items.All.ToArray())
        {
            string name = GameText.Format("inventory.enhanced_name", new TextArg("name", items.GetDisplayName(item.Id)), new TextArg("level", 12));
            FitsTwoLines(font, name, notes, UiMetrics.BodyScale).Should().BeTrue(name);
        }

        foreach (string key in (string[])["forge.no_gear", "forge.socket.none"])
        {
            FitsTwoLines(font, GameText.Get(key), notes, UiMetrics.BodyScale).Should().BeTrue(key);
        }

        foreach (string key in (string[])["forge.chance.no_change", "forge.chance.downgrade", "forge.chance.destroy"])
        {
            string line = GameText.Get(key) + "  " + GameText.Numbers.Percent(99.9d, 1);
            Width(font, line, UiMetrics.BodyScale).Should().BeLessThanOrEqualTo(notes, line);
        }

        Width(font, GameText.Get("forge.broken"), UiMetrics.TitleScale).Should().BeLessThanOrEqualTo(notes);
        foreach (string key in (string[])[
            "enchanting.cap_reached", "enchanting.no_scroll", "enchanting.pick_line", "enchanting.pool_empty", "forge.missing_materials", "forge.no_scroll",
            "forge.not_enough_gold", "forge.socket.need_gems", "forge.socket.pick_gem", "forge.station_missing"])
        {
            FitsTwoLines(font, GameText.Get(key), reason, UiMetrics.BodyScale).Should().BeTrue(GameText.Get(key));
        }
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void RecipeUse_OfEveryRecipe_StandsOnTwoLines(string code) => In(code, (font, items) =>
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        float room = CraftingModalLayout.GetUseRect(in layout).Width;
        SyncedFoodCatalog foods = new();
        foreach (CraftingRecipe recipe in items.Rules.Recipes.All.ToArray())
        {
            string use = ItemSummary.Of(items, recipe.Output.ItemId, foods);
            FitsTwoLines(font, use, room, UiMetrics.CaptionScale).Should().BeTrue(use);
        }
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void RecipeCount_StandsInTheTitleBar(string code) => In(code, (font, _) =>
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        string count = new CraftingText().Count(999, 999);

        font.MeasureString(count, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width
            .Should().BeLessThanOrEqualTo(CraftingModalLayout.GetCountRect(in layout).Width, count);
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void StationName_OfEveryStation_IsWholeWhereverItStands(string code) => In(code, (font, items) =>
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        float head = CraftingModalLayout.GetRightPaneRect(in layout).Right - UiMetrics.CardInset
            - CraftingModalLayout.GetStageRect(in layout).Right - UiMetrics.Space2;
        // The row's note ends where ItemRow cuts it: 14 units from the row's end, inside its 4 unit insets.
        float note = CraftingModalLayout.GetListBounds(in layout).Width - 14f - 8f - ItemCell.Small - UiMetrics.Space2;
        float codex = new CodexCompendiumLayout(CodexModalLayout.Compute(1280, 720)).UsesColumn.Width;
        long fee = items.Rules.Recipes.All.ToArray().Max(recipe => items.TryGetCraftingFee(recipe, out long gold) ? gold : 0L);
        fee.Should().BeGreaterThan(0);
        CraftingText text = new();

        foreach (CraftingStation station in Enum.GetValues<CraftingStation>())
        {
            string name = GameText.Get(CraftingStationNames.Key(station));
            string tracked = PinnedCards.MetaLine(name, fee);
            Width(font, tracked, PinnedTrackerWidget.TextScale).Should().BeLessThanOrEqualTo(PinnedTrackerWidget.TextWidth, tracked);
            Width(font, name, UiMetrics.CaptionScale).Should().BeLessThanOrEqualTo(codex, name);
            // The station shares its line with how many are owned.
            Width(font, name, UiMetrics.BodyScale).Should().BeLessThanOrEqualTo(head - UiMetrics.Space1 - Width(font, text.Owned(999), UiMetrics.BodyScale), name);

            string needs = GameText.Format("craft.need_station", new TextArg("station", name));
            Width(font, needs, UiMetrics.CaptionScale).Should().BeLessThanOrEqualTo(note, needs);
            string blocked = text.Reason(CraftBlock.Station, station);
            FitsTwoLines(font, blocked, CraftingModalLayout.GetReasonRect(in layout).Width, UiMetrics.BodyScale).Should().BeTrue(blocked);
        }
    });

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheName_OfWhatARecipeMakes_IsWholeInTheHead(string code) => In(code, (font, items) =>
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        float room = CraftingModalLayout.GetUseRect(in layout).Width;
        CraftingText text = new();

        foreach (CraftingRecipe recipe in items.Rules.Recipes.All.ToArray())
        {
            string title = text.Title(items.GetDisplayName(recipe.Output.ItemId), recipe.Output.Quantity);
            Width(font, title, CraftHeadView.TitleScale(font, title, room)).Should().BeLessThanOrEqualTo(room + 0.5f, title);
        }
    });

    private static void In(string code, Action<BitmapFont, SyncedItemCatalog> check)
    {
        string previous = GameText.Current.Language;
        try
        {
            _ = GameText.Initialize(code);
            SyncedItemCatalog items = new();
            items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
            LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
            using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(locale), 1f);
            check(font, items);
        }
        finally
        {
            _ = GameText.Current.SetLanguage(previous);
        }
    }

    private static float Width(BitmapFont font, string text, float scale) => font.MeasureString(text, scale: scale).Width;

    private static bool FitsTwoLines(BitmapFont font, string text, float room, float scale)
    {
        if (Width(font, text, scale) <= room)
        {
            return true;
        }

        for (int i = text.IndexOf(' ', StringComparison.Ordinal); i >= 0; i = text.IndexOf(' ', i + 1))
        {
            if (Width(font, text[..i], scale) <= room && Width(font, text[(i + 1)..], scale) <= room)
            {
                return true;
            }
        }

        return false;
    }
}
