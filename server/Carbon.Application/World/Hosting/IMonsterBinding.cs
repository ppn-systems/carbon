// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Hosting;

/// <summary>Makes monsters just spawned into the simulation known to the world. Call under the world lock.</summary>
internal interface IMonsterBinding
{
    void BindSpawnedMonsters();
}
