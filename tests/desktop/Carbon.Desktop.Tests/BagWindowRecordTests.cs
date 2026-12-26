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
        ["survival 1280"] = "6 4BB5AD532ABBC763",
        ["survival over bag item 1280"] = "10 4A15C8D707D742A2",
        ["survival over favourite 1280"] = "10 720EB044D13DEFFB",
        ["survival over hotbar item 1280"] = "10 E8B2156C6874BACD",
        ["survival over empty cell 1280"] = "6 EFEC5F83AAE47E9D",
        ["survival over worn item 1280"] = "10 CACB7A9C1F6AFA2A",
        ["survival over empty helmet 1280"] = "6 E49148F0B7DCA0A8",
        ["survival over potentials 1280"] = "8 9643C6116AD1A82F",
        ["survival over skills 1280"] = "8 6C8EB256DE8F99C8",
        ["survival over sort 1280"] = "8 708F5A7E4B2C6CE5",
        ["survival over quick stack 1280"] = "8 6EA7A3F8594336A9",
        ["survival over figure 1280"] = "6 4BB5AD532ABBC763",
        ["survival over summary 1280"] = "6 4BB5AD532ABBC763",
        ["survival over close 1280"] = "6 D06E70296F061D5C",
        ["carried 9 1280"] = "7 001CF36B00B72FA3",
        ["carried 37 1280"] = "7 75B3F5F02FA9214C",
        ["survival held sort 1280"] = "8 39B93E3D6A0E3430",
        ["survival 1920"] = "6 5BE4AF2791E41A15",
        ["survival over bag item 1920"] = "10 B34CB64373ACAEB2",
        ["survival over favourite 1920"] = "10 47245740CCF33B02",
        ["survival over hotbar item 1920"] = "10 62965C9216A6ADB7",
        ["survival over empty cell 1920"] = "6 6F14BD8E48EBA708",
        ["survival over worn item 1920"] = "10 B867A974E0F7B205",
        ["survival over empty helmet 1920"] = "6 657E29AD1CBE7439",
        ["survival over potentials 1920"] = "8 8CD5F3999B345630",
        ["survival over skills 1920"] = "8 265FAA9E15857C99",
        ["survival over sort 1920"] = "8 B2733BEC99748EF9",
        ["survival over quick stack 1920"] = "8 580368A91403F8E9",
        ["survival over figure 1920"] = "6 5BE4AF2791E41A15",
        ["survival over summary 1920"] = "6 5BE4AF2791E41A15",
        ["survival over close 1920"] = "6 1D840308AE61FCF5",
        ["carried 9 1920"] = "7 4A74FCAD73BAA108",
        ["carried 37 1920"] = "7 7795470E97CB064B",
        ["survival held sort 1920"] = "8 EE8DBD994A625EE5",
        ["split dialog"] = "11 F6D122CD64709377",
        ["drop dialog"] = "10 49AD9EDF3B534FE9",
        ["destroy dialog"] = "10 82B2EDE8842E3367",
        ["clear bag dialog"] = "10 266B21122098E3CF",
    };
}
