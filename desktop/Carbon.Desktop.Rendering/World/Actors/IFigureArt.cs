// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The painter of figures built from the art in use; it changes when mods are reloaded.</summary>
/// <remarks>
/// No move was right: the holder of the painter also serves the frame's other features, so it stands in the composition.
/// </remarks>
internal interface IFigureArt
{
    WorldActorRenderer Actors { get; }
}
