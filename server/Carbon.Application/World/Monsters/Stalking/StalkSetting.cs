// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Creatures.Spawning.Config;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>What the step of the one that follows is told of its world.</summary>
internal readonly record struct StalkSetting(
    IGameplayEntropy Entropy,
    IWorldClock Clock,
    ChunkWorld2D World,
    StalkerConfig Config,
    float TileSize,
    int TickRate);
