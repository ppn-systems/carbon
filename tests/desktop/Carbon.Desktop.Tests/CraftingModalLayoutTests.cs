// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class CraftingModalLayoutTests
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(1024, 600)]
    [InlineData(2560, 1440)]
    public void GetIngredientRect_TheLongestRecipe_FitsBetweenTheUseTextAndTheStepper(int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(width, height);
        int most = 0;
        foreach (CraftingRecipe recipe in ItemRules.LoadShippedDefaults().Recipes.All)
        {
            most = System.Math.Max(most, recipe.Ingredients.Count);
        }

        most.Should().BeLessThanOrEqualTo(CraftingModalLayout.MaxIngredientRows, "the pane has a row for every ingredient");
        float previousBottom = CraftingModalLayout.GetUseRect(in layout).Bottom;
        for (int i = 0; i < CraftingModalLayout.MaxIngredientRows; i++)
        {
            RectangleF row = CraftingModalLayout.GetIngredientRect(in layout, i);
            row.Y.Should().BeGreaterThanOrEqualTo(previousBottom);
            previousBottom = row.Bottom;
        }

        previousBottom.Should().BeLessThanOrEqualTo(CraftingModalLayout.GetStepperRect(in layout).Y);
    }

    [Fact]
    public void GetRecipeRowRect_NineRows_StayInsideTheListCard()
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        RectangleF card = CraftingModalLayout.GetListCardRect(in layout);

        ListRows.Of(CraftingModalLayout.GetListBounds(in layout), 0).Y.Should().BeGreaterThanOrEqualTo(card.Y);
        ListRows.Of(CraftingModalLayout.GetListBounds(in layout), CraftingModalLayout.VisibleRows - 1).Bottom.Should().BeLessThanOrEqualTo(card.Bottom);
    }

    [Fact]
    public void ComputeCraftingLayout_AtTheSmallestCanvas_HoldsTheWholeWindow()
    {
        PlayerModalLayout crafting = PlayerModalTabs.ComputeCraftingLayout(1280, 720);

        crafting.PanelW.Should().Be(720f);
        crafting.PanelH.Should().Be(560f);
        crafting.Ox.Should().BeGreaterThan(0f);
        crafting.Oy.Should().BeGreaterThan(0f);
    }
}
