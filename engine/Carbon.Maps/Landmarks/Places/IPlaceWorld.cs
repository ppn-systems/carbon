// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>A generator whose world has lone places in the land (ADR-212).</summary>
public interface IPlaceWorld
{
    /// <summary>Gets the places, one entry per <see cref="PlaceKind"/> the world has.</summary>
    IReadOnlyList<PlaceSites> Places { get; }
}
