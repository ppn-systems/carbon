// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Scenes.Frame;

/// <summary>The three ways a menu screen is framed.</summary>
internal enum MenuShapeKind
{
    /// <summary>Controls on the backdrop, with no window behind them.</summary>
    Free,

    /// <summary>One window in the middle of the screen.</summary>
    Card,

    /// <summary>A header, a middle band and a footer across the whole window.</summary>
    Bands,
}
