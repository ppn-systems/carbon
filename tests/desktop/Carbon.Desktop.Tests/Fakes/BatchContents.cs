// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Graphics.OpenGL.Abstractions;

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

    /// <summary>A copy of each queued sprite, to tell what two draws queued apart.</summary>
    public static object[] QueuedSprites(SpriteBatch batch)
    {
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        object[] queued = new object[items.Length];
        for (int i = 0; i < queued.Length; i++)
        {
            queued[i] = items[i];
        }

        return queued;
    }

    /// <summary>The bytes of every queued sprite's four vertices, in the order queued.</summary>
    public static byte[] SpriteVertexBytes(SpriteBatch batch)
    {
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        List<Vertex2D> vertices = new(items.Length * 4);
        foreach (ref readonly SpriteBatchItem item in items)
        {
            vertices.Add(item.VertexTL);
            vertices.Add(item.VertexTR);
            vertices.Add(item.VertexBR);
            vertices.Add(item.VertexBL);
        }

        return MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(vertices)).ToArray();
    }

    /// <summary>Where each queued sprite lies, from its top-left to its bottom-right corner.</summary>
    public static List<RectangleF> SpriteBounds(SpriteBatch batch)
    {
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        List<RectangleF> bounds = new(items.Length);
        foreach (ref readonly SpriteBatchItem item in items)
        {
            Vector2 topLeft = item.VertexTL.Position;
            Vector2 bottomRight = item.VertexBR.Position;
            bounds.Add(new RectangleF(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y));
        }

        return bounds;
    }

    /// <summary>Where each queued sprite lies and the colour of its top-left corner, to tell texts apart.</summary>
    public static List<(RectangleF Bounds, uint Color)> TintedSprites(SpriteBatch batch)
    {
        List<RectangleF> bounds = SpriteBounds(batch);
        List<(RectangleF, uint)> tinted = new(bounds.Count);
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        for (int i = 0; i < bounds.Count; i++)
        {
            tinted.Add((bounds[i], items[i].VertexTL.Color));
        }

        return tinted;
    }

    /// <summary>Each queued sprite with all that decides its pixels: place, colour, part of the texture and the texture.</summary>
    public static List<(RectangleF Bounds, uint Color, Vector2 Uv, ITexture Texture)> Sprites(SpriteBatch batch)
    {
        ReadOnlySpan<SpriteBatchItem> items = batch.PendingItems;
        List<RectangleF> bounds = SpriteBounds(batch);
        List<(RectangleF, uint, Vector2, ITexture)> sprites = new(items.Length);
        for (int i = 0; i < items.Length; i++)
        {
            sprites.Add((bounds[i], items[i].VertexTL.Color, items[i].VertexTL.TexCoord, items[i].Texture));
        }

        return sprites;
    }
}
