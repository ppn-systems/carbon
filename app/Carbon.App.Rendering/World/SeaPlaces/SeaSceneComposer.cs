// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;
using Carbon.Maps.Landmarks.Places;
using Carbon.Primitives.Hashing;

namespace Carbon.App.Rendering.World.SeaPlaces;

/// <summary>
/// Lays a place into the sea bed (ADR-211 D7): an uneven spread of sand and silt that runs out into the water, the shade
/// the thing casts on it, the thing itself with its feet buried, and what has fallen from it and grown about it. The
/// ground is by chance for each place, from the tile of its anchor. A pure function, run once for a place and off the
/// frame.
/// </summary>
internal static class SeaSceneComposer
{
    public const int Width = 460;

    public const int Height = 340;

    /// <summary>The cell of the scene that lies on the middle of the anchor's tile.</summary>
    public const int AnchorX = 230;

    public const int AnchorY = 150;

    public const int ChestWidth = 48;

    public const int ChestHeight = 36;

    public const int ChestAnchorX = 24;

    public const int ChestAnchorY = 18;

    // How far out and how high a cell counts as, in cells.
    private const float OutX = 109f;

    private const float OutY = 83f;

    private const float HeightStep = 36f;

    // The middle of the spread of sand: below the anchor, so that the chest lies in it too.
    private const int BedX = AnchorX;

    private const int BedY = AnchorY + 26;

    /// <summary>Composes the wreck or the temple anchored on a tile.</summary>
    public static SeaPicture Place(PlaceKind kind, int tileX, int tileY)
    {
        SeaPlacePlan plan = SeaPlacePlan.Of(tileX, tileY);
        bool temple = kind == PlaceKind.SunkenTemple;
        int salt = (int)SpatialHash.MixCell(0x5EA5CE4EUL, tileX, tileY);
        Scene scene = new(Width, Height, salt);

        CellSketch<SeaInk> thing = temple
            ? new CellSketch<SeaInk>(TemplePainter.Width, TemplePainter.Height, SeaInk.Edge)
            : new CellSketch<SeaInk>(ShipwreckPainter.Width, ShipwreckPainter.Height, SeaInk.Edge);
        if (temple)
        {
            TemplePainter.Paint(thing, plan.Layout);
        }
        else
        {
            ShipwreckPainter.Paint(thing, plan.Layout);
        }

        int anchorX = temple ? TemplePainter.AnchorX : ShipwreckPainter.AnchorX;
        int anchorY = temple ? TemplePainter.AnchorY : ShipwreckPainter.AnchorY;
        int left = AnchorX - (plan.Mirrored ? thing.Width - 1 - anchorX : anchorX);

        Spread(scene, salt);
        scene.Stand(thing.Cells(plan.Mirrored), thing.Width, left, AnchorY - anchorY);
        scene.Shade();
        scene.Bury(AnchorY - 8, deep: temple ? 9 : 8);
        if (temple)
        {
            Silt(scene, salt);
        }

        Strew(scene, salt, temple);
        return scene.Picture(AnchorX, AnchorY, AnchorY + 28);
    }

    /// <summary>Composes the chest of a place, with the silt about its feet.</summary>
    public static SeaPicture Chest(int tileX, int tileY)
    {
        int salt = (int)SpatialHash.MixCell(0x5EAC4E57UL, tileX, tileY);
        Scene scene = new(ChestWidth, ChestHeight, salt);
        CellSketch<SeaInk> chest = new(SeaChestPainter.Width, SeaChestPainter.Height, SeaInk.Edge);
        SeaChestPainter.Paint(chest);
        scene.Stand(
            chest.Cells(mirrored: false), chest.Width, ChestAnchorX - SeaChestPainter.AnchorX,
            ChestAnchorY - SeaChestPainter.AnchorY);
        scene.Shade();
        scene.Bury(0, deep: 5);
        return scene.Picture(ChestAnchorX, ChestAnchorY, ChestAnchorY + 8);
    }

    // Sand in the middle, silt about it, its edge broken and thinning into the water.
    private static void Spread(Scene scene, int salt)
    {
        float radiusX = 140f + (CellHash.Value(salt, 1) * 18f);
        float radiusY = 90f + (CellHash.Value(salt, 2) * 14f);
        float first = CellHash.Value(salt, 3) * MathF.Tau;
        float second = CellHash.Value(salt, 4) * MathF.Tau;
        float third = CellHash.Value(salt, 5) * MathF.Tau;
        for (int y = 0; y < scene.Height; y++)
        {
            for (int x = 0; x < scene.Width; x++)
            {
                float dx = (x - BedX) / radiusX;
                float dy = (y - BedY) / radiusY;
                float turn = MathF.Atan2(dy, dx);
                float reach = 1f + (0.13f * MathF.Sin((2f * turn) + first)) + (0.09f * MathF.Sin((3f * turn) + second)) +
                    (0.05f * MathF.Sin((7f * turn) + third));
                float far = (MathF.Sqrt((dx * dx) + (dy * dy)) / reach) + ((Noise(x, y, 11, salt) - 0.5f) * 0.34f);
                float grain = CellHash.Value((x / 3) + salt, y / 2);
                int alpha = (int)MathF.Floor((Math.Clamp((1f - far) / 0.52f, 0f, 1f) * 6.6f) + ((grain - 0.5f) * 1.5f));
                if (far >= 1f || alpha < 0)
                {
                    continue;
                }

                float patch = Noise(x, y, 26, salt + 7);
                SeaInk ink = far + ((patch - 0.5f) * 0.6f) < 0.46f ? SeaInk.Sand : far < 0.72f ? SeaInk.Silt : SeaInk.SiltDeep;
                float ripple = MathF.Sin(((y + (5f * MathF.Sin((x * 0.045f) + first))) * 0.62f) + (Noise(x, y, 40, salt) * 4f));
                float shown = Noise(x, y, 17, salt + 3);
                if (ripple > 0.82f && shown > 0.46f && far < 0.8f)
                {
                    ink = ink == SeaInk.Sand ? SeaInk.SandLit : SeaInk.Sand;
                }
                else if (ripple < -0.86f && shown > 0.5f)
                {
                    ink = ink == SeaInk.Sand ? SeaInk.Silt : SeaInk.SiltDeep;
                }

                float speck = CellHash.Value(x + salt, y * 3);
                if (speck < 0.006f)
                {
                    ink = SeaInk.SandPale;
                }

                scene.Bed(x, y, ink, alpha);
            }
        }
    }

    // Sand lying in patches on the floor of a temple.
    private static void Silt(Scene scene, int salt)
    {
        for (int i = 0; i < 9; i++)
        {
            int cx = AnchorX + CellHash.Range(salt, 20 + i, -78, 78);
            int cy = AnchorY + CellHash.Range(salt, 40 + i, -4, 34);
            int rx = CellHash.Range(salt, 60 + i, 7, 19);
            int ry = CellHash.Range(salt, 80 + i, 2, 5);
            for (int y = cy - ry; y <= cy + ry; y++)
            {
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    float d = MathF.Sqrt(((x - cx) * (x - cx) / (float)(rx * rx)) + ((y - cy) * (y - cy) / (float)(ry * ry)));
                    if (d + ((CellHash.Value((x / 2) + salt, y) - 0.5f) * 0.7f) < 0.9f)
                    {
                        scene.Cover(x, y, d < 0.45f ? SeaInk.Sand : SeaInk.Silt);
                    }
                }
            }
        }
    }

    // Stones, weed, coral and what broke off, close together by the thing and few far from it.
    private static void Strew(Scene scene, int salt, bool temple)
    {
        CellSketch<SeaInk> loose = new(scene.Width, scene.Height, SeaInk.Edge);
        for (int i = 0; i < 70; i++)
        {
            float turn = CellHash.Value(salt, 100 + i) * MathF.Tau;
            float far = 0.25f + (MathF.Pow(CellHash.Value(salt, 200 + i), 1.4f) * 0.68f);
            int x = BedX + (int)(MathF.Cos(turn) * far * 150f);
            int y = BedY + (int)(MathF.Sin(turn) * far * 92f);
            if (!scene.IsClear(x, y, 7))
            {
                continue;
            }

            float kind = CellHash.Value(salt, 300 + i);
            int size = CellHash.Range(salt, 400 + i, 0, 3);
            if (kind < 0.26f)
            {
                SeaBedPieces.Rock(loose, x, y, 2 + size, 1 + (size / 2) + 1);
            }
            else if (kind < 0.55f)
            {
                SeaBedPieces.Weed(loose, x, y, 6 + (size * 3));
            }
            else if (kind < 0.61f)
            {
                SeaBedPieces.Coral(loose, x, y, plum: (i & 1) == 0);
            }
            else if (temple)
            {
                SeaBedPieces.Slab(loose, x, y, 4 + (size * 2), size - 1);
            }
            else
            {
                SeaBedPieces.Plank(loose, x, y, 7 + (size * 4), CellHash.Range(salt, 500 + i, -5, 5));
            }
        }

        scene.Strew(loose.Cells(mirrored: false));

        // What grows from the foot of the thing and on it.
        CellSketch<SeaInk> grown = new(scene.Width, scene.Height, SeaInk.Edge);
        for (int i = 0; i < 16; i++)
        {
            int x = AnchorX + CellHash.Range(salt, 600 + i, -92, 92);
            int foot = scene.FootOf(x);
            if (foot > AnchorY - 8)
            {
                SeaBedPieces.Weed(grown, x, foot + CellHash.Range(salt, 620 + i, -1, 4), CellHash.Range(salt, 640 + i, 5, 14));
            }
        }

        scene.Strew(grown.Cells(mirrored: false));
    }

    // Smooth chance over the plane: the values of a lattice of the given step, blended.
    private static float Noise(int x, int y, int step, int salt)
    {
        int gx = x / step;
        int gy = y / step;
        float tx = x % step / (float)step;
        float ty = y % step / (float)step;
        float top = float.Lerp(CellHash.Value(gx + salt, gy), CellHash.Value(gx + 1 + salt, gy), tx);
        float bottom = float.Lerp(CellHash.Value(gx + salt, gy + 1), CellHash.Value(gx + 1 + salt, gy + 1), tx);
        return float.Lerp(top, bottom, ty);
    }

    // The cells of a scene as they are laid, one thing over another.
    private sealed class Scene(int width, int height, int salt)
    {
        private readonly SeaInk[] _inks = new SeaInk[width * height];
        private readonly byte[] _alpha = new byte[width * height];
        private readonly bool[] _built = new bool[width * height];

        public int Width => width;

        public int Height => height;

        public void Bed(int x, int y, SeaInk ink, int alpha)
        {
            if (this.Holds(x, y))
            {
                _inks[(y * width) + x] = ink;
                _alpha[(y * width) + x] = (byte)Math.Clamp(alpha, 0, SeaSit.Alphas - 1);
            }
        }

        // Lays a cell of the bed over whatever stands there.
        public void Cover(int x, int y, SeaInk ink)
        {
            if (this.Holds(x, y) && _built[(y * width) + x])
            {
                _inks[(y * width) + x] = ink;
            }
        }

        public void Stand(ReadOnlySpan<SeaInk> cells, int cellsWide, int left, int top)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                int x = left + (i % cellsWide);
                int y = top + (i / cellsWide);
                if (cells[i] != SeaInk.None && this.Holds(x, y))
                {
                    _inks[(y * width) + x] = cells[i];
                    _alpha[(y * width) + x] = SeaSit.Alphas - 1;
                    _built[(y * width) + x] = true;
                }
            }
        }

        // The soft shade under and beside what stands.
        public void Shade()
        {
            for (int y = height - 1; y >= 0; y--)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width) + x;
                    if (_built[at])
                    {
                        continue;
                    }

                    int near = 0;
                    for (int up = 1; up <= 9 && near == 0; up++)
                    {
                        near = this.IsBuilt(x - (up / 2), y - up) ? up : 0;
                    }

                    if (near != 0 && CellHash.Value(x + salt, y) > (near - 4) * 0.17f)
                    {
                        _inks[at] = near <= 4 ? SeaInk.SiltShade : SeaInk.SiltDeep;
                        _alpha[at] = (byte)Math.Max(_alpha[at], near <= 4 ? 5 : 4);
                    }
                }
            }
        }

        // Gets the lowest built cell of a column, or -1.
        public int FootOf(int x)
        {
            for (int y = height - 1; y >= 0; y--)
            {
                if (this.IsBuilt(x, y))
                {
                    return y;
                }
            }

            return -1;
        }

        // Sand drifted against the foot of what stands, deeper here and shallower there.
        public void Bury(int above, int deep)
        {
            for (int x = 0; x < width; x++)
            {
                int foot = this.FootOf(x);
                if (foot < above)
                {
                    continue;
                }

                // Heaped in places and hardly there between them, so that it never runs along an edge like a band.
                float heap = Math.Max(0f, Noise(x, 3, 23, salt + 11) - 0.42f) * 1.9f;
                int high = (int)MathF.Round((heap * deep) + (Noise(x, 9, 5, salt + 17) * 3f) - 0.6f);
                for (int y = foot - high; y <= foot + 3; y++)
                {
                    float grain = CellHash.Value((x / 2) + salt, y);
                    if (!this.Holds(x, y) || (y <= foot - high + 1 && grain < 0.5f) || (y >= foot + 2 && grain < 0.55f))
                    {
                        continue;
                    }

                    int at = (y * width) + x;
                    _inks[at] = high > 4 && y <= foot - high + 2 ? SeaInk.SandLit : y <= foot && high > 1 ? SeaInk.Sand : SeaInk.Silt;
                    _alpha[at] = (byte)Math.Max(_alpha[at], y > foot ? 5 : 6);
                    _built[at] = false;
                }
            }
        }

        // Whether nothing stands within a few cells.
        public bool IsClear(int x, int y, int by) =>
            this.Holds(x, y) && _alpha[(y * width) + x] > 0 && !this.IsBuilt(x, y) && !this.IsBuilt(x - by, y) &&
            !this.IsBuilt(x + by, y) && !this.IsBuilt(x, y - by) && !this.IsBuilt(x, y + by);

        // Lays loose things, which go into the water with the bed they lie on.
        public void Strew(ReadOnlySpan<SeaInk> cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] != SeaInk.None)
                {
                    _inks[i] = cells[i];
                    _alpha[i] = (byte)Math.Min(SeaSit.Alphas - 1, _alpha[i] + 2);
                    _built[i] = true;
                }
            }
        }

        // Every cell learns how high it stands over the foot and how far out it lies.
        public SeaPicture Picture(int anchorX, int anchorY, int foot)
        {
            SeaSit[] sits = new SeaSit[_inks.Length];
            for (int i = 0; i < _inks.Length; i++)
            {
                if (_inks[i] == SeaInk.None)
                {
                    continue;
                }

                int x = i % width;
                int y = i / width;
                float grain = CellHash.Value((x / 4) + salt, y / 3) - 0.5f;
                float dx = (x - anchorX) / OutX;
                float dy = (y - anchorY) / OutY;
                int up = (int)MathF.Floor(((foot - y) / HeightStep) + (grain * 0.7f));
                int outward = (int)MathF.Floor(((MathF.Sqrt((dx * dx) + (dy * dy)) - 0.45f) * 3.5f) + grain);
                sits[i] = SeaSit.Of(_built[i], _alpha[i], _built[i] ? up : 0, outward);
            }

            return SeaPicture.Of(_inks, sits, width, anchorX, anchorY);
        }

        private bool Holds(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height;

        private bool IsBuilt(int x, int y) => this.Holds(x, y) && _built[(y * width) + x];
    }
}
