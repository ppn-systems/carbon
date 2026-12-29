// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// The composed pictures of the places in view, each made off the frame when its structure is first seen and kept. Used
/// by the render thread alone.
/// </summary>
internal sealed class SeaPictures
{
    // More than are ever near one player; past it all are made again as they are seen.
    private const int Kept = 24;

    private readonly Dictionary<(int X, int Y), Task<SeaPicture>> _made = [];

    /// <summary>Gets the wreck or temple anchored on the tile, or <see langword="null"/> while it is being made.</summary>
    public SeaPicture? Place(PlaceKind kind, int tileX, int tileY)
    {
        if (!_made.TryGetValue((tileX, tileY), out Task<SeaPicture>? making))
        {
            making = this.Keep(tileX, tileY, Task.Run(() => SeaSceneComposer.Place(kind, tileX, tileY)));
        }

        return making.IsCompleted ? making.Result : null;
    }

    /// <summary>Gets the chest on the tile, or <see langword="null"/> while it is being made.</summary>
    public SeaPicture? Chest(int tileX, int tileY)
    {
        if (!_made.TryGetValue((tileX, tileY), out Task<SeaPicture>? making))
        {
            making = this.Keep(tileX, tileY, Task.Run(() => SeaSceneComposer.Chest(tileX, tileY)));
        }

        return making.IsCompleted ? making.Result : null;
    }

    private Task<SeaPicture> Keep(int tileX, int tileY, Task<SeaPicture> making)
    {
        if (_made.Count >= Kept)
        {
            _made.Clear();
        }

        _made[(tileX, tileY)] = making;
        return making;
    }
}
