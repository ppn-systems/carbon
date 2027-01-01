// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Loot;
using Carbon.App.Rendering.World.Structures.Lighting;
using Carbon.App.VectorArt;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>The vector art in use and the painter of figures built from it; both change when mods are reloaded.</summary>
internal sealed class LoadedArt : IArtInUse, IFigureArt
{
    private readonly LootDropTracker _loot;

    public LoadedArt(IVectorArtLibrary? library, LootDropTracker loot)
    {
        _loot = loot;
        this.Use(library);
    }

    public IVectorArtLibrary? Library { get; private set; }

    public WorldActorRenderer Actors { get; private set; } = null!;

    /// <summary>Gets the preparations staged in the frame being drawn.</summary>
    public JourneyStage Journeys { get; } = new();

    /// <summary>Takes new art; what the actors were doing is forgotten with the old.</summary>
    public void Use(IVectorArtLibrary? library)
    {
        this.Library = library;
        this.Actors = new WorldActorRenderer(library, _loot);
    }
}
