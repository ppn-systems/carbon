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
        ["tab 0 1280"] = "3 2ED932CAC6F5AF0A",
        ["tab 1 1280"] = "4 D86084EBAD34FB0A",
        ["tab 2 1280"] = "4 29A32A1249D2968C",
        ["tab 3 1280"] = "3 104B9A73B93DDA82",
        ["tab 4 1280"] = "3 F819C71380579F0D",
        ["tab 5 1280"] = "4 6CC30F0866115FB5",
        ["ready 1280"] = "3 857277DB2BD9031D",
        ["over close 1280"] = "3 090088BD9758B77D",
        ["over row 1280"] = "7 311CAF457A2333CC",
        ["over output 1280"] = "7 B874F5E2048184C6",
        ["over ingredient 1280"] = "6 3D8F227F95809C72",
        ["over craft 1280"] = "3 7F7CB4BB72A58D85",
        ["over pin 1280"] = "3 BC214AB16329A867",
        ["wheeled 1280"] = "3 10AF88F05EB8C85D",
        ["searched 1280"] = "4 32E6ACF6A8B8F840",
        ["no result 1280"] = "4 2D4685430C9E67F3",
        ["tab 0 800"] = "4 93ACEF44E935E05F",
        ["tab 1 800"] = "4 B0602FF3B3DFA22D",
        ["tab 2 800"] = "4 88341BE56CD6C737",
        ["tab 3 800"] = "3 E12E5A8A22E22DE3",
        ["tab 4 800"] = "3 97165182A363C247",
        ["tab 5 800"] = "4 8B926B9427947689",
        ["ready 800"] = "3 28F75FEC4E079035",
        ["over close 800"] = "3 09B0ED5FA38316A5",
        ["over row 800"] = "7 9124E26F22A9A9F7",
        ["over output 800"] = "7 C543877BC578989D",
        ["over ingredient 800"] = "6 56DB2CB0760C3B94",
        ["over craft 800"] = "3 1FB21BA0DFEB617F",
        ["over pin 800"] = "3 244A1B3B6C07089E",
        ["wheeled 800"] = "3 767103DA47A001AA",
        ["searched 800"] = "4 6C1E99410081FB4A",
        ["no result 800"] = "4 4B4C7568D2139FE8",
        ["ready to craft"] = "3 5ABFC9ACB2D162A0",
        ["pinned"] = "3 9A9AE34470BB800B",
        ["lacks material"] = "4 7910C0D1F1045AEB",
        ["out of reach"] = "3 FB300B53634AF72A",
        ["in reach"] = "4 340EA50C5478C49C",
        ["lacks gold"] = "4 9F5BC56514D93D91",
        ["no room"] = "3 AFDA2B55EDC70665",
    };
}
