// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>What a name plate says beyond the figure under it.</summary>
/// <param name="Quests">Who a quest sends the hero to.</param>
/// <param name="Npcs">What a villager does.</param>
/// <param name="Achievements">The titles players wear.</param>
/// <param name="Guilds">The guild tags players wear.</param>
internal readonly record struct PlateRoll(
    IQuestSession Quests, INpcCapabilityLookup Npcs, IAchievementSession Achievements, IGuildTagLookup Guilds);
