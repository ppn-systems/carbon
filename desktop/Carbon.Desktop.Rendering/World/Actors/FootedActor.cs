// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>A replicated entity with where it stands, both held by reference for the length of one draw.</summary>
internal readonly ref struct FootedActor
{
    /// <summary>Initializes a new instance of the <see cref="FootedActor"/> struct.</summary>
    /// <param name="remote">The entity.</param>
    /// <param name="footing">Where it stands.</param>
    public FootedActor(in RemoteEntityView remote, in ActorFooting footing)
    {
        this.Remote = ref remote;
        this.Footing = ref footing;
    }

    /// <summary>The entity.</summary>
    public readonly ref readonly RemoteEntityView Remote;

    /// <summary>Where it stands.</summary>
    public readonly ref readonly ActorFooting Footing;
}
