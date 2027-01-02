// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Abstractions.Session;

/// <summary>
/// Composite world session combining authentication (<see cref="IAuthenticationGateway"/>),
/// character roster management (<see cref="ICharacterRosterGateway"/>), read-only rendering state (<see cref="IWorldReadModel"/>),
/// gameplay command dispatching (<see cref="IGameplayController"/>), server-sent gameplay config
/// (<see cref="IGameConfigSource"/>), and server-synced mod assets (<see cref="IServerModAssetSource"/>).
/// Kept free of OpenGL/window dependencies.
/// </summary>
public interface IWorldSession :
    IAuthenticationGateway,
    ICharacterRosterGateway,
    IWorldReadModel,
    IGameplayController,
    IGameConfigSource,
    IServerModAssetSource,
    ILinkPing,
    IBagOpenings,
    IAsyncDisposable
{
    /// <summary>
    /// Stops the client's side of a paused local world, or lets it go on (ADR-199): a held session takes what the server
    /// still sends and keeps its link, and steps nothing.
    /// </summary>
    void HoldWorld(bool held);

    /// <summary>Says whether motion is reduced, so a figure changes places without a way between them.</summary>
    void SetStillFigures(bool still)
    {
    }
}
