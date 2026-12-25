// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Items.Containers;
using Carbon.Items.Catalog;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A cell shows every mark at once, and a worn piece has one colour wherever it is drawn.</summary>
public sealed class ItemCellMarksTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly NineSliceUiSkin _skin;

    public ItemCellMarksTests()
    {
        _sprites = new SpriteBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
    }

    public void Dispose()
    {
        _skin.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(ItemCell.Small)]
    [InlineData(ItemCell.Medium)]
    [InlineData(ItemCell.Large)]
    public void EveryMark_IsDrawn_NoneOverAnother(float side)
    {
        RectangleF cell = new(100f, 100f, side, side);
        ItemCellState all = new()
        {
            ItemId = 1U,
            Rarity = RarityPalette.Uncommon,
            SetAside = true,
            Chosen = true,
            Hover = true,
            Wear = new ItemWear(0.5f, new ColorRgba(1, 2, 3, 255)),
        };
        List<RectangleF> ground = this.Drawn(in cell, new ItemCellState { ItemId = 1U });
        ItemCellState[] marks =
        [
            new() { ItemId = 1U, Rarity = all.Rarity },
            new() { ItemId = 1U, SetAside = true },
            new() { ItemId = 1U, Chosen = true },
            new() { ItemId = 1U, Hover = true },
            new() { ItemId = 1U, Wear = all.Wear },
        ];

        // Each mark as it is drawn beside all the others: the ring and the set-aside bar move for their neighbours.
        List<List<RectangleF>> alone = [];
        List<RectangleF> together = this.Drawn(in cell, all);
        foreach (ItemCellState mark in marks)
        {
            alone.Add([.. this.Drawn(in cell, mark).Except(ground)]);
        }

        together.Count.Should().Be(ground.Count + alone.Sum(static rects => rects.Count), "no mark is left out");
        List<RectangleF> placed = [.. together.Except(ground)];
        RectangleF rarity = new(cell.X, cell.Bottom - ItemCell.RarityHeight, cell.Width, ItemCell.RarityHeight);
        RectangleF aside = new(cell.X, cell.Y, ItemCell.AsideWidth, cell.Height - ItemCell.RarityHeight);
        RectangleF ring = ItemCell.RingRect(in cell, in all);
        RectangleF wear = ItemCell.WearRect(in cell);

        Overlaps(rarity, aside).Should().BeFalse();
        Overlaps(rarity, ring).Should().BeFalse();
        Overlaps(aside, ring).Should().BeFalse();
        Overlaps(wear, rarity).Should().BeFalse();
        for (int i = 0; i < placed.Count; i++)
        {
            for (int j = i + 1; j < placed.Count; j++)
            {
                // The wear bar lies on its own rim; nothing else lies on anything.
                if (!(Contains(placed[i], placed[j]) && IsWear(placed[j], wear)))
                {
                    Overlaps(placed[i], placed[j]).Should().BeFalse($"{placed[i]} and {placed[j]} are two marks");
                }
            }
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task Wear_IsOneColourForCellAndCard_AndNoneWhenWhole()
    {
        RecordingWorldSession world = new();
        ItemSlot worn = new(StarterGameCatalog.IronSword, 1, Durability: 10f);
        ItemSlot whole = worn with { Durability = 100_000f };

        ItemWear? wear = ItemWear.Of(world.Items.Rules, in worn);

        wear.Should().NotBeNull();
        ItemCellState.Of(world.Items.Rules, in worn).Wear.Should().Be(wear);
        ItemCard card = new();
        card.Fill(world.Items, world.Foods, in worn, -1, default, -1);
        card.Content.Rows.Should().Contain(row => row.Color == wear!.Value.Color, "the card's durability wears the cell's colour");
        ItemCellState.Of(world.Items.Rules, in whole).Wear.Should().BeNull();
        await world.DisposeAsync();
    }

    private static bool IsWear(RectangleF drawn, RectangleF wear) => drawn.Y >= wear.Y - 0.5f && drawn.Bottom <= wear.Bottom + 0.5f;

    private static bool Contains(RectangleF outer, RectangleF inner) =>
        inner.X >= outer.X && inner.Right <= outer.Right && inner.Y >= outer.Y && inner.Bottom <= outer.Bottom;

    private static bool Overlaps(RectangleF a, RectangleF b) =>
        a.X < b.Right - 0.01f && b.X < a.Right - 0.01f && a.Y < b.Bottom - 0.01f && b.Y < a.Bottom - 0.01f;

    private List<RectangleF> Drawn(in RectangleF cell, ItemCellState state)
    {
        _sprites.Begin();
        ItemCell.Draw(_sprites, _skin, in cell, in state);

        // The batch keeps its quads to itself; read them before End hands them to the device.
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        int count = (int)typeof(SpriteBatch).GetField("_itemCount", Private)!.GetValue(_sprites)!;
        Array items = (Array)typeof(SpriteBatch).GetField("_items", Private)!.GetValue(_sprites)!;
        List<RectangleF> drawn = [];
        for (int i = 0; i < count; i++)
        {
            object item = items.GetValue(i)!;
            Vector3 topLeft = Corner(item, "VertexTL");
            Vector3 bottomRight = Corner(item, "VertexBR");
            RectangleF box = new(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
            if (box.Width > 0f && box.Height > 0f)
            {
                drawn.Add(box);
            }
        }

        _sprites.End();
        return drawn;
    }

    private static Vector3 Corner(object item, string name) => ((Vertex2D)item.GetType().GetField(name)!.GetValue(item)!).Position;
}
