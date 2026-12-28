// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>Directional visibility filter for a vector shape.</summary>
public enum VectorFacingFilter : byte
{
    /// <summary>Visible from all headings.</summary>
    Any = 0,

    /// <summary>Visible only when facing camera (South / SW / SE).</summary>
    South = 1,

    /// <summary>Visible only when facing East/West profile.</summary>
    Side = 2,

    /// <summary>Visible only when facing North / NW / NE.</summary>
    North = 3,

    /// <summary>Visible whenever not facing North.</summary>
    NotNorth = 4,

    /// <summary>Visible from the front and from behind: what a profile draws in another way.</summary>
    NotSide = 5,
}
