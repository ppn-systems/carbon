// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The crafting window as it was before it was split into parts (prompt 268): every frame it draws, over each tab, the
/// ready filter, a search, each reason a craft is blocked, a pinned recipe and the cards, what a click sends and leaves
/// chosen over a raster of pointer positions, and where the keyboard goes.
/// </summary>
[Collection("GameText")]
public sealed class CraftingWindowRecordTests : IDisposable
{
    private const int Raster = 9;

    private static readonly (int Width, int Height)[] s_views = [(1280, 720), (800, 600)];

    private readonly ILocalizer _previous = GameText.Current;
    private readonly WindowRecordStage _stage = new();

    public CraftingWindowRecordTests()
    {
        GameText.Current = new KeyLocalizer();
        _stage.Items.Apply(CraftingExplainTests.Catalog("items", "recipes", "enhancement", "repair", "crafting_fees")).Should().BeTrue();
        _stage.World.Inner.LocalPlayerGold.Returns(1_000_000L);
        _stage.World.Inner.IsReady.Returns(false);
        _stage.State.ActivePlayerTab = PlayerModalTab.Crafting;
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _stage.Dispose();
    }

    private CraftingTab Tab => _stage.Hud.CraftingTab;

    [Fact]
    public void TheWindow_DrawsTheRecordedFrames()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        CraftingRecipe bench = this.First(static r => r.Station == CraftingStation.Workbench);
        CraftingRecipe forge = this.First(static r => r.Station == CraftingStation.Forge);
        this.Give(hand);
        foreach ((int width, int height) in s_views)
        {
            PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(width, height);
            for (int tab = 0; tab < CraftingText.TabKeys.Length; tab++)
            {
                this.Press(CraftingModalLayout.GetFilterTabRect(in layout, tab), width, height);
                actual[$"tab {tab} {width}"] = _stage.Picture(this.Tab, width, height, null);
            }

            this.Press(CraftingModalLayout.GetFilterTabRect(in layout, 0), width, height);
            this.Press(CraftingModalLayout.GetReadyRect(in layout), width, height);
            actual[$"ready {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetReadyRect(in layout)));
            this.Press(CraftingModalLayout.GetReadyRect(in layout), width, height);

            this.Choose(hand);
            actual[$"over close {width}"] = _stage.Picture(this.Tab, width, height, new Vector2(layout.Ox + layout.PanelW - 16f, layout.Oy + 16f));
            actual[$"over row {width}"] = _stage.Picture(this.Tab, width, height, this.RowPoint(in layout, 2));
            actual[$"over output {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetOutputIconRect(in layout)));
            actual[$"over ingredient {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetIngredientRect(in layout, 1)));
            actual[$"over craft {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetCraftButtonRect(in layout)));
            actual[$"over pin {width}"] = _stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetPinRect(in layout)));

            actual[$"wheeled {width}"] = _stage.Picture(
                this.Tab, width, height, null, () => _ = this.Tab.HandleWheel(this.Pointer(default, width, height), 4));

            _stage.State.CraftingSearch.SetText("sword");
            actual[$"searched {width}"] = _stage.Picture(this.Tab, width, height, null);
            _stage.State.CraftingSearch.SetText("nothing is called this");
            actual[$"no result {width}"] = _stage.Picture(this.Tab, width, height, this.RowPoint(in layout, 0));
            _stage.State.CraftingSearch.Clear();
        }

        this.Choose(hand);
        actual["ready to craft"] = _stage.Picture(this.Tab, 1280, 720, null);
        _ = _stage.State.Marks.TryTogglePin(hand.Id);
        actual["pinned"] = _stage.Picture(this.Tab, 1280, 720, null);
        Array.Clear(_stage.World.Inventory);
        _stage.World.Inner.StorageRevision.Returns(1);
        actual["lacks material"] = _stage.Picture(this.Tab, 1280, 720, null);

        this.Choose(bench);
        this.Give(bench);
        actual["out of reach"] = _stage.Picture(this.Tab, 1280, 720, null);
        this.StandByTheCrafters();
        this.Choose(forge);
        this.Give(forge);
        _stage.World.Inner.StorageRevision.Returns(2);
        actual["in reach"] = _stage.Picture(this.Tab, 1280, 720, null);
        _stage.World.Inner.LocalPlayerGold.Returns(0L);
        actual["lacks gold"] = _stage.Picture(this.Tab, 1280, 720, null);
        _stage.World.Inner.LocalPlayerGold.Returns(1_000_000L);

        this.Choose(hand);
        this.FillTheBag(hand);
        _stage.World.Inner.StorageRevision.Returns(3);
        actual["no room"] = _stage.Picture(this.Tab, 1280, 720, null);

        actual.Should().BeEquivalentTo(s_frames);
    }

    [Fact]
    public void AClick_SendsAndChoosesWhatWasRecorded()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        CraftingRecipe parent = this.First(r => r.Station != CraftingStation.Furnace && this.MadeBy(r.Ingredients[0].ItemId) is not null);
        this.Give(hand);
        actual["clicks"] = this.Clicks(1280, 720, hand);
        actual["clicks small"] = this.Clicks(800, 600, parent);

        actual.Should().BeEquivalentTo(s_clicks);
    }

    [Fact]
    public void TheKeyboard_RingsTheRecordedControls()
    {
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        this.Give(hand);
        this.Choose(hand);
        _ = _stage.Picture(this.Tab, 1280, 720, null);
        HudFocusTargets targets = new();

        this.Tab.CollectFocus(targets, _stage.World, 1280, 720);

        StringBuilder rings = new();
        for (int i = 0; i < targets.Count; i++)
        {
            RectangleF ring = targets[i];
            _ = rings.Append(WindowRecordStage.Text(in ring)).Append(';');
        }

        $"{targets.Count} {WindowRecordStage.Digest(rings)}".Should().Be(RecordedRings);
    }

    private HudPointer Pointer(Vector2 point, int width, int height) =>
        new(_stage.World, _stage.World, null!, null!, point, width, height);

    // What a click at every place of a raster does to a window just opened on the same bag.
    private string Clicks(int width, int height, CraftingRecipe chosen)
    {
        StringBuilder answers = new();
        for (int y = 0; y < height; y += Raster)
        {
            for (int x = 0; x < width; x += Raster)
            {
                CharacterMarks marks = new();
                CraftingModalWidget widget = new(marks: marks);
                widget.Browser.Select((ushort)chosen.Id);
                bool taken = widget.TryHandleClick(new Vector2(x, y), _stage.World, width, height, out ushort recipe, out ushort quantity);
                _ = answers.Append(taken ? 'T' : '-').Append(recipe).Append('x').Append(quantity)
                    .Append(' ').Append(widget.Pane.RecipeId).Append(' ').Append(widget.Browser.List.Count).Append(' ').Append(widget.Browser.List.Range.First)
                    .Append(widget.Browser.SearchInput.IsFocused ? 'F' : '-').Append(marks.Pins.Count).Append(' ').Append(widget.Pane.BatchFee).Append(';');
            }
        }

        return WindowRecordStage.Digest(answers);
    }

    // A crafter stands where the hero does, so every station a person serves is in reach.
    private void StandByTheCrafters()
    {
        _stage.World.Inner.IsReady.Returns(true);
        _stage.World.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)));
        _stage.World.Inner.RemoteEntities.Returns([new RemoteEntityView(1UL, Carbon.Contracts.Entities.EntityKind.Npc, "Crafter", default, default, 8f, 1f, 1f, 1)]);
        _stage.World.Inner.GetNpcCapabilities(Arg.Any<ushort>()).Returns((Carbon.Progression.Actors.NpcCapabilities)ushort.MaxValue);
    }

    private Vector2 RowPoint(in PlayerModalLayout layout, int row)
    {
        RectangleF list = CraftingModalLayout.GetListBounds(in layout);
        return new Vector2(list.X + (list.Width * 0.5f), list.Y + (row * ItemRow.Pitch) + 10f);
    }

    private void Press(RectangleF rect, int width, int height)
    {
        Vector2 point = WindowRecordStage.Middle(in rect);
        _ = this.Tab.HandlePointer(this.Pointer(point, width, height));
    }

    // Chooses the recipe by clicking its row, found by its name in the search box.
    private void Choose(CraftingRecipe recipe)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        _stage.State.CraftingSearch.SetText(_stage.Items.GetDisplayName(recipe.Output.ItemId));
        _ = _stage.Picture(this.Tab, 1280, 720, null);
        this.Press(new RectangleF(this.RowPoint(in layout, 0).X, this.RowPoint(in layout, 0).Y, 1f, 1f), 1280, 720);
        _stage.State.CraftingSearch.Clear();
    }

    private CraftingRecipe First(Func<CraftingRecipe, bool> match)
    {
        ReadOnlySpan<CraftingRecipe> all = _stage.Items.Rules.Recipes.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (match(all[i]))
            {
                return all[i];
            }
        }

        throw new InvalidOperationException("The shipped recipes hold no such one.");
    }

    private CraftingRecipe? MadeBy(uint item)
    {
        ReadOnlySpan<CraftingRecipe> all = _stage.Items.Rules.Recipes.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Output.ItemId == item && all[i].Station != CraftingStation.Furnace)
            {
                return all[i];
            }
        }

        return null;
    }

    private void Give(CraftingRecipe recipe)
    {
        Array.Clear(_stage.World.Inventory);
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            _stage.World.Inventory[i] = new ItemSlot(recipe.Ingredients[i].ItemId, 50);
        }
    }

    // Every slot taken, and the ingredients in stacks a craft leaves standing.
    private void FillTheBag(CraftingRecipe recipe)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i % recipe.Ingredients.Count];
            _stage.World.Inventory[i] = new ItemSlot(ingredient.ItemId, 500);
        }
    }

    private const string RecordedRings = "26 04E2F0FF6BC8F2A2";

    private static readonly Dictionary<string, string> s_frames = new(StringComparer.Ordinal)
    {
        ["tab 0 1280"] = "4 00DE7179A031CDBD",
        ["tab 1 1280"] = "6 3678BB6642BED80B",
        ["tab 2 1280"] = "6 4941ECEFEB1D2B9D",
        ["tab 3 1280"] = "4 041246C3FCA81881",
        ["tab 4 1280"] = "4 EEE2E6CC990CEE7D",
        ["tab 5 1280"] = "5 2F5D9794AF0FD670",
        ["ready 1280"] = "3 60448671012233CE",
        ["over close 1280"] = "4 44CE7BA8773BACD1",
        ["over row 1280"] = "8 9FFFAB29665BC5F1",
        ["over output 1280"] = "8 3760BB28622C637D",
        ["over ingredient 1280"] = "7 615EDEF81A4BB80F",
        ["over craft 1280"] = "4 DBEFC264A3FE3958",
        ["over pin 1280"] = "4 A64B1D151C18A535",
        ["wheeled 1280"] = "4 9A698327A989DA67",
        ["searched 1280"] = "5 57731D1037CA5D8D",
        ["no result 1280"] = "4 15C366019B9979BC",
        ["tab 0 800"] = "5 44F360BEDD7229FA",
        ["tab 1 800"] = "5 7C20642325DCA4C4",
        ["tab 2 800"] = "6 76CB538809F7BEB0",
        ["tab 3 800"] = "4 B8C681EF2C43A7FE",
        ["tab 4 800"] = "4 2E3B00B89E205505",
        ["tab 5 800"] = "5 05D08037E1DB3589",
        ["ready 800"] = "3 44916404BF157C09",
        ["over close 800"] = "4 6ABB087D2B234361",
        ["over row 800"] = "8 94D35E65EC8773F5",
        ["over output 800"] = "8 64830F55C117B6AE",
        ["over ingredient 800"] = "7 DF81D8DFF4808C05",
        ["over craft 800"] = "4 DC120F3EDCADD086",
        ["over pin 800"] = "4 20D1F23EB03970DD",
        ["wheeled 800"] = "4 4E269B3AF510C6E9",
        ["searched 800"] = "5 5693273A7235DF52",
        ["no result 800"] = "4 A365D957B920BD54",
        ["ready to craft"] = "4 A9CFAF7BA040953A",
        ["pinned"] = "4 7706AE8D486669D7",
        ["lacks material"] = "5 017F3536A9C5241E",
        ["out of reach"] = "4 80EA01583905A68C",
        ["in reach"] = "5 2BA0AC65F59AB89A",
        ["lacks gold"] = "5 CBCFD02651AF0BFF",
        ["no room"] = "4 88836DD47E3218A1",
    };

    private static readonly Dictionary<string, string> s_clicks = new(StringComparer.Ordinal)
    {
        ["clicks"] = "A2FE4849CB4EF718",
        ["clicks small"] = "FD3D4A0D0A9567FE",
    };
}
