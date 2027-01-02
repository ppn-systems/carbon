// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Crafting;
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
/// the stage came to lie over its shadow (part 3), and the second tab when the leather kit asked less (ADR-186), and where the three charges joined the lists (ADR-228).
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
                this.Tab, width, height, null, () => _ = this.Tab.HandleWheel(Pointer(default, width, height), 4));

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
        ["tab 0 1280"] = "3 1A7BB23F6D13A831",
        ["tab 1 1280"] = "4 BD044A1E5D559AE4",
        ["tab 2 1280"] = "4 4BC36A885FDEF175",
        ["tab 3 1280"] = "3 CFF6E78080240F4F",
        ["tab 4 1280"] = "3 10284203C93D1601",
        ["tab 5 1280"] = "4 17B8B1A253C7C868",
        ["ready 1280"] = "3 0430B3D6D5E279F8",
        ["over close 1280"] = "3 86F8E2E093C84E1A",
        ["over row 1280"] = "7 810351C717100530",
        ["over output 1280"] = "7 F2C10779A8D5CA78",
        ["over ingredient 1280"] = "6 AE35C8F0307BA98B",
        ["over craft 1280"] = "3 9BEEBFD33EAEE5C5",
        ["over pin 1280"] = "3 EC859C702B1AFAD2",
        ["wheeled 1280"] = "3 7DE8F5FEC0C5330B",
        ["searched 1280"] = "4 145F439F8184D8EF",
        ["no result 1280"] = "4 FB48C13FD74CBD31",
        ["tab 0 800"] = "4 C23BD5FFB74123A5",
        ["tab 1 800"] = "4 EE5D0ECB4D23AE57",
        ["tab 2 800"] = "4 D44EE4CE60413029",
        ["tab 3 800"] = "3 3DE812969194BC5F",
        ["tab 4 800"] = "3 A756FEF119266B4D",
        ["tab 5 800"] = "4 FA7022C844843919",
        ["ready 800"] = "3 7B694998A19074F8",
        ["over close 800"] = "3 8E3B05BEB1217235",
        ["over row 800"] = "7 768A1012DF47D0CB",
        ["over output 800"] = "7 E51EEA183EF6D43A",
        ["over ingredient 800"] = "6 B59FF570D180861E",
        ["over craft 800"] = "3 E0536E6DB9C88D53",
        ["over pin 800"] = "3 41A1BD4842090DFF",
        ["wheeled 800"] = "3 6043867429D4559B",
        ["searched 800"] = "4 B3BB5FF9CFFB04CC",
        ["no result 800"] = "4 E5F9334219021C32",
        ["ready to craft"] = "3 0A4478865FD3993D",
        ["pinned"] = "3 4D5CEC2C280B0B64",
        ["lacks material"] = "4 BC76B771994C5DF0",
        ["out of reach"] = "3 31ECDCB3D811E59E",
        ["in reach"] = "4 52023A055B77D152",
        ["lacks gold"] = "4 67C738DBB111A069",
        ["no room"] = "3 5FA0A6E571C2BB4C",
    };
}
