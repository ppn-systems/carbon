// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.StatusEffects;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Data.Registry;
using Carbon.Items.Definitions;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters.Stalking;

/// <summary>What the step of the one that follows acts on.</summary>
internal readonly record struct StalkServices(
    WorldSimulation Simulation,
    PlayerRegistry Players,
    CreatureSystems Creatures,
    MonsterCatalog Catalog,
    StatusEffectService Statuses,
    DefinitionRegistry<uint, ItemArchetype> Items);
