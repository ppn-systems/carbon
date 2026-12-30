// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>The vector art in use, which changes when mods are reloaded.</summary>
/// <remarks>
/// No move was right: the holder of the art also builds the figure painter from it, so it stands in the composition.
/// </remarks>
internal interface IArtInUse
{
    IVectorArtLibrary? Library { get; }
}
