// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;

namespace Carbon.App.Audio.Tracking;

/// <summary>How the hero stands and moves and what their hands do.</summary>
/// <param name="Position">Drawn position in world pixels.</param>
/// <param name="JumpHeight">Jump height (0 = grounded).</param>
/// <param name="Swim">Water state.</param>
/// <param name="Biome">Biome under the hero.</param>
/// <param name="Floor">Floor structure under the hero (<see cref="StructureKind.None"/> = ground).</param>
/// <param name="Action">The local action.</param>
/// <param name="Consumed">What the consumable in use sounds like.</param>
/// <param name="Effects">The replicated status visuals on the hero (ADR-067).</param>
/// <param name="Aboard">Whether the hero stands on a boat.</param>
/// <param name="Mount">The animal the hero rides, by its item; 0 on foot.</param>
/// <param name="InLava">Whether the hero stands in lava.</param>
public readonly record struct HeroStance(
    Vector2 Position,
    float JumpHeight,
    SwimState Swim,
    BiomeKind Biome,
    StructureKind Floor,
    ActionState Action,
    ConsumedSound Consumed,
    ActorVisualEffectMask Effects,
    bool Aboard = false,
    ushort Mount = 0,
    bool InLava = false);
