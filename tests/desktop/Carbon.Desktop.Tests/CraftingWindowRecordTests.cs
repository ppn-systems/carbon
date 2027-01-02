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
        ["tab 0 1280"] = "3 CFF09BDF29A3AD70",
        ["tab 1 1280"] = "4 CB02865C7606B726",
        ["tab 2 1280"] = "4 0CDEBD09173592C3",
        ["tab 3 1280"] = "3 F1F6D236E49B4072",
        ["tab 4 1280"] = "3 7DD28A7053D4AE79",
        ["tab 5 1280"] = "4 546DFD45C29AC09B",
        ["ready 1280"] = "3 5A87EFE9236A13A8",
        ["over close 1280"] = "3 52301360F817C5CC",
        ["over row 1280"] = "7 33A107BAFEC89205",
        ["over output 1280"] = "7 F3E211C308B4A23E",
        ["over ingredient 1280"] = "6 450FCE8F3D1BA982",
        ["over craft 1280"] = "3 BA1870B7EEE68D36",
        ["over pin 1280"] = "3 60383436A260C887",
        ["wheeled 1280"] = "3 C1A03006B1D2BF51",
        ["searched 1280"] = "4 6A655AB23EBD0895",
        ["no result 1280"] = "4 E5F7708F051531FF",
        ["tab 0 800"] = "4 2A2F832A0BC6442B",
        ["tab 1 800"] = "4 75A9F9109005A9A5",
        ["tab 2 800"] = "4 34EF81B91DC0110D",
        ["tab 3 800"] = "3 B7E800488A746642",
        ["tab 4 800"] = "3 510D8E184D21EF43",
        ["tab 5 800"] = "4 8BAA5B3EC997439F",
        ["ready 800"] = "3 DE1E8FE66C042ECC",
        ["over close 800"] = "3 E33D366F5FDCF887",
        ["over row 800"] = "7 C1D81D2DB7D03911",
        ["over output 800"] = "7 F4FBD7BFA6C76CAC",
        ["over ingredient 800"] = "6 F73442A9EE2B4AD0",
        ["over craft 800"] = "3 5EED6DD30E753A0F",
        ["over pin 800"] = "3 4D57D69036D1EECD",
        ["wheeled 800"] = "3 63434651917A5DB4",
        ["searched 800"] = "4 57FEC3D85F95EEAA",
        ["no result 800"] = "4 9AF778F7B31D991C",
        ["ready to craft"] = "3 B535A61D88077C01",
        ["pinned"] = "3 A7C1CECBD0467164",
        ["lacks material"] = "4 885CBD55CF903523",
        ["out of reach"] = "3 3D7F998583EB00D5",
        ["in reach"] = "4 4DD22C592F805460",
        ["lacks gold"] = "4 9F3BA1790534E173",
        ["no room"] = "3 015554A94EF2DDF8",
    };
}
