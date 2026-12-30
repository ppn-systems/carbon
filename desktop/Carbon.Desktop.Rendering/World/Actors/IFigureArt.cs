// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>The painter of figures built from the art in use; it changes when mods are reloaded.</summary>
internal interface IFigureArt
{
    WorldActorRenderer Actors { get; }
}
