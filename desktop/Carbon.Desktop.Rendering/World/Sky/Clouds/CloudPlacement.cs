// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Sky.Clouds;

/// <summary>Where the banks of a layer stand: a pure function of the layer, the grid cell and how far it has moved.</summary>
internal static class CloudPlacement
{
    /// <summary>
    /// Returns whether grid cell (gridX, gridY) holds a bank, where its middle stands when the layer has moved by
    /// <paramref name="offset"/>, and which shape it has.
    /// </summary>
    public static bool TryPlace(in CloudLayer layer, int gridX, int gridY, Vector2 offset, out Vector2 middle, out int variant)
    {
        int key = unchecked((gridX * 4099) + (gridY * 131) + (layer.Depth * 17));
        variant = CellHash.Range(key, 211, 0, CloudBankShapes.Variants - 1);
        middle = new Vector2(
            (gridX * layer.Width) + (CellHash.Value(key, 212) * layer.Width * 0.6f),
            (gridY * layer.Height) + (CellHash.Value(key, 213) * layer.Height * 0.6f)) + offset;
        return CellHash.Range(key, 214, 0, 99) < layer.Chance;
    }

    /// <summary>Returns how far a layer has moved: with the camera in part, and with the wind.</summary>
    public static Vector2 Offset(in CloudLayer layer, Vector2 camera, float drift) =>
        (camera * layer.Parallax) + new Vector2(drift * layer.Speed, drift * layer.Speed * 0.22f);

    public static (int First, int Last) Grid(float min, float max, float offset, int step, float reach) =>
        ((int)MathF.Floor((min - reach - offset) / step) - 1, (int)MathF.Ceiling((max + reach - offset) / step));
}
