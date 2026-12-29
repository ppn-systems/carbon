// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The frames of the bag page as they were before the window was split into parts (prompt 268): over the figure, the cells
/// and the buttons, a carried stack and each dialog. Keyboard focus is not recorded.
/// </summary>
[Collection("GameText")]
public sealed class BagWindowRecordTests : BagRecordTestBase
{
    [Fact]
    public void TheWindow_DrawsTheRecordedFrames()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        foreach ((int width, int height) in Views)
        {
            this.RecordSurvival(actual, width, height);
        }

        this.RecordDialogs(actual);

        actual.Should().BeEquivalentTo(s_frames);
    }

    [Fact]
    public void TheWindow_DrawsTheCarriedSlotTheStateHolds()
    {
        string atRest = this.Stage.Picture(this.Tab, 1280, 720, mouse: null);

        this.Stage.Hud.InventoryTab.CarriedSlot = 9;

        this.Stage.Picture(this.Tab, 1280, 720, mouse: null).Should().NotBe(
            atRest, "the bag highlights the slot the scene's state carries, not a copy of its own");
    }

    private void RecordSurvival(Dictionary<string, string> record, int width, int height)
    {
        this.Creative(false);
        PlayerModalLayout layout = InventoryModalLayout.Compute(width, height, showCreativeCatalog: false);
        record[$"survival {width}"] = this.Stage.Picture(this.Tab, width, height, null);
        foreach ((string name, Vector2 point) in Points(in layout))
        {
            record[$"survival over {name} {width}"] = this.Stage.Picture(this.Tab, width, height, point);
        }

        foreach (int slot in (int[])[9, PlayerInventoryLayout.ChestSlot])
        {
            this.Stage.Hud.InventoryTab.CarriedSlot = slot;
            this.Stage.State.PointerDown = true;
            Vector2 over = WindowRecordStage.Middle(InventoryModalLayout.GetSlotRect(in layout, 11));
            record[$"carried {slot} {width}"] = this.Stage.Picture(this.Tab, width, height, over);
            this.Stage.Hud.InventoryTab.CarriedSlot = -1;
            this.Stage.State.PointerDown = false;
        }

        // A button held down.
        this.Stage.State.PointerDown = true;
        record[$"survival held sort {width}"] =
            this.Stage.Picture(this.Tab, width, height, WindowRecordStage.Middle(InventoryModalLayout.GetSortButtonRect(in layout)));
        this.Stage.State.PointerDown = false;
    }

    private void RecordDialogs(Dictionary<string, string> record)
    {
        this.Creative(false);
        InventoryDialogState dialog = this.Stage.Hud.InventoryTab.Question;
        ItemSlot stack = this.Stage.World.Inventory[10];
        _ = dialog.OpenSplit(10, in stack);
        record["split dialog"] = this.Stage.Picture(this.Tab, 1280, 720, new Vector2(5f, 5f));
        dialog.OpenConfirmDrop(10, in stack, 0);
        record["drop dialog"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        dialog.OpenConfirmDestroy(10, in stack);
        record["destroy dialog"] = this.Stage.Picture(this.Tab, 1280, 720, null);
        dialog.OpenConfirmClearBag(10, in stack);
        record["clear bag dialog"] = this.Stage.Picture(this.Tab, 1280, 720, null);
    }

    private static readonly Dictionary<string, string> s_frames = new(StringComparer.Ordinal)
    {
        ["survival 1280"] = "6 484AF4658F608294",
        ["survival over bag item 1280"] = "10 41B2D06E67B21E88",
        ["survival over favourite 1280"] = "10 104231E25A31FF01",
        ["survival over hotbar item 1280"] = "10 F9CB4470B063B5D9",
        ["survival over empty cell 1280"] = "6 79D286888A82CA58",
        ["survival over worn item 1280"] = "10 8B484B143833F704",
        ["survival over empty helmet 1280"] = "6 5E9173E0474EA70A",
        ["survival over potentials 1280"] = "8 05F1CB03B5C2B59E",
        ["survival over skills 1280"] = "8 16D8FF13FBE7D53B",
        ["survival over sort 1280"] = "8 9B71C819CC4E88BE",
        ["survival over quick stack 1280"] = "8 4E37B6FC0A354979",
        ["survival over figure 1280"] = "6 484AF4658F608294",
        ["survival over summary 1280"] = "6 484AF4658F608294",
        ["survival over close 1280"] = "6 66CC970C7D159EEC",
        ["carried 9 1280"] = "7 81016B144534B9EF",
        ["carried 37 1280"] = "7 F4D097D0236A5C87",
        ["survival held sort 1280"] = "8 4DFCD80C28CA935C",
        ["survival 1920"] = "6 98ECD8F873A96626",
        ["survival over bag item 1920"] = "10 8FE03C0AD9880AEE",
        ["survival over favourite 1920"] = "10 C7B3C302E71D5DE7",
        ["survival over hotbar item 1920"] = "10 437A135D736D2932",
        ["survival over empty cell 1920"] = "6 F044810E8B1E24A1",
        ["survival over worn item 1920"] = "10 F1F2F76BC8745A21",
        ["survival over empty helmet 1920"] = "6 D419C5A3C4210896",
        ["survival over potentials 1920"] = "8 887F879AC28A29B6",
        ["survival over skills 1920"] = "8 779FC914442F0420",
        ["survival over sort 1920"] = "8 C0B3BE305314D7C6",
        ["survival over quick stack 1920"] = "8 F80F7F3C7E0598CF",
        ["survival over figure 1920"] = "6 98ECD8F873A96626",
        ["survival over summary 1920"] = "6 98ECD8F873A96626",
        ["survival over close 1920"] = "6 66492B1AE8D74A45",
        ["carried 9 1920"] = "7 A15B8494065FC77D",
        ["carried 37 1920"] = "7 422525C6FC0402BD",
        ["survival held sort 1920"] = "8 5C05DB676907BC84",
        ["split dialog"] = "11 7C4436B212B9B40F",
        ["drop dialog"] = "10 5F2193C35C0B40F7",
        ["destroy dialog"] = "10 94C613F686EEE173",
        ["clear bag dialog"] = "10 2C27ED077DC9F028",
    };
}
