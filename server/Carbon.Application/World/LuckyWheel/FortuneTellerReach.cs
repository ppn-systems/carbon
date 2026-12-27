// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>Whether the NPC a player names offers the wheel and stands within reach. Called under the world lock.</summary>
internal sealed class FortuneTellerReach(NpcReach people)
{
    /// <summary>Returns <see cref="LuckyWheelError.None"/> when <paramref name="player"/> may spin at that NPC.</summary>
    public (OpStatus Status, LuckyWheelError Error) Check(Entity player, ulong npcNetworkId)
    {
        if (!people.TryGetPerson(npcNetworkId, NpcCapabilities.LuckyWheel, out _))
        {
            return (OpStatus.Invalid, LuckyWheelError.InvalidRequest);
        }

        if (!people.TryGetBody(npcNetworkId, out Entity npc))
        {
            return (OpStatus.NotFound, LuckyWheelError.OutOfRange);
        }

        return people.IsBeside(player, npc)
            ? (OpStatus.Ok, LuckyWheelError.None)
            : (OpStatus.OutOfRange, LuckyWheelError.OutOfRange);
    }
}
