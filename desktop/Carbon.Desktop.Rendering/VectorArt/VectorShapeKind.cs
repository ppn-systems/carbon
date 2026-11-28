// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt;

/// <summary>Geometric primitive kind inside a vector blueprint.</summary>
public enum VectorShapeKind : byte
{
    /// <summary>Shaded/outlined ellipse.</summary>
    Ellipse = 0,

    /// <summary>Shaded/outlined rectangle.</summary>
    Rect = 1,

    /// <summary>Rounded capsule stroke with end caps.</summary>
    Capsule = 2,

    /// <summary>Closed convex polygon.</summary>
    Polygon = 3,

    /// <summary>Anti-aliased line segment.</summary>
    Line = 4,

    /// <summary>Hollow vector ring.</summary>
    Ring = 5,
}
