// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>The vector art in use, which changes when mods are reloaded.</summary>
internal interface IArtInUse
{
    IVectorArtLibrary? Library { get; }
}
