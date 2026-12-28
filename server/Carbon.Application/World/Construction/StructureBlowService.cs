// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using Carbon.Application.World.Outposts;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Construction;

/// <summary>
/// A player's swing at a structure (ADR-136 D2): how hard the held tool hits it, and the answer to a refused blow. The
/// right is judged where the damage is done. Reach and line of sight are the caller's. Called only under the world lock.
/// </summary>
internal sealed class StructureBlowService(
    BuildActors actors,
    StructureStrikes strikes,
    BuildingGrid buildings,
    WorldTables tables,
    OutboundTickBuffer outbound,
    OutpostBanners? banners)
{
    private const float CreativeDamage = 999999f;

    public void Strike(PlayerState state, int tileX, int tileY, in StructureTile target, in ItemSlot heldSlot)
    {
        if (!actors.TryCreate(state.Entity, state.SourceCharacter.Id, state.Inventory.Slots, out BuildActor actor, state.IsCreative))
        {
            return;
        }

        float damage = state.IsCreative ? CreativeDamage : this.DamageOf(state, in target, in heldSlot);
        // ADR-205 D5: a war banner belongs to the world, so only its own rule lets a blow through.
        if (target.Type == StructureKind.WarBanner && banners is not null)
        {
            if (!banners.Strike(strikes, state, tileX, tileY, damage))
            {
                this.QueueUnchanged(state.Session.ConnectionId, tileX, tileY);
            }

            return;
        }

        if (strikes.ByPlayer(actor, tileX, tileY, damage, dropRefund: !state.IsCreative) != BuildOutcomeCode.Ok)
        {
            this.QueueUnchanged(state.Session.ConnectionId, tileX, tileY);
        }
    }

    // Zero when the tool is too weak to mark the piece.
    private float DamageOf(PlayerState state, in StructureTile target, in ItemSlot heldSlot)
    {
        float damage = SkillMasteryPolicy.EvaluateStructureDamage(
            tables.ItemRules,
            in heldSlot,
            state.Progression,
            target.Material == StructureMaterial.Wood,
            out byte toolTier);
        return toolTier >= target.Destructibility.HarvestTier ? damage : 0f;
    }

    // A refused blow answers as a prop that resists does, to the striker alone: the piece's state is as it was.
    private void QueueUnchanged(ulong connectionId, int tileX, int tileY)
    {
        (int offset, int count) = outbound.Pending.AddRecipient(connectionId);
        outbound.Pending.StructureChanges.Add(OutboundStructureChange.Of(buildings, offset, count, tileX, tileY));
    }
}
