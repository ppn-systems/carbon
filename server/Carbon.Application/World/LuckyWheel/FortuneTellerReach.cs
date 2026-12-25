// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>Whether the NPC a player names offers the wheel and stands within reach. Called under the world lock.</summary>
internal sealed class FortuneTellerReach(WorldSimulation simulation, Dictionary<ulong, NpcActorProfile> actorsByNetworkId, NpcCatalog npcs)
{
    /// <summary>Returns <see cref="LuckyWheelError.None"/> when <paramref name="player"/> may spin at that NPC.</summary>
    public (OpStatus Status, LuckyWheelError Error) Check(Entity player, ulong npcNetworkId)
    {
        if (!actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile actor) ||
            actor.Kind != EntityKind.Npc ||
            (npcs.GetSpec(actor.ArchetypeId).Capabilities & NpcCapabilities.LuckyWheel) == 0)
        {
            return (OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        }

        if (!simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npc) || !simulation.Entities.HasTransform(npc))
        {
            return (OpStatus.NotFound, LuckyWheelError.OutOfRange);
        }

        Vector2 playerPosition = simulation.Entities.GetTransform(player).Position;
        Vector2 npcPosition = simulation.Entities.GetTransform(npc).Position;
        return Vector2.DistanceSquared(playerPosition, npcPosition) > EconomyService.VendorRangeSq
            ? (OpStatus.OutOfRange, LuckyWheelError.OutOfRange)
            : (OpStatus.Ok, LuckyWheelError.None);
    }
}
