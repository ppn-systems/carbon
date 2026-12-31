// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Crafting.Enhancing;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The window's side of striking until it rises (ADR-197 D4).</summary>
public sealed class ForgeSeriesWindowTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly ForgeAnvilModalWidget _forge;

    public ForgeSeriesWindowTests()
    {
        _forge = new ForgeAnvilModalWidget(_world, _world, new ItemCardFactory(_world, _world));
        _world.Inner.Items.Returns(_items);
        _world.Inner.IsNearForgeStation().Returns(true);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _world.Inner.LocalPlayerGold.Returns(1_000_000_000L);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(0, (byte)1)]
    [InlineData(1, (byte)10)]
    [InlineData(2, (byte)100)]
    public void AChip_ThenThePress_AsksForThatManyAttempts(int chip, byte attempts)
    {
        this.Sword(level: 1);

        this.Click(Chip(chip)).Should().BeNull("a chip only chooses");

        this.Click(Button()).Should().BeOfType<EnhanceRequest>().Which.Attempts.Should().Be(attempts);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ASeriesThatCouldBreakThePiece_TakesASecondPress(int chip)
    {
        this.Sword(level: _items.Rules.Enhancement.DestroyMinLevel);
        _ = this.Click(Chip(chip));

        this.Click(Button()).Should().BeNull("the first press only warns");
        _forge.Enhance.Attempts.IsArmed.Should().BeTrue();

        this.Click(Button()).Should().BeOfType<EnhanceRequest>();
    }

    [Fact]
    public void ASingleAttemptOnThatPiece_TakesOnePress()
    {
        this.Sword(level: _items.Rules.Enhancement.DestroyMinLevel);

        this.Click(Button()).Should().BeOfType<EnhanceRequest>();
    }

    [Fact]
    public void AnotherChipOrAnotherPiece_TakesTheFirstPressBack()
    {
        this.Sword(level: _items.Rules.Enhancement.DestroyMinLevel);
        _ = this.Click(Chip(1));
        _ = this.Click(Button());

        _ = this.Click(Chip(2));

        _forge.Enhance.Attempts.IsArmed.Should().BeFalse();
        this.Click(Button()).Should().BeNull();
    }

    [Fact]
    public void TheCount_IsKeptWhileTheWindowIsOpenAndResetByAnotherPieceAndByClosing()
    {
        AttemptChoice choice = new();
        choice.Follow(0, 5U);
        choice.Pick(2);
        choice.Follow(0, 5U);
        choice.Count.Should().Be(100, "the same piece keeps the choice");

        choice.Follow(1, 5U);
        choice.Count.Should().Be(1, "another piece starts at one");

        choice.Pick(1);
        choice.Reset();
        choice.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void TheHammer_StrikesOneShortVolleyForAnyCount(int attempts)
    {
        SmithRhythm rhythm = SmithRhythm.Of(attempts);

        (rhythm.Period * rhythm.Blows).Should().BeLessThanOrEqualTo(2f);
        rhythm.Blows.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData(SeriesStop.Reached, 4, 6, 7)]
    [InlineData(SeriesStop.Reached, 5, 8, 8)]
    [InlineData(SeriesStop.Broken, 3, 9, 0)]
    [InlineData(SeriesStop.ShortOfGold, 23, 6, 6)]
    [InlineData(SeriesStop.ShortOfMaterial, 1, 6, 6)]
    [InlineData(SeriesStop.ShortOfProtection, 2, 6, 6)]
    [InlineData(SeriesStop.CountUsed, 10, 6, 6)]
    [InlineData(SeriesStop.CountUsed, 10, 6, 5)]
    public void TheSentence_SaysWhyTheSeriesEndedAndAfterHowMany(SeriesStop stop, int attempts, byte before, byte after)
    {
        ForgeSeriesView series = new(
            (ushort)StarterGameCatalog.IronSword, attempts, before, after, stop, EnhancementOutcome.NoChange, false, 0, 10L, 0, []);

        string sentence = ForgeSeriesText.Describe(new CachedText(), series);

        sentence.Should().NotStartWith("forge.", "every key is in the locale files");
        if (stop is not SeriesStop.Reached || attempts > 1)
        {
            sentence.Should().Contain(attempts.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    private static Vector2 Chip(int index)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        return Centre(ForgeAnvilLayout.GetAttemptRect(ox, oy, index));
    }

    private static Vector2 Button()
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        return Centre(ForgeAnvilLayout.GetSeriesButtonRect(ox, oy));
    }

    private IForgeRequest? Click(Vector2 at) => _forge.Click(at, Width, Height);

    // A sword at the level with everything its next step takes, chosen on the anvil.
    private void Sword(byte level)
    {
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: level);
        ItemEnhancementRules.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
        _world.Inventory[0] = sword;
        for (int i = 0; i < step!.Materials.Length; i++)
        {
            _world.Inventory[10 + i] = new ItemSlot(step.Materials[i].ItemId, (ushort)step.Materials[i].Quantity);
        }

        _ = _forge.ResolveTargetSlot();
    }
}
