// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>
/// The marks killed monsters leave on the ground: at most <see cref="Capacity"/>, the oldest replaced, each gone after
/// <see cref="Seconds"/>. Fixed-size: nothing allocates per frame.
/// </summary>
internal sealed class ImpactStains
{
    public const int Capacity = 24;
    public const float Seconds = 6f;

    private const float FadeSeconds = 1.5f;
    private const float SmallestUnits = 9f;
    private const float LargestUnits = 26f;
    private const float UnitsPerRadius = 1.6f;
    private const float Alpha = 120f;

    private readonly Stain[] _stains = new Stain[Capacity];
    private int _next;

    /// <summary>Gets how many stains are on the ground.</summary>
    public int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Capacity; i++)
            {
                if (_stains[i].Remaining > 0f)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Gets whether a stain lies at <paramref name="position"/>.</summary>
    public bool HasStainAt(Vector2 position)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_stains[i].Remaining > 0f && _stains[i].Position == position)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Leaves the mark of a monster of <paramref name="radius"/> at <paramref name="position"/>.</summary>
    public void Add(Vector2 position, ImpactMaterial material, float radius)
    {
        _stains[_next] = new Stain { Position = position, Material = material, Size = SizeFor(radius), Remaining = Seconds };
        _next = (_next + 1) % Capacity;
    }

    public void Update(float dt)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (_stains[i].Remaining > 0f)
            {
                _stains[i].Remaining -= dt;
            }
        }
    }

    public void Clear() => Array.Clear(_stains);

    public void Draw(GeometryBatch batch)
    {
        for (int i = 0; i < Capacity; i++)
        {
            ref readonly Stain stain = ref _stains[i];
            if (stain.Remaining <= 0f)
            {
                continue;
            }

            ColorRgba body = ImpactMaterialColors.Body(stain.Material);
            byte alpha = (byte)(Alpha * Math.Clamp(stain.Remaining / FadeSeconds, 0f, 1f));
            ColorRgba color = new(body.R, body.G, body.B, alpha);

            // A flat stepped patch with two droplets beside it, on the art pixel grid.
            float rx = stain.Size;
            float ry = rx * PixelGround.Flatten;
            PixelGround.Disk(batch, stain.Position, rx, ry, color);
            PixelGround.Disk(batch, stain.Position + new Vector2(rx, ry * 0.5f), rx * 0.28f, ry * 0.28f, color);
            PixelGround.Disk(batch, stain.Position + new Vector2(-rx * 0.85f, -ry * 0.7f), rx * 0.2f, ry * 0.2f, color);
        }
    }

    /// <summary>Gets the half width of the stain of a monster of <paramref name="radius"/>.</summary>
    internal static float SizeFor(float radius) => Math.Clamp(radius * UnitsPerRadius, SmallestUnits, LargestUnits) * 0.5f;

    private struct Stain
    {
        public Vector2 Position;
        public ImpactMaterial Material;
        public float Size;
        public float Remaining;
    }
}
