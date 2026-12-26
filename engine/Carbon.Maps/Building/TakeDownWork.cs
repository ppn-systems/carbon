// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Building;

/// <summary>Work already done on taking pieces down, by anchor tile; it ends with the piece. Not thread-safe: call under the world lock.</summary>
internal sealed class TakeDownWork
{
    private readonly Dictionary<(int X, int Y), float> _done = new();

    /// <summary>Adds work on a piece and gets all of it so far.</summary>
    public float Add(int anchorX, int anchorY, float workPoints)
    {
        float done = _done.GetValueOrDefault((anchorX, anchorY)) + workPoints;
        _done[(anchorX, anchorY)] = done;
        return done;
    }

    public void Forget(int anchorX, int anchorY) => _ = _done.Remove((anchorX, anchorY));
}
