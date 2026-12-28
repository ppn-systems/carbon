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
/// The frames of the crafting window as they were as recorded when its head became a stage (prompt 324, D6): over each tab, the ready
/// filter, a search, each reason a craft is blocked, a pinned recipe and the cards. Recorded again when the foot of
/// the stage came to lie over its shadow (part 3), and the second tab when the leather kit asked less (ADR-186).
/// </summary>
[Collection("GameText")]
public sealed class CraftingWindowRecordTests : CraftingRecordTestBase
{
    private static readonly (int Width, int Height)[] s_views = [(1280, 720), (800, 600)];

    [Fact]
    public void ShownAwayFromItsStation_ListsEveryRecipeAgain()
    {
        this.Tab.ShowStation(CraftingStation.Workbench);

        _ = this.Stage.Picture(this.Tab, 1280, 720, null);

        this.Tab.Station.Should().BeNull();
    }

    [Fact]
    public void ShownBesideItsStation_KeepsTheStationsList()
    {
        this.StandByTheCrafters();
        this.Tab.ShowStation(CraftingStation.Forge);

        _ = this.Stage.Picture(this.Tab, 1280, 720, null);

        this.Tab.Station.Should().Be(CraftingStation.Forge);
    }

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
                this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(CraftingModalLayout.GetStageRect(in layout)));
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
        this.Stage.World.Inner.RemoteEntities.Returns([new RemoteEntityView(1UL, Carbon.Contracts.Entities.Presence.EntityKind.Npc, "Crafter", default,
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
        ["tab 0 1280"] = "3 C308FB807E9CC1FE",
        ["tab 1 1280"] = "4 F0CD3DB60B37FF98",
        ["tab 2 1280"] = "4 89E0D3F6F2C4515E",
        ["tab 3 1280"] = "3 C71C0BF7A1414B42",
        ["tab 4 1280"] = "3 94A016ADFA203BEA",
        ["tab 5 1280"] = "4 195FC203C2A169E3",
        ["ready 1280"] = "3 D6B672A78427F814",
        ["over close 1280"] = "3 96744A7A1F25E1E1",
        ["over row 1280"] = "7 CD8DB7A8A5836627",
        ["over output 1280"] = "7 DAB0118847006297",
        ["over ingredient 1280"] = "6 12ED279E823D8F9C",
        ["over craft 1280"] = "3 45275FDDF0AF6766",
        ["over pin 1280"] = "3 74CA9F4AA6E4D5E8",
        ["wheeled 1280"] = "3 1A615CA7546A45B3",
        ["searched 1280"] = "4 67A18C71A2AF0C44",
        ["no result 1280"] = "4 0B67F7E21294621B",
        ["tab 0 800"] = "4 5041A63E9F91EBE5",
        ["tab 1 800"] = "4 08FE9868BDC03189",
        ["tab 2 800"] = "4 55D0F499541D379B",
        ["tab 3 800"] = "3 D84595BEA421D0D2",
        ["tab 4 800"] = "3 DF22D4587030C9F5",
        ["tab 5 800"] = "4 0C6A217CB9931546",
        ["ready 800"] = "3 50793849325097EC",
        ["over close 800"] = "3 A0BC5E82265F5E69",
        ["over row 800"] = "7 48F316A8053613E9",
        ["over output 800"] = "7 B25C5462780A37AB",
        ["over ingredient 800"] = "6 63EAFF5926FCBC8A",
        ["over craft 800"] = "3 4F8DD3B225A281BA",
        ["over pin 800"] = "3 903599178F94CAE4",
        ["wheeled 800"] = "3 52C5C66FEB41C502",
        ["searched 800"] = "4 03405D58C4CF0A21",
        ["no result 800"] = "4 5F8E62AC00F5D5B7",
        ["ready to craft"] = "3 D2A5914A2DD020DF",
        ["pinned"] = "3 DC790B9656F89C0B",
        ["lacks material"] = "4 6AB55AD325C7BFA8",
        ["out of reach"] = "3 1B5D4E9B60D4453F",
        ["in reach"] = "4 40207657FFEAD4EF",
        ["lacks gold"] = "4 1BF12D363DC68258",
        ["no room"] = "3 4320FCB6A236896A",
    };
}
