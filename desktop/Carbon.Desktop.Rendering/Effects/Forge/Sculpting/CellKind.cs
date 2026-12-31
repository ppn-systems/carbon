// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

/// <summary>What a cell of an item's picture is.</summary>
internal enum CellKind : byte
{
    Empty = 0,
    Outline = 1,
    Body = 2,

    /// <summary>The ring outside the outline that carries the forge rim or the enchant aura.</summary>
    Rim = 3,
}
