// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Silk.NET.OpenGL;

namespace Carbon.ArtStudio.Rendering;

/// <summary>
/// Rasterizes 44×44 solid-black item silhouettes in OpenGL and computes the exact Intersection-over-Union (IoU) against
/// every shipped item (<c>ItemArtShapeTests</c> &lt; 95% gate).
/// </summary>
internal static class SilhouetteIoUScorer
{
    private const int CellSize = 44;

    public static (float MaxIoU, string ClosestCode) ScoreAgainstShipped(
        IGraphicsDevice device,
        GeometryBatch batch,
        CompiledItemVectorArt candidate,
        VectorArtLibrary silhouetteLibrary,
        ItemRules itemRules)
    {
        using RenderTarget2D rt = new(device.Gl, device.StateCache, CellSize, CellSize, TextureFilter.Nearest);
        Matrix4x4 proj = Matrix4x4.CreateOrthographicOffCenter(0f, CellSize, CellSize, 0f, -1f, 1f);

        bool[] candidateMask = Rasterize(device, rt, batch, proj, candidate);
        float maxIoU = 0f;
        string closest = "none";

        ReadOnlySpan<ItemArchetype> all = itemRules.Items.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemArchetype arch = all[i];
            if (!silhouetteLibrary.TryGetItem(arch.Id, out CompiledItemVectorArt? shipped) ||
                string.Equals(shipped.Key, candidate.Key, StringComparison.Ordinal))
            {
                continue;
            }

            bool[] other = Rasterize(device, rt, batch, proj, shipped);
            float iou = ComputeIoU(candidateMask, other);
            if (iou > maxIoU)
            {
                maxIoU = iou;
                closest = arch.Code;
            }
        }

        return (maxIoU, closest);
    }

    private static bool[] Rasterize(
        IGraphicsDevice device,
        RenderTarget2D rt,
        GeometryBatch batch,
        Matrix4x4 proj,
        CompiledItemVectorArt item)
    {
        rt.Bind();
        device.SetClearColor(Vector4.One);
        device.Clear(ClearBufferMask.ColorBufferBit);

        batch.Begin(proj);
        VectorRigRenderer.DrawItemIcon(batch, item, new Vector2(CellSize * 0.5f, CellSize * 0.5f), CellSize);
        batch.End();

        byte[] rgb = new byte[CellSize * CellSize * 3];
        device.Gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
        device.Gl.ReadPixels(0, 0, CellSize, CellSize, PixelFormat.Rgb, PixelType.UnsignedByte, rgb.AsSpan());

        bool[] mask = new bool[CellSize * CellSize];
        for (int i = 0; i < mask.Length; i++)
        {
            int idx = i * 3;
            mask[i] = rgb[idx] < 200 || rgb[idx + 1] < 200 || rgb[idx + 2] < 200;
        }

        return mask;
    }

    private static float ComputeIoU(bool[] a, bool[] b)
    {
        int inter = 0;
        int union = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] && b[i])
            {
                inter++;
            }

            if (a[i] || b[i])
            {
                union++;
            }
        }

        return union == 0 ? 0f : (float)inter / union;
    }
}
