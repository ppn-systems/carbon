// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Abstractions.Session;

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
    IAsyncDisposable;
