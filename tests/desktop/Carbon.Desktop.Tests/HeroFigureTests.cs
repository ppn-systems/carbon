// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Inventory;
using Carbon.App.Hud.Inventory.Bags;
using Carbon.App.VectorArt;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The bag's figure and what it holds or wears on its head stay inside its well (ADR-188).</summary>
public sealed class HeroFigureTests : IAsyncDisposable
{
    // Room left to the well's edge: an art pixel may land up to two units outside the shape it stands for.
    private const float Margin = 2f;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

    private readonly SubstituteWorldSession _world = new();

    public System.Threading.Tasks.ValueTask DisposeAsync() => ((IAsyncDisposable)_world).DisposeAsync();

    [Fact]
    public void TheBagFigure_WithAnyItemHeldOrOnItsHead_StaysInsideItsWell()
    {
        using GraphicsDevice device = new(FrameRecorder.Create());
        using GeometryBatch batch = new(device);
        _world.Inner.Races.Returns(new SyncedRaceCatalog());
        PlayerModalLayout layout = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: false);
        RectangleF doll = InventoryModalLayout.GetPaperDollRect(in layout);
        List<string> outside = [];
        HeroFigure figure = new();

        for (ushort item = 0; item < 2000; item++)
        {
            if (item != 0 && !s_art.TryGetItem(item, out _))
            {
                continue;
            }

            foreach (int slot in (int[])[0, PlayerInventoryLayout.HeadSlot])
            {
                Array.Clear(_world.Inventory);
                _world.Inventory[slot] = item == 0 ? ItemSlot.Empty : new ItemSlot(item, 1);
                foreach (float time in (float[])[0f, 0.4f, 1.1f])
                {
                    batch.Begin();
                    figure.Draw(batch, _world, _world, s_art, in doll, time);
                    (Vector2 low, Vector2 high) = Bounds(BatchContents.Vertices(batch));
                    batch.End();
                    if (low.X < doll.X + Margin || high.X > doll.Right - Margin || low.Y < doll.Y + Margin || high.Y > doll.Bottom - Margin)
                    {
                        outside.Add($"item {item} in slot {slot} at {time}: {low} to {high}, well {doll.X}..{doll.Right} x {doll.Y}..{doll.Bottom}");
                    }
                }
            }
        }

        outside.Should().BeEmpty();
    }

    private static (Vector2 Low, Vector2 High) Bounds(ReadOnlySpan<Carbon.Graphics.Batching.Vertices.VertexColor> vertices)
    {
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (ref readonly Carbon.Graphics.Batching.Vertices.VertexColor vertex in vertices)
        {
            low = Vector2.Min(low, vertex.Position);
            high = Vector2.Max(high, vertex.Position);
        }

        return (low, high);
    }
}
