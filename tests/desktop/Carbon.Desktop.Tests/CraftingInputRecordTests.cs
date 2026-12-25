// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Windows;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;
using FluentAssertions;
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
    private const string RecordedRings = "26 04E2F0FF6BC8F2A2";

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

        this.Tab.CollectFocus(targets, this.Stage.World, 1280, 720);

        StringBuilder rings = new();
        for (int i = 0; i < targets.Count; i++)
        {
            RectangleF ring = targets[i];
            _ = rings.Append(WindowRecordStage.Text(in ring)).Append(';');
        }

        $"{targets.Count} {WindowRecordStage.Digest(rings)}".Should().Be(RecordedRings);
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
                CraftingModalWidget widget = new(marks: marks);
                widget.Browser.Select((ushort)chosen.Id);
                bool taken = widget.TryHandleClick(new Vector2(x, y), this.Stage.World, width, height, out ushort recipe, out ushort quantity);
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
        ["clicks"] = "A2FE4849CB4EF718",
        ["clicks small"] = "FD3D4A0D0A9567FE",
    };
}
