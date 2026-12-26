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
        InventoryDialogState dialog = this.Stage.Hud.InventoryDialog;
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
        ["survival 1280"] = "6 26E794B1349A5009",
        ["survival over bag item 1280"] = "10 DDFC4B61A96DD68C",
        ["survival over favourite 1280"] = "10 53A2B58CD9A539E0",
        ["survival over hotbar item 1280"] = "10 B003BF8EC9682E1B",
        ["survival over empty cell 1280"] = "6 5FB7062DA95F8DFE",
        ["survival over worn item 1280"] = "10 7F92AB1E45335735",
        ["survival over empty helmet 1280"] = "6 34785666AC7C9D0E",
        ["survival over potentials 1280"] = "6 0871312930AD3960",
        ["survival over skills 1280"] = "6 307435AF17383DC8",
        ["survival over sort 1280"] = "6 D3D605638113CD10",
        ["survival over quick stack 1280"] = "6 3C0911578D91C41E",
        ["survival over figure 1280"] = "6 26E794B1349A5009",
        ["survival over summary 1280"] = "6 26E794B1349A5009",
        ["survival over close 1280"] = "6 E56C2AEDA4A3946A",
        ["carried 9 1280"] = "7 2EF14AB92CF101F3",
        ["carried 37 1280"] = "7 FF3A482B46A4A2FA",
        ["survival held sort 1280"] = "6 9D3C0B29632C2267",
        ["survival 1920"] = "6 A1C6E218A9302F9F",
        ["survival over bag item 1920"] = "10 934D3D7318DB8095",
        ["survival over favourite 1920"] = "10 997EBB3798C6FFAF",
        ["survival over hotbar item 1920"] = "10 8A8200BC08D148D7",
        ["survival over empty cell 1920"] = "6 C912B95B499B6BAF",
        ["survival over worn item 1920"] = "10 C6C5ECDB9233529E",
        ["survival over empty helmet 1920"] = "6 D19932BEAB75F621",
        ["survival over potentials 1920"] = "6 96A7354C94D6D265",
        ["survival over skills 1920"] = "6 A18AB72C7ED74011",
        ["survival over sort 1920"] = "6 D7AA2EAFD7B9B6F1",
        ["survival over quick stack 1920"] = "6 9C1CABCEF2597E86",
        ["survival over figure 1920"] = "6 A1C6E218A9302F9F",
        ["survival over summary 1920"] = "6 A1C6E218A9302F9F",
        ["survival over close 1920"] = "6 F2F5107ECFAEA220",
        ["carried 9 1920"] = "7 3FCF6E8705706E52",
        ["carried 37 1920"] = "7 6E3D0E7EADAF9B85",
        ["survival held sort 1920"] = "6 D9B04386D4346447",
        ["split dialog"] = "11 5659B60004C21951",
        ["drop dialog"] = "10 AA89BD95F4F3B2CB",
        ["destroy dialog"] = "10 669CC41CD9404586",
        ["clear bag dialog"] = "10 78CC69924E4D69E7",
    };
}
