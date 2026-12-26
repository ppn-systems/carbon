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
        ["survival 1280"] = "6 4DF9729EC75F92BD",
        ["survival over bag item 1280"] = "10 425C403B020A98E8",
        ["survival over favourite 1280"] = "10 CD2AFFC061E4D976",
        ["survival over hotbar item 1280"] = "10 EA641099C6743141",
        ["survival over empty cell 1280"] = "6 DB5F8A95FDA96849",
        ["survival over worn item 1280"] = "10 D82425B939E096E7",
        ["survival over empty helmet 1280"] = "6 88FD1A36661B2646",
        ["survival over potentials 1280"] = "6 605F3CC50EB43DC6",
        ["survival over skills 1280"] = "6 2D0600BBC0641959",
        ["survival over sort 1280"] = "6 C3B241A866DE43B2",
        ["survival over quick stack 1280"] = "6 0640685C8849515A",
        ["survival over figure 1280"] = "6 4DF9729EC75F92BD",
        ["survival over summary 1280"] = "6 4DF9729EC75F92BD",
        ["survival over close 1280"] = "6 8B9906E9D5EAD784",
        ["carried 9 1280"] = "7 E203B924C8B257AD",
        ["carried 37 1280"] = "7 4D9E39569BC74AAD",
        ["survival held sort 1280"] = "6 F3F5ADC9ED390CD8",
        ["survival 1920"] = "6 1D129FDFE58CBA70",
        ["survival over bag item 1920"] = "10 E2EDB0F8F55B4D6F",
        ["survival over favourite 1920"] = "10 24CB69EDFC9F1CD0",
        ["survival over hotbar item 1920"] = "10 2785F213F59D23F4",
        ["survival over empty cell 1920"] = "6 A5C58C467829A077",
        ["survival over worn item 1920"] = "10 D90ACCB0F7677694",
        ["survival over empty helmet 1920"] = "6 8E37427E6B5DF780",
        ["survival over potentials 1920"] = "6 0FBEAD914DC6DB83",
        ["survival over skills 1920"] = "6 02A0E1E94BCA5461",
        ["survival over sort 1920"] = "6 3B142D78146A83CC",
        ["survival over quick stack 1920"] = "6 F49BF45FEE71FE73",
        ["survival over figure 1920"] = "6 1D129FDFE58CBA70",
        ["survival over summary 1920"] = "6 1D129FDFE58CBA70",
        ["survival over close 1920"] = "6 44F9844F3FBD9461",
        ["carried 9 1920"] = "7 2910D066F5FA5BB5",
        ["carried 37 1920"] = "7 CDE9AEEE0A11F011",
        ["survival held sort 1920"] = "6 CDE2A2EE073C12C3",
        ["split dialog"] = "11 9A8425B259A9B48E",
        ["drop dialog"] = "10 55D31CD48EF831C3",
        ["destroy dialog"] = "10 1F4F37195DB57EC2",
        ["clear bag dialog"] = "10 7638BF19243EBA39",
    };
}
