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
        ["tab 0 1280"] = "3 AFA0ECCB78987663",
        ["tab 1 1280"] = "4 889A6ED097F404B7",
        ["tab 2 1280"] = "4 E710C1E58251EF96",
        ["tab 3 1280"] = "3 C6A3F0D5A7882452",
        ["tab 4 1280"] = "3 98F29D5098E2856A",
        ["tab 5 1280"] = "4 6A8B58115C4140A7",
        ["ready 1280"] = "3 C943E6943246F2AC",
        ["over close 1280"] = "3 9A28FD44445B8E04",
        ["over row 1280"] = "7 0FD8FAD638B815E8",
        ["over output 1280"] = "7 A045FC5B00C7DD77",
        ["over ingredient 1280"] = "6 A3D4214659C90DD9",
        ["over craft 1280"] = "3 453D6FA7995E68DA",
        ["over pin 1280"] = "3 201CB1546F6E2D98",
        ["wheeled 1280"] = "3 3BE877A549E39618",
        ["searched 1280"] = "4 EA10866037747378",
        ["no result 1280"] = "4 649D0C51BAA587DE",
        ["tab 0 800"] = "4 D8AEC3AB8B909483",
        ["tab 1 800"] = "4 41B1C73B32673A29",
        ["tab 2 800"] = "4 59EFA265C762D4FC",
        ["tab 3 800"] = "3 285C94F2A1D3609E",
        ["tab 4 800"] = "3 9B6B852E0E8824B6",
        ["tab 5 800"] = "4 91B09B577D68743D",
        ["ready 800"] = "3 40FE469751E5B167",
        ["over close 800"] = "3 B00A896AD6002BFC",
        ["over row 800"] = "7 BAA7816BBDC530AA",
        ["over output 800"] = "7 57F4731283B89291",
        ["over ingredient 800"] = "6 6C1E6FD500EFB9A4",
        ["over craft 800"] = "3 822BE805C2171B7B",
        ["over pin 800"] = "3 9262BBAFCDC92B2E",
        ["wheeled 800"] = "3 5D446F733F56330F",
        ["searched 800"] = "4 B5220AD502499523",
        ["no result 800"] = "4 6B2F4957B1AEFF50",
        ["ready to craft"] = "3 76D6876229C6477C",
        ["pinned"] = "3 02472D60BB8973EC",
        ["lacks material"] = "4 21F3945F7CC45878",
        ["out of reach"] = "3 EBBC6E223579BC1C",
        ["in reach"] = "4 967037693C04A065",
        ["lacks gold"] = "4 C7C10A5833035814",
        ["no room"] = "3 E7ECD7D7F5DBC11A",
    };
}
