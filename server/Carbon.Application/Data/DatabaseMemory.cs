// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Data;

/// <summary>How much memory an opened <see cref="CarbonDatabase"/> takes for its tables. The data is the same either way.</summary>
public enum DatabaseMemory
{
    /// <summary>The engine's own page size: a dedicated server has the machine to itself.</summary>
    DedicatedServer,

    /// <summary>Small pages: a local world shares the machine with the game that shows it.</summary>
    LocalWorld,
}
