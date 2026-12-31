// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Favourites and pins kept per character, the Pin button, ingredient clicks and the pinned tracker.</summary>
[Collection(GameTextGroup.Name)]
public sealed class PinnedRecipeTests : IAsyncDisposable
{
    private readonly RecordingWorldSession _world = new();
    private readonly SubstituteWorldSession _window = new();
    private readonly CharacterMarks _marks = new();
    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-marks-").FullName;

    public PinnedRecipeTests()
    {
        _world.Items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _window.Inner.Items.Returns(_world.Items);
    }

    public async ValueTask DisposeAsync()
    {
        await _world.DisposeAsync().ConfigureAwait(true);
        await ((IAsyncDisposable)_window).DisposeAsync().ConfigureAwait(true);
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Marks_AreKeptPerCharacterAcrossARestart()
    {
        string path = Path.Combine(_directory, "settings.ini");
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        HeroStore heroes = new(path);
        _marks.Bind(heroes, first);
        _marks.ToggleFavorite(7).Should().BeTrue();
        _marks.TryTogglePin(3).Should().BeTrue();

        _marks.Bind(heroes, second);

        _marks.Favorites.Should().BeEmpty();
        _marks.Pins.Should().BeEmpty();

        CharacterMarks restarted = new();
        restarted.Bind(new HeroStore(path), first);
        restarted.Favorites.Should().Equal(7U);
        restarted.Pins.Should().Equal(3U);
    }

    [Fact]
    public void Pins_AreAtMostThreeAlsoFromAnEditedFile()
    {
        _marks.TryTogglePin(1).Should().BeTrue();
        _marks.TryTogglePin(2).Should().BeTrue();
        _marks.TryTogglePin(3).Should().BeTrue();

        _marks.TryTogglePin(4).Should().BeFalse();

        _marks.Pins.Should().Equal(1U, 2U, 3U);
        _marks.TryTogglePin(2).Should().BeTrue("unpinning is never refused");
        _marks.Pins.Should().Equal(1U, 3U);

        Guid character = Guid.NewGuid();
        string path = Path.Combine(_directory, "edited.ini");
        File.WriteAllText(path, $"pins.{character:n} = 1,2,2,3,4,5\n");
        CharacterMarks loaded = new();
        loaded.Bind(new HeroStore(path), character);
        loaded.Pins.Should().Equal(1U, 2U, 3U);
    }

    [Fact]
    public void PinButton_PinsTheSelectedRecipe()
    {
        CraftingModalWidget widget = new(_window, _window, _window, _window, new ItemCardFactory(_window, _window), marks: _marks);
        widget.Browser.Select(1);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);

        this.Click(widget, CraftingModalLayout.GetPinRect(in layout));

        _marks.Pins.Should().Equal(1U);
    }

    [Fact]
    public void ClickOnACraftedIngredient_SelectsItsRecipe()
    {
        CraftingRecipe[] recipes = [.. _world.Items.Rules.Recipes.All.ToArray()];
        CraftingRecipe MadeBy(uint item) => recipes.FirstOrDefault(r => r.Output.ItemId == item && r.Station != CraftingStation.Furnace)!;
        CraftingRecipe parent = recipes.First(r => r.Station != CraftingStation.Furnace && MadeBy(r.Ingredients[0].ItemId) is not null);
        CraftingRecipe child = MadeBy(parent.Ingredients[0].ItemId);
        CraftingModalWidget widget = new(_window, _window, _window, _window, new ItemCardFactory(_window, _window), marks: _marks);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        widget.Browser.Select((ushort)parent.Id);

        this.Click(widget, CraftingModalLayout.GetIngredientRect(in layout, 0));

        widget.Pane.RecipeId.Should().Be((ushort)child.Id);
    }

    [Fact]
    public void Tracker_ShowsHaveNeedFeeAndStationAndAnnouncesOnceWhenCraftable()
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All.ToArray()
            .First(r => r.Station != CraftingStation.None && _world.Items.TryGetCraftingFee(r, out long f) && f > 0);
        _ = _world.Items.TryGetCraftingFee(recipe, out long fee);
        PinnedCards tracker = new(_marks);
        ToastFeedWidget toasts = new();
        _world.LocalPlayerGold = fee;
        _world[0] = new ItemSlot(1, 1);
        _ = _marks.TryTogglePin(recipe.Id);
        tracker.Step(_world, _world, toasts);

        PinnedCard card = tracker[0];
        (string title, string meta, bool ready) = (card.Title, card.Meta, card.Ready);
        ReadOnlyMemory<PinnedIngredient> ingredients = card.Ingredients.AsMemory(0, card.IngredientCount);
        ready.Should().BeFalse();
        meta.Should().Contain(fee.ToString(System.Globalization.CultureInfo.InvariantCulture));
        ingredients.Length.Should().Be(recipe.Ingredients.Count);
        ingredients.Span[0].Count.Should().Be($"0/{recipe.Ingredients[0].Quantity}");
        ingredients.Span[0].ItemId.Should().Be(recipe.Ingredients[0].ItemId);
        ingredients.Span[0].Name.Should().Be(_world.Items.GetDisplayName(recipe.Ingredients[0].ItemId));
        ingredients.Span[0].Met.Should().BeFalse();
        toasts.Count.Should().Be(0);

        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _world[1 + i] = new ItemSlot(recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity);
        }

        tracker.Step(_world, _world, toasts);
        tracker.Step(_world, _world, toasts);
        _world[20] = new ItemSlot(1, 2);
        tracker.Step(_world, _world, toasts);

        tracker[0].Ready.Should().BeTrue();
        toasts.Count.Should().Be(1);
        toasts.DisplayText(0).Should().NotContain("×", "a repeat would be counted on the toast");
        title.Should().NotBeEmpty();
        tracker[0].Lit.Should().Be(PinnedCards.LitSeconds, "the line is lit with its notice");
        tracker.Fade(PinnedCards.LitSeconds);
        tracker.Step(_world, _world, toasts);
        tracker[0].Lit.Should().Be(0f, "it is lit once");
    }

    [Fact]
    public void Reduce_flashes_dims_the_light_of_a_ready_line() =>
        PinnedTrackerWidget.LitAlpha(PinnedCards.LitSeconds, reduceFlashes: true).Should()
            .BeLessThan((byte)(PinnedTrackerWidget.LitAlpha(PinnedCards.LitSeconds, reduceFlashes: false) / 2));

    [Fact]
    public void Tracker_DoesNotAnnounceWhatWasCraftableWhenPinned()
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All.ToArray().First(r => r.Station == CraftingStation.None);
        _world.LocalPlayerGold = 1_000_000L;
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _world[i] = new ItemSlot(recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity);
        }

        PinnedCards tracker = new(_marks);
        ToastFeedWidget toasts = new();
        _ = _marks.TryTogglePin(recipe.Id);
        tracker.Step(_world, _world, toasts);
        _world[20] = new ItemSlot(999, 1);
        tracker.Step(_world, _world, toasts);

        toasts.Count.Should().Be(0);
        tracker[0].Ready.Should().BeTrue();
    }

    [Fact]
    public void Tracker_UnchangedBag_AllocatesNothingAndKeepsItsLines()
    {
        _ = _marks.TryTogglePin(1);
        _world[0] = new ItemSlot(1, 1);
        PinnedCards tracker = new(_marks);
        tracker.Step(_world, _world, null);
        string title = tracker[0].Title;

        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, _ => tracker.Step(_world, _world, null));

        window.Bytes.Should().Be(0L);
        tracker[0].Title.Should().BeSameAs(title);
        new PinnedTrackerWidget(tracker).FullHeight(0).Should().BeGreaterThan(0f);
    }

    [Fact]
    public void Tracker_OnlyFreshnessChanges_AllocatesNothing()
    {
        _ = _marks.TryTogglePin(1);
        _world[0] = new ItemSlot(1, 1, FreshnessSeconds: 500f);
        PinnedCards tracker = new(_marks);
        tracker.Step(_world, _world, null);
        string title = tracker[0].Title;
        float freshness = 500f;

        AllocationResult window = AllocationProbe.Measure(200, warmupIterations: 200, _ =>
        {
            freshness -= 0.1f;
            _world[0] = new ItemSlot(1, 1, FreshnessSeconds: freshness);
            tracker.Step(_world, _world, null);
        });

        window.Bytes.Should().Be(0L);
        tracker[0].Title.Should().BeSameAs(title);
    }

    [Fact]
    public void Tracker_BagStillArriving_AnnouncesNothing()
    {
        CraftingRecipe recipe = _world.Items.Rules.Recipes.All.ToArray().First(r => r.Station == CraftingStation.None);
        _world.LocalPlayerGold = 1_000_000L;
        _world.IsInventoryLoaded = false;
        PinnedCards tracker = new(_marks);
        ToastFeedWidget toasts = new();
        _ = _marks.TryTogglePin(recipe.Id);
        _world[20] = new ItemSlot(999, 1);
        tracker.Step(_world, _world, toasts);
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _world[i] = new ItemSlot(recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity);
        }

        tracker.Step(_world, _world, toasts);
        _world.IsInventoryLoaded = true;
        tracker.Step(_world, _world, toasts);

        tracker[0].Ready.Should().BeTrue();
        toasts.Count.Should().Be(0);
    }

    [Fact]
    public void Tracker_NothingPinned_TakesNoRoom()
    {
        PinnedCards tracker = new(_marks);
        _ = _marks.TryTogglePin(1);
        tracker.Step(_world, _world, null);
        _ = _marks.TryTogglePin(1);

        tracker.Step(_world, _world, null);

        tracker.Count.Should().Be(0);
    }

    private void Click(CraftingModalWidget widget, RectangleF rect) =>
        _ = widget.TryHandleClick(new Vector2(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f)), 1280, 720, out _, out _);
}
