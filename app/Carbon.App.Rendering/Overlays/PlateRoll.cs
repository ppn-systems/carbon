// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;

namespace Carbon.App.Rendering.Overlays;

/// <summary>What a name plate says beyond the figure under it.</summary>
/// <param name="Quests">Who a quest sends the hero to.</param>
/// <param name="Npcs">What a villager does.</param>
/// <param name="Achievements">The titles players wear.</param>
/// <param name="Guilds">The guild tags players wear.</param>
internal readonly record struct PlateRoll(
    IQuestSession Quests, INpcCapabilityLookup Npcs, IAchievementSession Achievements, IGuildTagLookup Guilds);
