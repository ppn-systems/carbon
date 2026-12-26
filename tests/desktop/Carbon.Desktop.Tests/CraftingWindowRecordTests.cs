// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The frames of the crafting window as they were before it was split into parts (prompt 268): over each tab, the ready
/// filter, a search, each reason a craft is blocked, a pinned recipe and the cards.
/// </summary>
[Collection("GameText")]
public sealed class CraftingWindowRecordTests : CraftingRecordTestBase
{
    private static readonly (int Width, int Height)[] s_views = [(1280, 720), (800, 600)];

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
                actual[$"tab {tab} {width}"] = this.Stage.Picture(this.Tab, width, height, null);
            }

            this.Press(CraftingModalLayout.GetFilterTabRect(in layout, 0), width, height);
            this.Press(CraftingModalLayout.GetReadyRect(in layout), width, height);
            actual[$"ready {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetReadyRect(in layout)));
            this.Press(CraftingModalLayout.GetReadyRect(in layout), width, height);

            this.Choose(hand);
            actual[$"over close {width}"] =
                this.Stage.Picture(this.Tab, width, height, new Vector2(layout.Ox + layout.PanelW - 16f, layout.Oy + 16f));
            actual[$"over row {width}"] = this.Stage.Picture(this.Tab, width, height, RowPoint(in layout, 2));
            actual[$"over output {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetOutputIconRect(in layout)));
            actual[$"over ingredient {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetIngredientRect(in layout, 1)));
            actual[$"over craft {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetCraftButtonRect(in layout)));
            actual[$"over pin {width}"] =
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetPinRect(in layout)));

            actual[$"wheeled {width}"] = this.Stage.Picture(
                this.Tab, width, height, null, () => _ = this.Tab.HandleWheel(this.Stage.World, Pointer(default, width, height), 4));

            this.Stage.Hud.CraftingTab.Search.SetText("sword");
            actual[$"searched {width}"] = this.Stage.Picture(this.Tab, width, height, null);
            this.Stage.Hud.CraftingTab.Search.SetText("nothing is called this");
            actual[$"no result {width}"] = this.Stage.Picture(this.Tab, width, height, RowPoint(in layout, 0));
            this.Stage.Hud.CraftingTab.Search.Clear();
        }

        this.Choose(hand);
        actual["ready to craft"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        _ = this.Stage.State.Marks.TryTogglePin(hand.Id);
        actual["pinned"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        Array.Clear(this.Stage.World.Inventory);
        this.Stage.World.Inner.StorageRevision.Returns(1);
        actual["lacks material"] = this.Stage.Picture(this.Tab, 1280, 720, null);

        this.Choose(bench);
        this.Give(bench);
        actual["out of reach"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        this.StandByTheCrafters();
        this.Choose(forge);
        this.Give(forge);
        this.Stage.World.Inner.StorageRevision.Returns(2);
        actual["in reach"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        this.Stage.World.Inner.LocalPlayerGold.Returns(0L);
        actual["lacks gold"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        this.Stage.World.Inner.LocalPlayerGold.Returns(1_000_000L);

        this.Choose(hand);
        this.FillTheBag(hand);
        this.Stage.World.Inner.StorageRevision.Returns(3);
        actual["no room"] = this.Stage.Picture(this.Tab, 1280, 720, null);

        actual.Should().BeEquivalentTo(s_frames);
    }

    // A crafter stands where the hero does, so every station a person serves is in reach.
    private void StandByTheCrafters()
    {
        this.Stage.World.Inner.IsReady.Returns(true);
        this.Stage.World.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(1337UL)));
        this.Stage.World.Inner.RemoteEntities.Returns([new RemoteEntityView(1UL, Carbon.Contracts.Entities.EntityKind.Npc, "Crafter", default,
            default, 8f, 1f, 1f, 1)]);
        this.Stage.World.Inner.GetNpcCapabilities(Arg.Any<ushort>()).Returns((Carbon.Progression.Actors.NpcCapabilities)ushort.MaxValue);
    }

    // Every slot taken, and the ingredients in stacks a craft leaves standing.
    private void FillTheBag(CraftingRecipe recipe)
    {
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i % recipe.Ingredients.Count];
            this.Stage.World.Inventory[i] = new ItemSlot(ingredient.ItemId, 500);
        }
    }

    private static readonly Dictionary<string, string> s_frames = new(StringComparer.Ordinal)
    {
        ["tab 0 1280"] = "3 F0E184C5FD4F5EB5",
        ["tab 1 1280"] = "4 728BD94C0B3770FB",
        ["tab 2 1280"] = "4 01D1FA981AD9E826",
        ["tab 3 1280"] = "3 8C9360D9FE8111CE",
        ["tab 4 1280"] = "3 F7FAED5AA22EDECA",
        ["tab 5 1280"] = "4 FADF90A2BA16347E",
        ["ready 1280"] = "3 419C44ECC9A329FF",
        ["over close 1280"] = "3 C235A4D5297D0592",
        ["over row 1280"] = "7 8D4B76CC9F4B956C",
        ["over output 1280"] = "7 84AAE245C6EBDB99",
        ["over ingredient 1280"] = "6 79AFCE1A34086E35",
        ["over craft 1280"] = "3 20B6C968BEB50287",
        ["over pin 1280"] = "3 ECF29662AFD95938",
        ["wheeled 1280"] = "3 2019D65874A08BAD",
        ["searched 1280"] = "4 35EB60FC07607744",
        ["no result 1280"] = "4 69D265B849140CB7",
        ["tab 0 800"] = "4 CE6DEE60148F2672",
        ["tab 1 800"] = "4 F9BFF2C7A7EFC6E3",
        ["tab 2 800"] = "4 3BC32464E22188D4",
        ["tab 3 800"] = "3 6A3153932DF006B1",
        ["tab 4 800"] = "3 72F1EB6F495C2FB2",
        ["tab 5 800"] = "4 A3F41E3DFA459451",
        ["ready 800"] = "3 EBE48F952D59BCA8",
        ["over close 800"] = "3 CC175CFA277B74A8",
        ["over row 800"] = "7 6264A3551DD2EFD6",
        ["over output 800"] = "7 CDF4B131A778DB29",
        ["over ingredient 800"] = "6 CEC2EB6C7C36703C",
        ["over craft 800"] = "3 1B3ABD934D49A58E",
        ["over pin 800"] = "3 1ECA01BECC09995D",
        ["wheeled 800"] = "3 E1C15DC87B8B0A9F",
        ["searched 800"] = "4 019EFBCF7D5744E4",
        ["no result 800"] = "4 33C4412AF5503B85",
        ["ready to craft"] = "3 B0308A93A6B554E9",
        ["pinned"] = "3 CC0591B32EA8DE94",
        ["lacks material"] = "4 1924A2F2E4EF359B",
        ["out of reach"] = "3 8F87EAEE7B28E1D4",
        ["in reach"] = "4 913461F9D5DE91E3",
        ["lacks gold"] = "4 5339F95AC0DA3870",
        ["no room"] = "3 58852D1D56328308",
    };
}
