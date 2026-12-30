// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Menu.Browsing.Worlds;

/// <summary>What submitting the world form leads to.</summary>
internal enum WorldSubmit
{
    /// <summary>The world could not be written; the form stays.</summary>
    Refused,

    /// <summary>The edited world was saved.</summary>
    Saved,

    /// <summary>A new world was made; it opens.</summary>
    Created,
}
