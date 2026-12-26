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
        ["survival 1280"] = "6 155D937B9EE5E6E6",
        ["survival over bag item 1280"] = "10 7DC066A4AA5D3C4C",
        ["survival over favourite 1280"] = "10 8137517B06B352E7",
        ["survival over hotbar item 1280"] = "10 42034228E3193A6D",
        ["survival over empty cell 1280"] = "6 DB4EB473C0041620",
        ["survival over worn item 1280"] = "10 AA3DFF30B91A8681",
        ["survival over empty helmet 1280"] = "6 CA93410861E4F22B",
        ["survival over potentials 1280"] = "8 4DB7B856EBB5345E",
        ["survival over skills 1280"] = "8 687CCB1A1BD3E2DF",
        ["survival over sort 1280"] = "8 D323E285C661DD40",
        ["survival over quick stack 1280"] = "8 3084C97A20A29E24",
        ["survival over figure 1280"] = "6 155D937B9EE5E6E6",
        ["survival over summary 1280"] = "6 155D937B9EE5E6E6",
        ["survival over close 1280"] = "6 7B77BC3EEB045EE5",
        ["carried 9 1280"] = "7 FA5DC5736FBD66F9",
        ["carried 37 1280"] = "7 E20C1D5042AAC5F7",
        ["survival held sort 1280"] = "8 3F79F210B867052A",
        ["survival 1920"] = "6 50DBF62E48A2DCAA",
        ["survival over bag item 1920"] = "10 016C78860518BC9F",
        ["survival over favourite 1920"] = "10 857DFA7458DE0D69",
        ["survival over hotbar item 1920"] = "10 8F30154A0E1FCE04",
        ["survival over empty cell 1920"] = "6 BA31C69D2F8E04FD",
        ["survival over worn item 1920"] = "10 FB53838F86BE314C",
        ["survival over empty helmet 1920"] = "6 1C05C9278F433C59",
        ["survival over potentials 1920"] = "8 16B51BCE031DEF8A",
        ["survival over skills 1920"] = "8 F1E611A3C481810E",
        ["survival over sort 1920"] = "8 998CCE6F677D5C7B",
        ["survival over quick stack 1920"] = "8 1F2326683545F946",
        ["survival over figure 1920"] = "6 50DBF62E48A2DCAA",
        ["survival over summary 1920"] = "6 50DBF62E48A2DCAA",
        ["survival over close 1920"] = "6 76BEB3154FFC79D1",
        ["carried 9 1920"] = "7 8D537E9CCCE8B1A3",
        ["carried 37 1920"] = "7 3269826B0574E2A3",
        ["survival held sort 1920"] = "8 F08ADA30DED8BE8C",
        ["split dialog"] = "11 6D2EBE3F3ED7F8C9",
        ["drop dialog"] = "10 86CC4EA2E973B836",
        ["destroy dialog"] = "10 7D345138B5263BB1",
        ["clear bag dialog"] = "10 5005F85C4BE122D1",
    };
}
