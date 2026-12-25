// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Hosting;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities;
using Carbon.Economy.Loot;
using Carbon.Economy.Currency;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Loot;

/// <summary>
/// Owns ground loot on the authoritative server: spawning (merging into nearby stacks of the same item), finding
/// stacks a player walks over, updating or removing a stack after a pickup, and forgetting stacks whose entity died
/// (audit SOLID-1, first extraction from <see cref="AuthoritativeWorld"/>). Kill loot (item stacks and gold/diamond piles)
/// carries a <see cref="LootClaim"/>: it never merges, only the killer may take it while protected, and it lives the
/// claim's lifetime (ADR-019). Called only from inside the world tick lock.
/// </summary>
internal sealed class GroundLootService
{
    private readonly WorldSimulation _simulation;
    private readonly WorldTables _tables;
    private readonly NetworkIds _ids;
    private readonly IWorldClock _clock;
    private readonly Action<ulong> _onStackChanged;
    private readonly Func<Guid, ulong> _ownerNetworkId;
    private readonly Dictionary<ulong, GroundDrop> _byNetworkId = new();
    private readonly List<ulong> _scratch = new(32);
    private readonly List<ulong> _unrearmedNetIds = new(16);

    /// <summary>Initializes a new instance of the <see cref="GroundLootService"/> class.</summary>
    /// <param name="simulation">The world simulation that owns the loot entities.</param>
    /// <param name="tables">The tables as they are when read.</param>
    /// <param name="ids">The network ids of the world.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="onStackChanged">Called when an existing stack's contents change, so observers can be refreshed.</param>
    /// <param name="ownerNetworkId">
    /// Current player network id of an online character (0 when offline), so a reconnected owner is replicated under its
    /// new id. Defaults to "offline", which replicates the id recorded at the kill.
    /// </param>
    public GroundLootService(
        WorldSimulation simulation,
        WorldTables tables,
        NetworkIds ids,
        IWorldClock clock,
        Action<ulong> onStackChanged,
        Func<Guid, ulong>? ownerNetworkId = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _onStackChanged = onStackChanged ?? throw new ArgumentNullException(nameof(onStackChanged));
        _ownerNetworkId = ownerNetworkId ?? (static _ => 0UL);
    }

    /// <summary>Gets the number of tracked ground stacks.</summary>
    public int Count => _byNetworkId.Count;

    /// <summary>Gets the tracked stacks, for tests.</summary>
    public IEnumerable<GroundDrop> Entries => _byNetworkId.Values;

    /// <summary>Gets the tracked stack for <paramref name="networkId"/>.</summary>
    public bool TryGet(ulong networkId, out GroundDrop entry) => _byNetworkId.TryGetValue(networkId, out entry);

    /// <summary>Gets whether any live ground loot stack currently rests on the given world tile.</summary>
    public bool HasLootAtTile(int tileX, int tileY, float tileSize)
    {
        if (_byNetworkId.Count == 0)
        {
            return false;
        }

        float invTile = 1f / tileSize;
        Vector2 tileCenter = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.Overlaps.Circle(tileCenter, tileSize * 0.75f, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
        if (overlapCount < nearby.Length)
        {
            for (int i = 0; i < overlapCount; i++)
            {
                Vector2 pos = _simulation.Entities.GetTransform(nearby[i]).Position;
                if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, GroundDrop> kvp in _byNetworkId)
        {
            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity ent) ||
                !_simulation.Entities.IsAlive(ent) ||
                !_simulation.Entities.HasTransform(ent))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(ent).Position;
            if ((int)MathF.Floor(pos.X * invTile) == tileX && (int)MathF.Floor(pos.Y * invTile) == tileY)
            {
                return true;
            }
        }

        return false;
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
        if (maxStack > 1 && item.IsStackable && _byNetworkId.Count > 0)
        {
            Span<Entity> nearby = stackalloc Entity[32];
            _simulation.Overlaps.Circle(worldPos, GroundDrop.MergeRadius, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
            if (overlapCount < nearby.Length)
            {
                for (int i = 0; i < overlapCount; i++)
                {
                    Entity existingEnt = nearby[i];
                    if (!_simulation.TryGetNetworkIdentity(existingEnt, out NetworkIdentity netIdentity) ||
                        !_byNetworkId.TryGetValue(netIdentity.NetworkId, out GroundDrop existing))
                    {
                        continue;
                    }

                    if (this.TryMergeIntoStack(existingEnt, netIdentity.NetworkId, in existing, in item, fromProp, worldPos, maxStack))
                    {
                        return;
                    }
                }
            }
            else
            {
                foreach (KeyValuePair<ulong, GroundDrop> kvp in _byNetworkId)
                {
                    if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity existingEnt) ||
                        !_simulation.Entities.IsAlive(existingEnt) ||
                        !_simulation.Entities.HasTransform(existingEnt))
                    {
                        continue;
                    }

                    if (this.TryMergeIntoStack(existingEnt, kvp.Key, kvp.Value, in item, fromProp, worldPos, maxStack))
                    {
                        return;
                    }
                }
            }
        }

        this.SpawnNewEntity(worldPos, in item, fromProp);
    }

    /// <summary>
    /// Drops a stack a player threw out of its bag at <paramref name="worldPos"/> under <paramref name="claim"/>, the same
    /// rules as kill loot (ADR-019): its own entity (never merged), only the dropper may take it while protected, and it
    /// lives the claim's lifetime. The dropper's own auto-collect also ignores it until the dropper walks away.
    /// </summary>
    public void SpawnDropped(Vector2 worldPos, in ItemSlot item, in LootClaim claim)
    {
        if (item.IsEmpty)
        {
            return;
        }

        ulong netId = this.SpawnEntity(worldPos, in item, in claim, 0, 0L);
        Guid dropperCharacterId = claim.OwnerCharacterId;
        _byNetworkId[netId] = _byNetworkId[netId] with { DroppedBy = dropperCharacterId };
        if (dropperCharacterId != Guid.Empty)
        {
            _unrearmedNetIds.Add(netId);
        }
    }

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
    /// Drops a pile of <paramref name="amount"/> gold or diamonds at <paramref name="worldPos"/> under <paramref name="claim"/>;
    /// picking it up credits the wallet with <paramref name="creditReason"/>.
    /// </summary>
    public void SpawnCurrency(Vector2 worldPos, CurrencyKind currency, long amount, in LootClaim claim, CurrencyReason creditReason = CurrencyReason.MonsterLoot)
    {
        if (amount > 0L && currency != 0)
        {
            _ = this.SpawnEntity(worldPos, ItemSlot.Empty, in claim, currency, amount, creditReason);
        }
    }

    /// <summary>
    /// Builds the replicated identity of ground stack <paramref name="networkId"/>: item or currency, quantity, and the owner
    /// with the protection left (in milliseconds at <paramref name="tickRate"/> Hz).
    /// </summary>
    public bool TryGetSpawnIdentity(ulong networkId, ushort tickRate, out SpawnIdentity identity)
    {
        if (!_byNetworkId.TryGetValue(networkId, out GroundDrop entry))
        {
            identity = default;
            return false;
        }

        ulong now = _clock.CurrentTick;
        bool isProtected = entry.IsProtectedAt(now);
        ItemSlot item = entry.Item;
        identity = SpawnIdentity.Unknown with
        {
            Kind = EntityKind.LootDrop,
            Name = entry.Currency switch
            {
                CurrencyKind.Gold => "Gold",
                CurrencyKind.Diamond => "Diamonds",
                _ => _tables.ItemRules.GetDisplayName(item.ItemId),
            },
            Archetype = entry.IsCurrency ? (ushort)0 : (ushort)item.ItemId,
            LootCount = entry.IsCurrency ? (int)Math.Min(int.MaxValue, entry.CurrencyAmount) : item.Quantity,
            WeaponUpgrade = entry.IsCurrency ? (byte)0 : ItemEnhancementPolicy.GetUpgradeLevel(in item),
            WeaponEnchantLines = entry.IsCurrency ? (byte)0 : _tables.ItemRules.Enchantments.GetGlow(item.Enchantments).Pack(),
            LootCurrency = (LootCurrency)entry.Currency,
            LootOwnerNetworkId = isProtected ? this.ResolveOwnerNetworkId(in entry) : 0UL,
            LootProtectionMs = entry.ProtectionMillisecondsAt(now, tickRate),
        };
        return true;
    }

    /// <summary>
    /// Adds to <paramref name="output"/> the stacks within auto-collect range of <paramref name="position"/> that are past
    /// their drop grace period. Stacks <paramref name="collector"/> threw away are skipped until it has walked beyond
    /// <see cref="GroundDrop.DropperRearmRadius"/> of them once, so a dropped item is not sucked straight back into the bag.
    /// </summary>
    public void CollectAutoPickupCandidates(Vector2 position, Guid collector, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (_byNetworkId.Count == 0)
        {
            _unrearmedNetIds.Clear();
            return;
        }

        for (int i = _unrearmedNetIds.Count - 1; i >= 0; i--)
        {
            ulong key = _unrearmedNetIds[i];
            if (!_byNetworkId.TryGetValue(key, out GroundDrop droppedEntry) ||
                droppedEntry.DropperRearmed ||
                !_simulation.TryGetEntityByNetworkId(key, out Entity droppedEnt) ||
                !_simulation.Entities.IsAlive(droppedEnt) ||
                !_simulation.Entities.HasTransform(droppedEnt))
            {
                int last = _unrearmedNetIds.Count - 1;
                _unrearmedNetIds[i] = _unrearmedNetIds[last];
                _unrearmedNetIds.RemoveAt(last);
                continue;
            }

            if (droppedEntry.TryRearm(collector, this.DistanceSq(position, droppedEnt), out GroundDrop rearmed))
            {
                _byNetworkId[key] = rearmed;
                int last = _unrearmedNetIds.Count - 1;
                _unrearmedNetIds[i] = _unrearmedNetIds[last];
                _unrearmedNetIds.RemoveAt(last);
            }
        }

        ulong now = _clock.CurrentTick;
        Span<Entity> nearby = stackalloc Entity[64];
        _simulation.Overlaps.Circle(position, GroundDrop.AutoCollectRadius, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
        if (overlapCount < nearby.Length)
        {
            for (int i = 0; i < overlapCount; i++)
            {
                Entity lootEnt = nearby[i];
                if (_simulation.TryGetNetworkIdentity(lootEnt, out NetworkIdentity netId) &&
                    _byNetworkId.TryGetValue(netId.NetworkId, out GroundDrop entry) &&
                    entry.IsCollectedByWalking(collector, now, this.DistanceSq(position, lootEnt)))
                {
                    output.Add(netId.NetworkId);
                }
            }

            return;
        }

        foreach (KeyValuePair<ulong, GroundDrop> kv in _byNetworkId)
        {
            if (_simulation.TryGetEntityByNetworkId(kv.Key, out Entity lootEnt) &&
                _simulation.Entities.IsAlive(lootEnt) &&
                _simulation.Entities.HasTransform(lootEnt) &&
                kv.Value.IsCollectedByWalking(collector, now, this.DistanceSq(position, lootEnt)))
            {
                output.Add(kv.Key);
            }
        }
    }

    /// <summary>Lists the kill loot within <paramref name="radius"/> still reserved for <paramref name="owner"/> (a fetching pet, ADR-104 D4).</summary>
    public void CollectOwnedWithin(Guid owner, Vector2 center, float radius, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        output.Clear();
        if (_byNetworkId.Count == 0)
        {
            return;
        }

        ulong now = _clock.CurrentTick;
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.Overlaps.Circle(center, radius, nearby, out int count, WorldLayers.Loot, includeTriggers: true);
        for (int i = 0; i < count; i++)
        {
            if (_simulation.TryGetNetworkIdentity(nearby[i], out NetworkIdentity identity) &&
                _byNetworkId.TryGetValue(identity.NetworkId, out GroundDrop entry) &&
                entry.IsFetchableBy(owner, now))
            {
                output.Add(identity.NetworkId);
            }
        }
    }

    private bool TryMergeIntoStack(
        Entity existingEnt,
        ulong existingNetId,
        in GroundDrop existing,
        in ItemSlot item,
        bool fromProp,
        Vector2 worldPos,
        int maxStack)
    {
        float distanceSq = Vector2.DistanceSquared(_simulation.Entities.GetTransform(existingEnt).Position, worldPos);
        if (!existing.TryTakeIn(in item, fromProp, distanceSq, maxStack, out GroundDrop merged, out int leftOver))
        {
            return false;
        }

        _byNetworkId[existingNetId] = merged;
        _simulation.Entities.SetComponent(existingEnt, new LootDropComponent(merged.Item, 0, _clock.CurrentTick + this.UnclaimedLifetimeTicks()));
        _onStackChanged(existingNetId);

        if (leftOver > 0)
        {
            ItemSlot overflow = item with { Quantity = leftOver };
            this.SpawnNewEntity(worldPos, in overflow, merged.IsFromProp);
        }

        return true;
    }

    private float DistanceSq(Vector2 from, Entity loot) => Vector2.DistanceSquared(from, _simulation.Entities.GetTransform(loot).Position);

    /// <summary>
    /// Records that a pickup left <paramref name="remainder"/> units of the stack: removes and despawns it at zero,
    /// otherwise shrinks it, renews its lifetime and refreshes observers.
    /// </summary>
    public void ApplyPickup(ulong networkId, Entity lootEntity, in GroundDrop entry, int remainder)
    {
        if (remainder <= 0)
        {
            _ = _byNetworkId.Remove(networkId);
            _simulation.DespawnEntity(lootEntity);
            return;
        }

        ItemSlot left = entry.Item with { Quantity = remainder };
        _byNetworkId[networkId] = entry with { Item = left };
        _simulation.Entities.SetComponent(lootEntity, new LootDropComponent(left, 0, _clock.CurrentTick + entry.LifetimeTicks));
        _onStackChanged(networkId);
    }

    /// <summary>Forgets <paramref name="networkId"/> (its entity was despawned).</summary>
    public void Forget(ulong networkId) => _ = _byNetworkId.Remove(networkId);

    /// <summary>Forgets every stack whose entity is no longer alive (for example, expired by the loot system).</summary>
    public void ForgetDeadStacks()
    {
        if (_byNetworkId.Count == 0)
        {
            return;
        }

        _scratch.Clear();
        foreach (KeyValuePair<ulong, GroundDrop> kv in _byNetworkId)
        {
            if (!_simulation.TryGetEntityByNetworkId(kv.Key, out Entity ent) || !_simulation.Entities.IsAlive(ent))
            {
                _scratch.Add(kv.Key);
            }
        }

        for (int i = 0; i < _scratch.Count; i++)
        {
            _ = _byNetworkId.Remove(_scratch[i]);
        }
    }

    private void SpawnNewEntity(Vector2 worldPos, in ItemSlot item, bool fromProp)
    {
        ulong netId = this.SpawnEntity(worldPos, in item, LootClaim.ForAnyone(this.UnclaimedLifetimeTicks()), 0, 0L);
        _byNetworkId[netId] = _byNetworkId[netId] with { IsFromProp = fromProp };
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
        Entity lootEntity = _simulation.SpawnNetworkEntity(netId, worldPos, 8f);
        _simulation.Entities.SetCollider(lootEntity, new Collider2D(ColliderKind.Circle, 8f, default, IsTrigger: true, WorldLayers.Loot, 0U));
        _simulation.Entities.SetComponent(lootEntity, new LootDropComponent(item, 0, now + claim.LifetimeTicks));
        _byNetworkId[netId] = new GroundDrop(item, now, claim.OwnerCharacterId, claim.OwnerNetworkId, claim.ProtectedUntilTick, claim.LifetimeTicks, currency, amount, creditReason) { IsKillLoot = claim.IsKillLoot };
        return netId;
    }

    private ulong ResolveOwnerNetworkId(in GroundDrop entry)
    {
        ulong current = _ownerNetworkId(entry.OwnerCharacterId);
        return current != 0UL ? current : entry.OwnerNetworkId;
    }
}
