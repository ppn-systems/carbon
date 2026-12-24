// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enhancement;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The one rule of what a forge attempt needs from the bag, asked by the server, the session and the window.</summary>
public sealed class EnhancementStockTests
{
    private const uint Ingot = 1;
    private const uint Catalyst = 2;
    private const uint Scroll = 3;

    private static readonly EnhancementStep s_step = new(5, 500, 500, 0, 0, 10, [new RecipeIngredient(Ingot, 3), new RecipeIngredient(Catalyst, 1)]);

    [Theory]
    [InlineData(3, 1, 0, 0U, EnhancementStock.Ok)]
    [InlineData(2, 1, 0, 0U, EnhancementStock.MissingMaterial)]
    [InlineData(3, 0, 0, 0U, EnhancementStock.MissingMaterial)]
    [InlineData(3, 1, 1, Scroll, EnhancementStock.Ok)]
    [InlineData(3, 1, 0, Scroll, EnhancementStock.MissingProtection)]
    [InlineData(2, 1, 0, Scroll, EnhancementStock.MissingMaterial)]
    [InlineData(3, 1, 0, Catalyst, EnhancementStock.MissingMaterial)]
    [InlineData(3, 2, 0, Catalyst, EnhancementStock.Ok)]
    [InlineData(3, 1, 0, Ingot, EnhancementStock.MissingMaterial)]
    [InlineData(4, 1, 0, Ingot, EnhancementStock.Ok)]
    public void CheckStock_AnswersFromTheBag(int ingots, int catalysts, int scrolls, uint protection, EnhancementStock expected)
    {
        ItemSlot[] bag =
        [
            ingots > 0 ? new ItemSlot(Ingot, ingots) : ItemSlot.Empty,
            catalysts > 0 ? new ItemSlot(Catalyst, catalysts) : ItemSlot.Empty,
            scrolls > 0 ? new ItemSlot(Scroll, scrolls) : ItemSlot.Empty,
        ];

        ItemEnhancementPolicy.CheckStock(bag, s_step, protection).Should().Be(expected);
    }

    [Theory]
    [InlineData(0U, 3)]
    [InlineData(Scroll, 3)]
    [InlineData(Catalyst, 3)]
    [InlineData(Ingot, 4)]
    public void NeededQuantity_CountsAScrollThatIsTheMaterialOnTop(uint protection, int needed) =>
        ItemEnhancementPolicy.NeededQuantity(new RecipeIngredient(Ingot, 3), protection).Should().Be(needed);
}
