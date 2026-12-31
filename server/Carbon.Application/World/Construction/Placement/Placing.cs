// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Placement;

namespace Carbon.Application.World.Construction.Placement;

/// <summary>What the three ways to place share: reserved ground, creative mode and the builder's order.</summary>
internal sealed class Placing(
    ReservedGround reserved,
    CreativeBuilding creative,
    OrderPlacement orders,
    PlayerMaterialSource materials)
{
    /// <summary>
    /// Places for <paramref name="state"/>: at once in creative mode, else a blueprint that takes what the player carries
    /// and becomes their build job.
    /// </summary>
    public BuildMutationOutcome Place(
        PlayerState state,
        in BuildActor actor,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation,
        out bool heldBack,
        int batchPosition = 0)
    {
        heldBack = false;
        if (reserved.IsReserved(tileX, tileY, type, rotation))
        {
            return BuildMutationOutcome.Fail(BuildOutcomeCode.PermissionDenied);
        }

        if (state.IsCreative)
        {
            return creative.Place(actor, tileX, tileY, type, rotation);
        }

        materials.Bind(state, (tileX, tileY));
        return orders.Place(actor, state.Build, materials, tileX, tileY, type, rotation, batchPosition, out heldBack);
    }
}
