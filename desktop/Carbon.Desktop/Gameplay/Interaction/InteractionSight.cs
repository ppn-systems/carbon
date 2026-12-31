// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>What the interact key reads besides the world around the hero: the bag, what may be built, who does what and the quests.</summary>
internal readonly record struct InteractionSight(
    IWorldInventoryView Inventory,
    IWorldConstructionView Construction,
    INpcCapabilityLookup Npcs,
    IQuestSession Quests);
