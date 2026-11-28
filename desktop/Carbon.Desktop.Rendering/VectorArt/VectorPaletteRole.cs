// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt;

/// <summary>Semantic palette slot role allowing modular skin/hair/eye color substitution without color matching hacks.</summary>
public enum VectorPaletteRole : byte
{
    /// <summary>Static blueprint color.</summary>
    None = 0,

    /// <summary>Primary skin tone surface.</summary>
    Skin = 1,

    /// <summary>Shaded skin tone surface.</summary>
    SkinShadow = 2,

    /// <summary>Hair pigment surface.</summary>
    Hair = 3,

    /// <summary>Eye iris pigment.</summary>
    Eye = 4,
}
