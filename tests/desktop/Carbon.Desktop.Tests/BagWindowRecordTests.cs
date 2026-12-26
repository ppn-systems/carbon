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
        ["survival 1280"] = "6 EBB0763B0B061AE0",
        ["survival over bag item 1280"] = "10 85A898153647B8AA",
        ["survival over favourite 1280"] = "10 AABD0E21EFC5EDE0",
        ["survival over hotbar item 1280"] = "10 72ABC11A5BD0DC80",
        ["survival over empty cell 1280"] = "6 EEE3329B04AD69DE",
        ["survival over worn item 1280"] = "10 CCE1264F750B4E58",
        ["survival over empty helmet 1280"] = "6 31A7CAB1CF73B2FD",
        ["survival over potentials 1280"] = "8 514641DDA3BBC698",
        ["survival over skills 1280"] = "8 931126A2A1EA17F9",
        ["survival over sort 1280"] = "8 5D3612DEB84921CB",
        ["survival over quick stack 1280"] = "8 1237364C8CCBF7E5",
        ["survival over figure 1280"] = "6 EBB0763B0B061AE0",
        ["survival over summary 1280"] = "6 EBB0763B0B061AE0",
        ["survival over close 1280"] = "6 4944BE7DA6D6397F",
        ["carried 9 1280"] = "7 AE40A93C35EC9807",
        ["carried 37 1280"] = "7 5AA86D99DBBE7468",
        ["survival held sort 1280"] = "8 42667A9F96E0BBD8",
        ["survival 1920"] = "6 D6C8EE9FB27DC040",
        ["survival over bag item 1920"] = "10 5F86D627E9F9F2F9",
        ["survival over favourite 1920"] = "10 AA02073C9826B408",
        ["survival over hotbar item 1920"] = "10 740E8613C242137B",
        ["survival over empty cell 1920"] = "6 82361F9F5B5BE6C1",
        ["survival over worn item 1920"] = "10 F3F533682916F63A",
        ["survival over empty helmet 1920"] = "6 923EF3DD66586A12",
        ["survival over potentials 1920"] = "8 27ECD7F0C3B9ABBA",
        ["survival over skills 1920"] = "8 246C6A2E089566C3",
        ["survival over sort 1920"] = "8 EA9F75D300C6293B",
        ["survival over quick stack 1920"] = "8 F3B2AAA2443EC4EF",
        ["survival over figure 1920"] = "6 D6C8EE9FB27DC040",
        ["survival over summary 1920"] = "6 D6C8EE9FB27DC040",
        ["survival over close 1920"] = "6 458F0C93C518D3D3",
        ["carried 9 1920"] = "7 A64820176DBD3F4F",
        ["carried 37 1920"] = "7 3554DA3A269C8993",
        ["survival held sort 1920"] = "8 5F6C1BB3AA5D517D",
        ["split dialog"] = "11 48B24CF4BB3F1771",
        ["drop dialog"] = "10 9B9A7FA0A41E3559",
        ["destroy dialog"] = "10 1E4962C6450274F0",
        ["clear bag dialog"] = "10 E52EEBA14DAEF82D",
    };
}
