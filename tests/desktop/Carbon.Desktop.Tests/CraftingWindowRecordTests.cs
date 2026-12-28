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
        ["tab 0 1280"] = "3 303239444945ED57",
        ["tab 1 1280"] = "4 24EA5D2B27DB1816",
        ["tab 2 1280"] = "4 B2D10AA7E27F8143",
        ["tab 3 1280"] = "3 9FB3DFA3957AC895",
        ["tab 4 1280"] = "3 5116AA1505F232F8",
        ["tab 5 1280"] = "4 0CEF1B178E120D2C",
        ["ready 1280"] = "3 B0A0E520D758C9F9",
        ["over close 1280"] = "3 E43D170D04641ED4",
        ["over row 1280"] = "7 8F32F6607EE0ADA2",
        ["over output 1280"] = "7 BD180F7FCE91AC3F",
        ["over ingredient 1280"] = "6 7D5AE06A8A13B96D",
        ["over craft 1280"] = "3 4FE3C5A90C969293",
        ["over pin 1280"] = "3 D046AD228DC8DB93",
        ["wheeled 1280"] = "3 C56336D1C9BFDBC6",
        ["searched 1280"] = "4 8DFD3B58C116B842",
        ["no result 1280"] = "4 3718B5078339D686",
        ["tab 0 800"] = "4 096A0CA9A7879043",
        ["tab 1 800"] = "4 C4FB8BD72C291F90",
        ["tab 2 800"] = "4 F8D735A917965805",
        ["tab 3 800"] = "3 37FD3BA322D43040",
        ["tab 4 800"] = "3 9D9980073A357F6F",
        ["tab 5 800"] = "4 852D6B33065D2836",
        ["ready 800"] = "3 96A124084C8E8E0E",
        ["over close 800"] = "3 D59E497C60637E13",
        ["over row 800"] = "7 1EDB44292A08495F",
        ["over output 800"] = "7 B562A0236D0AEE63",
        ["over ingredient 800"] = "6 86CAEC092723E34A",
        ["over craft 800"] = "3 D6ACDCEA72388B82",
        ["over pin 800"] = "3 5CECED0ACF2C5389",
        ["wheeled 800"] = "3 CEF5B71F82A29ED6",
        ["searched 800"] = "4 096F00682E934687",
        ["no result 800"] = "4 F877C3FEC56CCDCE",
        ["ready to craft"] = "3 296E1B2D9173F771",
        ["pinned"] = "3 AE61BE00E7B9270D",
        ["lacks material"] = "4 B09021EB73A95C1C",
        ["out of reach"] = "3 32A8A9DE464AC9EC",
        ["in reach"] = "4 8833E372182211C3",
        ["lacks gold"] = "4 184D3A304FD798EB",
        ["no room"] = "3 21B3A696AAD68479",
    };
}
