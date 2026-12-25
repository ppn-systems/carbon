// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// What a batch holds between <c>Begin</c> and its flush. The one reader of the batches in the tests: how they store a
/// shape or a sprite is known here only.
/// </summary>
internal static class BatchContents
{
    public static ReadOnlySpan<VertexColor> Vertices(GeometryBatch batch) => batch.PendingVertices;

    public static ReadOnlySpan<ushort> Indices(GeometryBatch batch) => batch.PendingIndices;

    public static int VertexCount(GeometryBatch batch) => batch.PendingVertices.Length;

    public static int SpriteCount(SpriteBatch batch) => batch.PendingItems.Length;

    /// <summary>Where each queued sprite lies, from its top-left to its bottom-right corner.</summary>
    public static List<RectangleF> SpriteBounds(SpriteBatch batch)
    {
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        List<RectangleF> bounds = new(items.Length);
        foreach (ref readonly SpriteBatchItem item in items)
        {
            Vector3 topLeft = item.VertexTL.Position;
            Vector3 bottomRight = item.VertexBR.Position;
            bounds.Add(new RectangleF(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y));
        }

        return bounds;
    }
}
