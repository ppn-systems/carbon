// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>Where a square of an arrival lies in the order of drawing.</summary>
public enum ArrivalLayer : byte
{
    /// <summary>Flat on the ground, under everything that stands.</summary>
    Ground = 0,

    /// <summary>Behind its figure.</summary>
    Behind = 1,

    /// <summary>In front of its figure.</summary>
    Front = 2,
}
