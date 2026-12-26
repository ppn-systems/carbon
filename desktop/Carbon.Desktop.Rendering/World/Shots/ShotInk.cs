// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>What a rectangle of a shot is painted with, in the order they are laid: a later ink covers an earlier one.</summary>
internal enum ShotInk : byte
{
    /// <summary>The red leading edge of a monster's shot, outside its outline.</summary>
    Edge,
    Outline,
    Rim,
    Middle,
    Core,
    Wood,
    Head,
    Bone,
    Pale,
}
