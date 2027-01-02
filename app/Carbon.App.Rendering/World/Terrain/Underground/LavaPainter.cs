// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.App.Rendering.Atmospherics;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Terrain.Shores.Edges;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>
/// A lake of molten rock and its shore (ADR-227 D8), in art pixels fixed to the world. The shore is not the tiles' edge:
/// it follows the waves of <see cref="ShoreLine"/> and rounds the corners, so that a stair of tiles reads as one flowing
/// line. From the land inward lie singed ground, a bank of the land's own things, a broken hot line, darker melt with
/// much crust, and then large dark plates. Walking and the harm follow the tiles; this is the picture only.
/// </summary>
internal static class LavaPainter
{
    private const float Pixel = ArtPixels.Size;
    private const int Around = 2;
    private const int Span = (2 * Around) + 1;
    private const float Window = TileCanvas.Side;

    // Art pixels from the shore line: how wide the first, cooler melt is, and how far the singed ground reaches.
    private const float CoolWidth = 11f;
    private const float SingedWidth = 13f;
    private const float OpenWater = 100f;
    private const float CoolSwing = 6f;
    private const float CoolRipple = 3f;
    private const float CrustFrom = 0.62f;
    private const float OpenRipple = 0.25f;

    // Art pixels from the shore past which the waves of the coast change nothing of what is painted.
    private const float Settled = 34f;

    // Every tile about this one is lava.
    private const uint OpenLake = (1u << (Span * Span)) - 1u;

    // Art pixels asked of the shore about one tile, each way, and how many of them lie above it.
    private const int FieldSide = 28;
    private const int Above = 3;

    // Plate middles kept each way about a tile, and how far a crack is bent from its place.
    private const int Lattice = 6;
    private const float Bent = 8f;

    private const uint BankSalt = 211u;
    private const uint HotSalt = 223u;
    private const uint SingedSalt = 227u;
    private const uint ThingSalt = 229u;
    private const uint FlakeSalt = 233u;
    private const uint PlaceXSalt = 53u;
    private const uint PlaceYSalt = 54u;
    private const uint SkinSalt = 55u;

    private static readonly ColorRgba s_bright = new(0xFF, 0xEA, 0x80, 255);
    private static readonly ColorRgba s_hot = new(0xFF, 0xB4, 0x28, 255);
    private static readonly ColorRgba s_seam = new(0xE8, 0x70, 0x0E, 255);
    private static readonly ColorRgba s_bed = new(0x8A, 0x22, 0x0A, 255);
    private static readonly ColorRgba s_plate = new(0x4C, 0x14, 0x0A, 255);
    private static readonly ColorRgba s_plateDark = new(0x38, 0x0E, 0x08, 255);
    private static readonly ColorRgba s_cool = new(0x2E, 0x0C, 0x08, 255);
    private static readonly ColorRgba s_coolCrack = new(0x8A, 0x2A, 0x0A, 255);
    private static readonly ColorRgba s_flake = new(0x34, 0x10, 0x0A, 255);

    /// <summary>Paints the lava tile of <paramref name="canvas"/> in <paramref name="land"/>.</summary>
    public static void Paint(LavaTiles kept, in TileCanvas canvas, in RockNeighbourhood around, BiomeKind land) =>
        Lay(in canvas, Of(kept, canvas.TileX, canvas.TileY, in around, land, molten: true));

    /// <summary>Paints what of a lake's shore lies on the floor tile of <paramref name="canvas"/>, if a lake is near.</summary>
    public static void PaintShore(LavaTiles kept, in TileCanvas canvas, in RockNeighbourhood around, BiomeKind land) =>
        Lay(in canvas, Of(kept, canvas.TileX, canvas.TileY, in around, land, molten: false));

    /// <summary>Paints a tile's pixels ahead of its bake; gives whether there was anything to paint.</summary>
    public static bool Prepare(LavaTiles kept, int tileX, int tileY, in RockNeighbourhood around, BiomeKind land, bool molten)
    {
        uint signature = Signature(in around, land, molten);
        if (signature == 0u || kept.TryGet(TileKey.Pack(tileX, tileY), signature, out _))
        {
            return false;
        }

        _ = Of(kept, tileX, tileY, in around, land, molten);
        return true;
    }

    /// <summary>Gets whether lava lies on or beside a tile: only then does a floor tile show any of it.</summary>
    public static bool Reaches(in RockNeighbourhood around) => LavaBeside(in around);

    // What a tile's picture follows from, beside its place: the lava around it, the land and which side of the shore it
    // is. Nought when the tile shows nothing of a lake.
    private static uint Signature(in RockNeighbourhood around, BiomeKind land, bool molten)
    {
        // On the floor nothing of a lake reaches farther than one tile.
        if (!molten && !LavaBeside(in around))
        {
            return 0u;
        }

        uint lava = 0u;
        for (int dy = -Around; dy <= Around; dy++)
        {
            for (int dx = -Around; dx <= Around; dx++)
            {
                lava |= around.Lava(dx, dy) ? 1u << (((dy + Around) * Span) + dx + Around) : 0u;
            }
        }

        return lava == 0u ? 0u : lava | ((molten ? 1u : 0u) << 25) | ((uint)land << 26);
    }

    private static ReadOnlySpan<ColorRgba> Of(
        LavaTiles kept, int tileX, int tileY, in RockNeighbourhood around, BiomeKind land, bool molten)
    {
        uint signature = Signature(in around, land, molten);
        if (signature == 0u)
        {
            return default;
        }

        long key = TileKey.Pack(tileX, tileY);
        if (kept.TryGet(key, signature, out ReadOnlySpan<ColorRgba> pixels))
        {
            return pixels;
        }

        Span<ColorRgba> painted = kept.Keep(key, signature);
        Draw(painted, tileX, tileY, signature, land, molten);
        return painted;
    }

    // The art pixels a tile's side touches: the first of them and how many. The outer ones are clipped by the canvas.
    private static (int First, int Count) PixelsOf(int tile)
    {
        int first = ArtPixels.At(tile * TileCanvas.Side);
        return (first, ArtPixels.At((tile * TileCanvas.Side) + TileCanvas.Side - 0.01f) - first + 1);
    }

    // Row by row, each stretch of one colour as one rectangle; a pixel of no colour is left to what lies below.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Lay(in TileCanvas canvas, ReadOnlySpan<ColorRgba> pixels)
    {
        if (pixels.IsEmpty)
        {
            return;
        }

        (int left, int width) = PixelsOf(canvas.TileX);
        (int top, int height) = PixelsOf(canvas.TileY);
        for (int row = 0; row < height; row++)
        {
            ReadOnlySpan<ColorRgba> line = pixels.Slice(row * LavaTiles.Side, width);
            int from = 0;
            for (int column = 1; column <= line.Length; column++)
            {
                if (column < line.Length && line[column].Equals(line[from]))
                {
                    continue;
                }

                if (line[from].A > 0)
                {
                    canvas.Fill((left + from) * Pixel, (top + row) * Pixel, (left + column) * Pixel, (top + row + 1) * Pixel, line[from]);
                }

                from = column;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Draw(Span<ColorRgba> pixels, int tileX, int tileY, uint signature, BiomeKind land, bool molten)
    {
        Span<bool> lava = stackalloc bool[Span * Span];
        for (int i = 0; i < lava.Length; i++)
        {
            lava[i] = (signature & (1u << i)) != 0u;
        }

        (int left, int width) = PixelsOf(tileX);
        (int top, int height) = PixelsOf(tileY);

        // The shore is asked of a pixel more than once, and of its neighbours: each is worked out once.
        Span<float> field = stackalloc float[FieldSide * FieldSide];
        field.Fill(float.NaN);
        Shore shore = new(lava, field, tileX, tileY, left - 1, top - Above, open: (signature & OpenLake) == OpenLake);

        // The middles of the plates about the tile, of each of the three sizes.
        Span<Vector2> sites = stackalloc Vector2[3 * Lattice * Lattice];
        Span<int> places = stackalloc int[3 * Lattice * Lattice];
        Plates plates = new(sites, places, tileX * TileCanvas.Side, tileY * TileCanvas.Side);
        LavaShoreStyle style = LavaShoreStyle.Of(land);
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                pixels[(row * LavaTiles.Side) + column] = ColorAt(left + column, top + row, in shore, in plates, in style, molten);
            }
        }
    }

    private static bool LavaBeside(in RockNeighbourhood around)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (around.Lava(dx, dy))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static ColorRgba ColorAt(int px, int py, in Shore shore, in Plates plates, in LavaShoreStyle style, bool molten)
    {
        float at = shore.At(px, py);
        if (at > 0f)
        {
            // Where the land lies to the north, one sees the low face of its bank, and its warm foot.
            if (at < 6f)
            {
                if (shore.At(px, py - 2) <= 0f)
                {
                    return style.Face;
                }

                if (shore.At(px, py - 3) <= 0f)
                {
                    return s_bed;
                }
            }

            return Melt(px, py, at, in plates);
        }

        float width = ShoreLine.Reach(px, py, -1, 5, BankSalt);

        // On a lava tile there is no ground to show through, so what is land there is bank.
        if (at > -MathF.Max(width, 0f) || molten)
        {
            return Bank(px, py, at, MathF.Max(width, 1f), in shore, in style);
        }

        return Singed(px, py, -at - MathF.Max(width, 0f), in style);
    }

    private static ColorRgba Bank(int px, int py, float at, float width, in Shore shore, in LavaShoreStyle style)
    {
        // The edge takes the light from the upper left: bright where the lava lies up or left of it.
        if (at > -1.2f)
        {
            return shore.At(px - 1, py - 1) > 0f ? style.Lip : style.Bank;
        }

        float edge = Math.Clamp(-at / width, 0f, 1f);
        uint thing = TerrainSurface.Hash(px >> 1, py >> 1, ThingSalt);
        switch (style.Detail)
        {
            case LavaBankDetail.Roots:
                // A glowing thread here and there, alive away from the edge and dying toward it.
                if (edge > 0.35f && thing % 17u == 0u)
                {
                    return style.Thing with { A = (byte)(255f * edge) };
                }

                return ShoreLine.Noise(px + (py / 2), py, 3, ThingSalt) > 0.25f ? style.Dark : style.Bank;
            case LavaBankDetail.Mud:
                if (thing % 11u == 0u)
                {
                    return (py & 1) == 0 ? style.Thing : style.Thing with { R = 0x48, G = 0x46, B = 0x50 };
                }

                return MathF.Abs(ShoreLine.Noise(px, py, 4, ThingSalt)) < 0.09f ? style.Dark : style.Bank;
            case LavaBankDetail.Crystals:
                if (thing % 9u == 0u)
                {
                    ColorRgba crystal = edge < 0.5f ? new ColorRgba(0xFF, 0x62, 0x5A, 255) : style.Thing;
                    return (py & 1) == 0 && (px & 1) == 0 ? new ColorRgba(0xF4, 0xEC, 0xFF, 255) : crystal;
                }

                return ShoreLine.Noise(px, py, 5, ThingSalt) > 0.1f ? style.Bank : style.Dark;
            case LavaBankDetail.Basalt:
            default:
                return thing % 9u == 0u ? style.Thing : ShoreLine.Noise(px, py, 5, ThingSalt) > 0f ? style.Bank : style.Dark;
        }
    }

    // Loose patches, thinner the farther from the bank, with a bare stretch now and then.
    private static ColorRgba Singed(int px, int py, float beyond, in LavaShoreStyle style)
    {
        if (beyond > SingedWidth || ShoreLine.Noise(px, py, 23, SingedSalt) < -0.5f)
        {
            return default;
        }

        float share = beyond / SingedWidth;
        float patch = ShoreLine.Noise(px, py, 5, SingedSalt + 1u) + (0.5f * ShoreLine.Noise(px, py, 3, SingedSalt + 2u));
        return patch < (share * 1.5f) - 0.7f ? default : style.Singed with { A = (byte)(share < 0.25f ? 170 : share < 0.6f ? 120 : 80) };
    }

    // From the shore inward: the broken hot line, darker melt thick with crust and flakes, and the open lake.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static ColorRgba Melt(int px, int py, float at, in Plates plates)
    {
        if (at <= 1.4f)
        {
            return ShoreLine.Noise(px, py, 4, HotSalt) > -0.2f ? ShoreLine.Noise(px, py, 11, HotSalt) > 0.2f ? s_bright : s_hot : s_cool;
        }

        float x = (px + 0.5f) * Pixel;
        float y = (py + 0.5f) * Pixel;

        // The point is pushed about before it is looked up, so no crack runs straight.
        float bentX = x + (6f * MathF.Sin((y * 0.11f) + (x * 0.031f))) + (2f * MathF.Sin(y * 0.37f));
        float bentY = y + (6f * MathF.Sin((x * 0.097f) - (y * 0.027f))) + (2f * MathF.Sin(x * 0.33f));

        // A few cooled flakes have drifted off the shore.
        if (at is > 3f and < 14f && ShoreLine.Noise(px, py, 4, FlakeSalt) > 0.62f)
        {
            return s_flake;
        }

        // The noise is read only where it can still decide: it moves the edge of the cool zone by its two swings at most.
        if (at < CoolWidth + CoolSwing + CoolRipple &&
            at < CoolWidth + (CoolSwing * ShoreLine.Noise(px, py, 13, FlakeSalt + 1u)) + (CoolRipple * ShoreLine.Noise(px, py, 5, FlakeSalt + 2u)))
        {
            float small = plates.Crack(Plates.Small, bentX, bentY, out _);
            return small < 1.6f ? s_coolCrack : s_cool;
        }

        // One or two open pools in a view.
        float open = ShoreLine.Noise(px, py, 61, SkinSalt);
        open = open > CrustFrom - OpenRipple ? open + (OpenRipple * ShoreLine.Noise(px, py, 9, SkinSalt)) : open;
        if (open > 0.7f)
        {
            return open > 0.8f ? s_hot : s_seam;
        }

        float gap = plates.Crack(Plates.Great, bentX, bentY, out int plate);
        if (gap < 2f)
        {
            return ShoreLine.Noise(px, py, 37, HotSalt) > 0.35f ? s_hot : s_seam;
        }

        if (gap < 4f || open > CrustFrom)
        {
            return s_bed;
        }

        // Toward the shore the great rafts are broken into small ones.
        if (at < 30f && plates.Crack(Plates.Broken, bentX, bentY, out _) < 1.5f)
        {
            return s_bed;
        }

        return AmbientAnimator.Hash01(SkinSalt, plate) < 0.5f ? s_plate : s_plateDark;
    }

    // The middles of the plates about one tile, worked out on first use and kept for its pixels.
    private readonly ref struct Plates
    {
        public const int Small = 0;
        public const int Great = 1;
        public const int Broken = 2;

        private readonly Span<Vector2> _sites;
        private readonly Span<int> _places;
        private readonly float _left;
        private readonly float _top;

        public Plates(Span<Vector2> sites, Span<int> places, float left, float top)
        {
            _sites = sites;
            _places = places;
            _left = left;
            _top = top;
            sites.Fill(new Vector2(float.NaN));
        }

        // The plate a point is on is the one whose middle is nearest; the crack runs where the next one is about as near.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        public float Crack(int size, float x, float y, out int plate)
        {
            float span = size == Small ? 17f : size == Great ? 46f : 19f;
            int firstX = (int)MathF.Floor((_left - Bent) / span) - 1;
            int firstY = (int)MathF.Floor((_top - Bent) / span) - 1;
            int gx = (int)MathF.Floor(x / span);
            int gy = (int)MathF.Floor(y / span);
            float nearest = float.MaxValue;
            float second = float.MaxValue;
            plate = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                int row = Math.Clamp(gy + dy - firstY, 0, Lattice - 1);
                for (int dx = -1; dx <= 1; dx++)
                {
                    int at = (((size * Lattice) + row) * Lattice) + Math.Clamp(gx + dx - firstX, 0, Lattice - 1);
                    if (float.IsNaN(_sites[at].X))
                    {
                        int place = ((gy + dy) * 7919) + gx + dx;
                        _places[at] = place;
                        _sites[at] = new Vector2(
                            (gx + dx + 0.1f + (0.8f * AmbientAnimator.Hash01(PlaceXSalt, place))) * span,
                            (gy + dy + 0.1f + (0.8f * AmbientAnimator.Hash01(PlaceYSalt, place))) * span);
                    }

                    float distance = Vector2.DistanceSquared(_sites[at], new Vector2(x, y));
                    if (distance < nearest)
                    {
                        second = nearest;
                        nearest = distance;
                        plate = _places[at];
                    }
                    else if (distance < second)
                    {
                        second = distance;
                    }
                }
            }

            return MathF.Sqrt(second) - MathF.Sqrt(nearest);
        }
    }

    // How far an art pixel lies from the drawn shore, in art pixels: above zero on the lava's side. The edge is where a
    // tile-wide square about the point holds as much lava as ground, which rounds every corner, and the waves of the
    // coast push it to and fro.
    private readonly ref struct Shore(ReadOnlySpan<bool> lava, Span<float> field, int tileX, int tileY, int left, int top, bool open)
    {
        private readonly ReadOnlySpan<bool> _lava = lava;
        private readonly Span<float> _field = field;

        public float At(int px, int py)
        {
            if (open)
            {
                return OpenWater;
            }

            ref float kept = ref _field[((py - top) * FieldSide) + px - left];
            if (float.IsNaN(kept))
            {
                kept = this.Measure(px, py);
            }

            return kept;
        }

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        private float Measure(int px, int py)
        {
            float x = ((px + 0.5f) * Pixel) - (tileX * TileCanvas.Side);
            float y = ((py + 0.5f) * Pixel) - (tileY * TileCanvas.Side);
            float share = this.Share(x, y);
            float away = share <= 0f ? -this.Nearest(x, y, true) : share >= 1f ? this.Nearest(x, y, false) : (share - 0.5f) * Window;
            float at = away / Pixel;
            return MathF.Abs(at) > Settled ? at : at + ShoreLine.Wave(px, py);
        }

        private bool IsLava(int dx, int dy) =>
            _lava[((Math.Clamp(dy, -Around, Around) + Around) * Span) + Math.Clamp(dx, -Around, Around) + Around];

        // The share of the square about the point that is lava.
        private float Share(float x, float y)
        {
            const float Half = Window * 0.5f;
            int x0 = (int)MathF.Floor((x - Half) / TileCanvas.Side);
            int y0 = (int)MathF.Floor((y - Half) / TileCanvas.Side);
            float acrossFirst = (((x0 + 1) * TileCanvas.Side) - (x - Half)) / Window;
            float downFirst = (((y0 + 1) * TileCanvas.Side) - (y - Half)) / Window;
            return (acrossFirst * downFirst * (this.IsLava(x0, y0) ? 1f : 0f)) +
                ((1f - acrossFirst) * downFirst * (this.IsLava(x0 + 1, y0) ? 1f : 0f)) +
                (acrossFirst * (1f - downFirst) * (this.IsLava(x0, y0 + 1) ? 1f : 0f)) +
                ((1f - acrossFirst) * (1f - downFirst) * (this.IsLava(x0 + 1, y0 + 1) ? 1f : 0f));
        }

        // How far the nearest tile that is lava, or is not, lies, in picture units.
        private float Nearest(float x, float y, bool molten)
        {
            float least = Around * TileCanvas.Side * Around * TileCanvas.Side;
            for (int dy = -Around; dy <= Around; dy++)
            {
                for (int dx = -Around; dx <= Around; dx++)
                {
                    if (this.IsLava(dx, dy) != molten)
                    {
                        continue;
                    }

                    float ex = MathF.Max(MathF.Max((dx * TileCanvas.Side) - x, x - ((dx + 1) * TileCanvas.Side)), 0f);
                    float ey = MathF.Max(MathF.Max((dy * TileCanvas.Side) - y, y - ((dy + 1) * TileCanvas.Side)), 0f);
                    least = MathF.Min(least, (ex * ex) + (ey * ey));
                }
            }

            return MathF.Sqrt(least);
        }
    }
}
