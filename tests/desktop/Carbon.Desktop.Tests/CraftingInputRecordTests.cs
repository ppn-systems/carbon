// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What a click sends and leaves chosen over a raster of pointer positions, and where the keyboard goes, as before the
/// crafting window was split into parts (prompt 268).
/// </summary>
[Collection("GameText")]
public sealed class CraftingInputRecordTests : CraftingRecordTestBase
{
    private const int Raster = 9;
    private const string RecordedRings = "25 FCAAC8F069DBFC1B";

    [Fact]
    public void AClick_SendsAndChoosesWhatWasRecorded()
    {
        Dictionary<string, string> actual = new(StringComparer.Ordinal);
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        CraftingRecipe parent = this.First(r => r.Station != CraftingStation.Furnace && this.MadeBy(r.Ingredients[0].ItemId) is not null);
        this.Give(hand);
        actual["clicks"] = this.Clicks(1280, 720, hand);
        actual["clicks small"] = this.Clicks(800, 600, parent);

        actual.Should().BeEquivalentTo(s_clicks);
    }

    [Fact]
    public void TheKeyboard_RingsTheRecordedControls()
    {
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        this.Give(hand);
        this.Choose(hand);
        _ = this.Stage.Picture(this.Tab, 1280, 720, null);
        HudFocusTargets targets = new();

        this.Tab.CollectFocus(targets, 1280, 720);

        StringBuilder rings = new();
        for (int i = 0; i < targets.Count; i++)
        {
            RectangleF ring = targets[i];
            _ = rings.Append(WindowRecordStage.Text(in ring)).Append(';');
        }

        $"{targets.Count} {WindowRecordStage.Digest(rings)}".Should().Be(RecordedRings);
    }

    [Fact]
    public void Tab_StopsOnlyOnWhatCanBePressed()
    {
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        RectangleF stepper = CraftingModalLayout.GetStepperRect(in layout);
        RectangleF craft = CraftingModalLayout.GetCraftButtonRect(in layout);
        this.Choose(hand);

        List<RectangleF> without = this.Stops();
        this.Give(hand);
        this.Stage.World.Inner.StorageRevision.Returns(1);
        List<RectangleF> able = this.Stops();

        without.Should().NotContain([craft, UiStepper.PlusRect(in stepper, hasMax: true), UiStepper.MaxRect(in stepper), UiStepper.MinusRect(in stepper)]);
        able.Should().Contain([craft, UiStepper.PlusRect(in stepper, hasMax: true), UiStepper.MaxRect(in stepper)])
            .And.NotContain(UiStepper.MinusRect(in stepper), "one craft cannot go lower");
    }

    [Fact]
    public void The_focus_stays_on_Plus_when_Minus_comes_before_it()
    {
        CraftingRecipe hand = this.First(static r => r.Station == CraftingStation.None && r.Ingredients.Count > 1);
        PlayerModalLayout layout = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        RectangleF stepper = CraftingModalLayout.GetStepperRect(in layout);
        Vector2 plus = WindowRecordStage.Middle(UiStepper.PlusRect(in stepper, hasMax: true));
        this.Give(hand);
        this.Choose(hand);
        _ = this.Stage.Picture(this.Tab, 1280, 720, null);
        Vector2 point = default;
        for (int i = 0; i < 60 && point != plus; i++)
        {
            this.Stage.Hud.Input.MoveFocus(this.Stage.World.Death, backwards: false, 1280, 720);
            _ = this.Stage.Hud.Input.TryGetFocusPoint(this.Stage.World.Death, 1280, 720, out point);
        }

        for (int enter = 0; enter < 2; enter++)
        {
            this.Stage.Hud.Input.TryGetFocusPoint(this.Stage.World.Death, 1280, 720, out point).Should().BeTrue($"the ring is still there for Enter {enter + 1}");
            point.Should().Be(plus);
            _ = this.Tab.HandlePointer(Pointer(point, 1280, 720));
        }

        this.Press(CraftingModalLayout.GetCraftButtonRect(in layout), 1280, 720);

        _ = this.Stage.World.Inner.Bag.Received(1).TryCraftRecipe((ushort)hand.Id, 3);
    }

    private List<RectangleF> Stops()
    {
        _ = this.Stage.Picture(this.Tab, 1280, 720, null);
        HudFocusTargets targets = new();
        this.Tab.CollectFocus(targets, 1280, 720);
        List<RectangleF> stops = [];
        for (int i = 0; i < targets.Count; i++)
        {
            stops.Add(targets[i]);
        }

        return stops;
    }

    // What a click at every place of a raster does to a window just opened on the same bag.
    private string Clicks(int width, int height, CraftingRecipe chosen)
    {
        StringBuilder answers = new();
        for (int y = 0; y < height; y += Raster)
        {
            for (int x = 0; x < width; x += Raster)
            {
                CharacterMarks marks = new();
                SubstituteWorldSession held = this.Stage.World;
                CraftingModalWidget widget = new(held, held, held, held, new ItemCardFactory(held, held), marks: marks);
                widget.Browser.Select((ushort)chosen.Id);
                bool taken = widget.TryHandleClick(new Vector2(x, y), width, height, out ushort recipe, out ushort quantity);
                _ = answers.Append(taken ? 'T' : '-').Append(recipe).Append('x').Append(quantity)
                    .Append(' ').Append(widget.Pane.RecipeId).Append(' ').Append(widget.Browser.List.Count).Append(' ')
                    .Append(widget.Browser.List.Range.First)
                    .Append(widget.Browser.SearchInput.IsFocused ? 'F' : '-').Append(marks.Pins.Count).Append(' ')
                    .Append(widget.Pane.BatchFee).Append(';');
            }
        }

        return WindowRecordStage.Digest(answers);
    }

    private CraftingRecipe? MadeBy(uint item)
    {
        ReadOnlySpan<CraftingRecipe> all = this.Stage.Items.Rules.Recipes.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Output.ItemId == item && all[i].Station != CraftingStation.Furnace)
            {
                return all[i];
            }
        }

        return null;
    }

    private static readonly Dictionary<string, string> s_clicks = new(StringComparer.Ordinal)
    {
        ["clicks"] = "5201AC01C02C4A50",
        ["clicks small"] = "3ECF8E5DBA726868",
    };
}
