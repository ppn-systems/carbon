// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Fishing.Painters;

/// <summary>
/// The room a standing hero takes on the screen about the point they are drawn at, which what a cast draws keeps clear of.
/// </summary>
internal static class FisherFigure
{
    /// <summary>How far above that point the head, and what is worn on it, reaches at most.</summary>
    public const float HeadTop = 38f;

    /// <summary>How far above that point the chin is.</summary>
    public const float Chin = 20f;

    /// <summary>Half the width of the head, which the body under it does not pass.</summary>
    public const float HalfWidth = 14f;

    /// <summary>How far under that point the feet reach.</summary>
    public const float Below = 7f;
}
