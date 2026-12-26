// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Economy.Loot;
using Carbon.Economy.Currency;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Loot;

/// <summary>
/// Drops things on the ground (audit SOLID-1): a harvest tops up a nearby stack of the same item before it spawns its own;
/// kill loot (item stacks and gold/diamond piles) carries a <see cref="LootClaim"/>: it never merges, only the killer may
/// take it while protected, and it lives the claim's lifetime (ADR-019). What is thrown is given the place it is thrown
/// from and the throw, and lies at the first when one could not step to the second. Called only from inside the world tick
/// lock.
/// </summary>
internal sealed class GroundLootService
{
    private const int MergeQueryBuffer = 32;

    // Whoever picks it up swims or walks: deep water is open to them, a cliff is not.
    private const uint SwimmerOnTheGround = uint.MaxValue & ~TerrainMask.DeepWater;

    private readonly WorldSimulation _simulation;
    private readonly WorldTables _tables;
    private readonly NetworkIds _ids;
    private readonly IWorldClock _clock;
    private readonly GroundLootBook _book;
    private readonly GroundLootWalkover _walkover;
    private readonly ChunkWorld2D _ground;
    private readonly List<LocatedDrop> _near = new(MergeQueryBuffer);

    /// <summary>Initializes a new instance of the <see cref="GroundLootService"/> class.</summary>
    /// <param name="simulation">The world simulation that owns the loot entities.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="ids">The network ids of the world.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="book">What lies on the ground.</param>
    /// <param name="walkover">Told of thrown stacks.</param>
    /// <param name="ground">The ground that loot is thrown over.</param>
    public GroundLootService(
        WorldSimulation simulation,
        WorldTables tables,
        NetworkIds ids,
        IWorldClock clock,
        GroundLootBook book,
        GroundLootWalkover walkover,
        ChunkWorld2D ground)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _walkover = walkover ?? throw new ArgumentNullException(nameof(walkover));
        _ground = ground ?? throw new ArgumentNullException(nameof(ground));
    }

    /// <summary>
    /// Drops <paramref name="item"/> at <paramref name="worldPos"/>, topping up a nearby stack of the same stackable item
    /// first and spawning a new loot entity for whatever does not fit. <paramref name="fromProp"/> marks what a prop dropped.
    /// </summary>
    public void Spawn(Vector2 worldPos, in ItemSlot item, bool fromProp = false)
    {
        if (item.IsEmpty)
        {
            return;
        }

        int maxStack = _tables.ItemRules.GetMaxStackSize(item.ItemId);
        if (maxStack > 1 && item.IsStackable)
        {
            _book.Near(worldPos, GroundDrop.MergeRadius, MergeQueryBuffer, _near);
            for (int i = 0; i < _near.Count; i++)
            {
                if (this.TryMergeIntoStack(_near[i], in item, fromProp, worldPos, maxStack))
                {
                    return;
                }
            }
        }

        this.SpawnNewEntity(worldPos, in item, fromProp);
    }

    /// <summary>
    /// Drops a stack a player threw <paramref name="toss"/> out of its bag from <paramref name="from"/> under
    /// <paramref name="claim"/>, the same rules as kill loot (ADR-019): its own entity (never merged), only the dropper may
    /// take it while protected, and it lives the claim's lifetime. The dropper's own auto-collect also ignores it until the
    /// dropper walks away.
    /// </summary>
    public void SpawnDropped(Vector2 from, Vector2 toss, in ItemSlot item, in LootClaim claim)
    {
        if (item.IsEmpty)
        {
            return;
        }

        ulong netId = this.SpawnEntity(this.Lands(from, toss), in item, in claim, 0, 0L);
        Guid dropperCharacterId = claim.OwnerCharacterId;
        _ = _book.TryGet(netId, out GroundDrop drop);
        _book.Set(netId, drop with { DroppedBy = dropperCharacterId });
        if (dropperCharacterId != Guid.Empty)
        {
            _walkover.Watch(netId);
        }
    }

    /// <summary><see cref="SpawnClaimed"/> for a stack thrown <paramref name="toss"/> from <paramref name="from"/>.</summary>
    public void SpawnThrown(Vector2 from, Vector2 toss, in ItemSlot item, in LootClaim claim) =>
        this.SpawnClaimed(this.Lands(from, toss), in item, in claim);

    /// <summary>
    /// Drops a kill's item stack at <paramref name="worldPos"/> as its own entity (never merged), reserved for the claim's
    /// owner while protected and living the claim's lifetime.
    /// </summary>
    public void SpawnClaimed(Vector2 worldPos, in ItemSlot item, in LootClaim claim)
    {
        if (!item.IsEmpty)
        {
            _ = this.SpawnEntity(worldPos, in item, in claim, 0, 0L);
        }
    }

    /// <summary>
    /// Drops a reward that did not fit its owner's bag: theirs alone for the whole life of the stack (<see cref="LootClaim.ForReward"/>).
    /// </summary>
    public void SpawnReward(Vector2 worldPos, in ItemSlot item, Guid ownerCharacterId, ulong ownerNetworkId)
    {
        LootClaim claim = LootClaim.ForReward(
            _tables.GroundLoot, ownerCharacterId, ownerNetworkId, _clock.CurrentTick, (ushort)_simulation.Clock.TickRate);
        this.SpawnClaimed(worldPos, in item, in claim);
    }

    /// <summary>
    /// Drops a pile of <paramref name="amount"/> gold or diamonds thrown <paramref name="toss"/> from
    /// <paramref name="from"/> under <paramref name="claim"/>; picking it up credits the wallet with
    /// <paramref name="creditReason"/>.
    /// </summary>
    public void SpawnCurrency(
        Vector2 from, Vector2 toss, CurrencyKind currency, long amount, in LootClaim claim, CurrencyReason creditReason = CurrencyReason.MonsterLoot)
    {
        if (amount > 0L && currency != 0)
        {
            _ = this.SpawnEntity(this.Lands(from, toss), ItemSlot.Empty, in claim, currency, amount, creditReason);
        }
    }

    // Never where one could not step: in rock, behind a wall or a closed corner, below a cliff. The grid judges one step
    // only, so what would fly past the next tile does not leave the place it was thrown from.
    private Vector2 Lands(Vector2 from, Vector2 toss)
    {
        Vector2 thrown = from + toss;
        bool isNextTile = Math.Abs(this.TileAt(thrown.X) - this.TileAt(from.X)) <= 1 && Math.Abs(this.TileAt(thrown.Y) - this.TileAt(from.Y)) <= 1;
        return isNextTile && _ground.NavGrid.CanStep(from, thrown, SwimmerOnTheGround) ? thrown : from;
    }

    private int TileAt(float coordinate) => (int)MathF.Floor(coordinate / _ground.TileSize);

    private bool TryMergeIntoStack(in LocatedDrop existing, in ItemSlot item, bool fromProp, Vector2 worldPos, int maxStack)
    {
        if (!existing.Drop.TryTakeIn(in item, fromProp, existing.DistanceSq(worldPos), maxStack, out GroundDrop merged, out int leftOver))
        {
            return false;
        }

        _book.Restock(existing.NetworkId, existing.Entity, in merged, this.UnclaimedLifetimeTicks());
        if (leftOver > 0)
        {
            ItemSlot overflow = item with { Quantity = leftOver };
            this.SpawnNewEntity(worldPos, in overflow, merged.IsFromProp);
        }

        return true;
    }

    private void SpawnNewEntity(Vector2 worldPos, in ItemSlot item, bool fromProp)
    {
        ulong netId = this.SpawnEntity(worldPos, in item, LootClaim.ForAnyone(this.UnclaimedLifetimeTicks()), 0, 0L);
        _ = _book.TryGet(netId, out GroundDrop drop);
        _book.Set(netId, drop with { IsFromProp = fromProp });
    }

    /// <summary>
    /// Lifetime of an unclaimed stack (harvest drops, top-ups): <c>economy.json → groundLoot.killLootLifetimeSeconds</c> at
    /// the world's tick rate, or the default of <see cref="WorldTables.GroundLoot"/> when no economy is loaded (audit MAGIC-1).
    /// </summary>
    private ulong UnclaimedLifetimeTicks() => _tables.GroundLoot.LifetimeTicks(_simulation.Clock.TickRate);

    private ulong SpawnEntity(Vector2 worldPos, in ItemSlot item, in LootClaim claim, CurrencyKind currency, long amount, CurrencyReason creditReason = CurrencyReason.MonsterLoot)
    {
        ulong netId = _ids.Next();
        ulong now = _clock.CurrentTick;
        Entity lootEntity = _simulation.SpawnNetworkEntity(netId, worldPos, GroundLootBook.ColliderRadius);
        _simulation.Entities.SetCollider(lootEntity, new Collider2D(ColliderKind.Circle, GroundLootBook.ColliderRadius, IsTrigger: true, WorldLayers.Loot, 0U));
        _simulation.Entities.SetComponent(lootEntity, new LootDropComponent(now + claim.LifetimeTicks));
        _book.Set(netId, new GroundDrop(item, now, claim.OwnerCharacterId, claim.OwnerNetworkId, claim.ProtectedUntilTick, claim.LifetimeTicks, currency, amount, creditReason) { IsKillLoot = claim.IsKillLoot });
        return netId;
    }
}
