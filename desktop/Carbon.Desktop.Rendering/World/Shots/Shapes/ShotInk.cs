// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Shots.Shapes;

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

    /// <summary>The one lit pixel on the upper left of a head.</summary>
    Glint,
    Bone,
    Pale,

    /// <summary>The vanes of an arrow.</summary>
    Fletch,
}
