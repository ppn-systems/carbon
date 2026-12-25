// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Desktop.Tests;

/// <summary>What a batch has been asked to draw: it keeps its quads to itself until it ends.</summary>
internal static class BatchedQuads
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>Gets the bounds and the colour of every quad waiting in <paramref name="batch"/>.</summary>
    public static List<(RectangleF Bounds, uint Color)> Of(SpriteBatch batch)
    {
        int count = (int)typeof(SpriteBatch).GetField("_itemCount", Private)!.GetValue(batch)!;
        Array items = (Array)typeof(SpriteBatch).GetField("_items", Private)!.GetValue(batch)!;
        List<(RectangleF, uint)> quads = [];
        for (int i = 0; i < count; i++)
        {
            object item = items.GetValue(i)!;
            Vertex2D topLeft = Corner(item, "VertexTL");
            Vector3 bottomRight = Corner(item, "VertexBR").Position;
            quads.Add((new RectangleF(
                topLeft.Position.X, topLeft.Position.Y, bottomRight.X - topLeft.Position.X, bottomRight.Y - topLeft.Position.Y), topLeft.Color));
        }

        return quads;
    }

    private static Vertex2D Corner(object item, string name) => (Vertex2D)item.GetType().GetField(name)!.GetValue(item)!;
}
