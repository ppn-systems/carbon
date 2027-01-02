// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Gear;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Props;

/// <summary>The harvest key's swing of the held tool at the prop on a tile. Call under the world lock.</summary>
internal sealed class HarvestSwing(TileReach reach, HarvestHand hand, ChunkWorld2D chunkWorld, PropBlow blow, PropChangeNotice notice)
{
    /// <summary>Swings at the prop on the tile; of two reasons to refuse, the earlier one below answers.</summary>
    /// <returns>
    /// <see cref="OpStatus.Forbidden"/> when not alive in the world; <see cref="OpStatus.OutOfRange"/> beyond reach or
    /// sight; what <see cref="HarvestHand.MaySwing"/> says; <see cref="OpStatus.NotFound"/> without a standing prop;
    /// <see cref="OpStatus.Forbidden"/> for one that cannot be destroyed; <see cref="OpStatus.RateLimited"/> without the
    /// stamina; <see cref="OpStatus.Forbidden"/> when the prop resisted; else <see cref="OpStatus.Ok"/> with the revision.
    /// </returns>
    public WorldMutationOutcome Swing(ulong connectionId, int tileX, int tileY)
    {
        // The "harvest nearby" key deliberately reaches the interact range (the client searches +/-2 tiles).
        // Audit SA-8: that reach is 4 tiles, so it must not reach through a wall. A tool swing on the tick path needs
        // no such check: its 52 px reach cannot span a solid tile and the player's body.
        if (!reach.TryResolveAlivePlayer(connectionId, tileX, tileY, out PlayerState? state, out WorldMutationOutcome failure))
        {
            return failure;
        }

        OpStatus free = hand.MaySwing(state);
        if (free != OpStatus.Ok)
        {
            return new WorldMutationOutcome(free, 0);
        }

        // What is behind a standing cracked wall answers as an empty tile does, whoever asks (ADR-228 D11).
        if (HiddenChambers.Hides(chunkWorld, tileX, tileY) ||
            !chunkWorld.Props.TryGetPropAt(tileX, tileY, out MapProp existing) ||
            existing.Type == MapPropKind.None ||
            existing.Destructibility.IsDestroyed)
        {
            return new WorldMutationOutcome(OpStatus.NotFound, 0);
        }

        if (!existing.Destructibility.IsDestructible)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        ItemSlot held = HandSlot.Read(state);
        if (!hand.TryPayForSwing(state, in held))
        {
            return new WorldMutationOutcome(OpStatus.RateLimited, 0);
        }

        PropStrikeOutcome strike = blow.Deal(state, tileX, tileY, in existing, in held);
        if (strike.Damaged)
        {
            return new WorldMutationOutcome(OpStatus.Ok, strike.Revision);
        }

        // The key tells a prop that resisted as it stands.
        notice.Tell(tileX, tileY, strike.Prop.Destructibility.CurrentDurability, isDestroyed: false, strike.Prop.GrowthStage);
        return new WorldMutationOutcome(OpStatus.Forbidden, 0);
    }
}
