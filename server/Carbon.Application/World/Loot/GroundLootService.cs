// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Entities;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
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
    private const float MergeRadius = 24f;
    /// <summary>How close a player walks to a stack to collect it without a key press.</summary>
    public const float AutoCollectRadius = 32f;
    private const ulong AutoCollectGraceTicks = 12UL;

    /// <summary>How far the dropper must walk from a stack it threw away before walking over it collects it again.</summary>
    private const float DropperRearmRadius = 48f;

    private readonly WorldSimulation _simulation;
    private readonly Func<ItemRules> _itemRules;
    private readonly Func<ulong> _allocateNetworkId;
    private readonly Func<ulong> _currentTick;
    private readonly Action<ulong, Vector2> _onStackChanged;
    private readonly Func<Guid, ulong> _ownerNetworkId;
    private readonly Func<GroundLootConfig?> _groundLootRules;
    private readonly Dictionary<ulong, GroundLootEntry> _byNetworkId = new();
    private readonly List<ulong> _scratch = new(32);
    private readonly List<ulong> _unrearmedNetIds = new(16);

    /// <summary>Initializes a new instance of the <see cref="GroundLootService"/> class.</summary>
    /// <param name="simulation">The world simulation that owns the loot entities.</param>
    /// <param name="itemRules">Current item rules (they can be swapped by a config reload).</param>
    /// <param name="allocateNetworkId">Allocates a fresh network id for a new loot entity.</param>
    /// <param name="currentTick">Current authoritative tick.</param>
    /// <param name="onStackChanged">Called when an existing stack's contents change, so observers can be refreshed.</param>
    /// <param name="ownerNetworkId">
    /// Current player network id of an online character (0 when offline), so a reconnected owner is replicated under its
    /// new id. Defaults to "offline", which replicates the id recorded at the kill.
    /// </param>
    /// <param name="groundLootRules">
    /// Current <c>economy.json → groundLoot</c> rules (they can be swapped by a config reload), for the lifetime of unclaimed
    /// stacks. Defaults to none, which uses the <see cref="GroundLootConfig"/> defaults.
    /// </param>
    public GroundLootService(
        WorldSimulation simulation,
        Func<ItemRules> itemRules,
        Func<ulong> allocateNetworkId,
        Func<ulong> currentTick,
        Action<ulong, Vector2> onStackChanged,
        Func<Guid, ulong>? ownerNetworkId = null,
        Func<GroundLootConfig?>? groundLootRules = null)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
        _allocateNetworkId = allocateNetworkId ?? throw new ArgumentNullException(nameof(allocateNetworkId));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _onStackChanged = onStackChanged ?? throw new ArgumentNullException(nameof(onStackChanged));
        _ownerNetworkId = ownerNetworkId ?? (static _ => 0UL);
        _groundLootRules = groundLootRules ?? (static () => null);
    }

    /// <summary>Gets the number of tracked ground stacks.</summary>
    public int Count => _byNetworkId.Count;

    /// <summary>Gets the tracked stacks, for tests.</summary>
    public IEnumerable<GroundLootEntry> Entries => _byNetworkId.Values;

    /// <summary>Gets the tracked stack for <paramref name="networkId"/>.</summary>
    public bool TryGet(ulong networkId, out GroundLootEntry entry) => _byNetworkId.TryGetValue(networkId, out entry);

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
        _simulation.OverlapCircle(tileCenter, tileSize * 0.75f, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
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

        foreach (KeyValuePair<ulong, GroundLootEntry> kvp in _byNetworkId)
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

        int maxStack = _itemRules().GetMaxStackSize(item.ItemId);
        if (maxStack > 1 && item.IsStackable && _byNetworkId.Count > 0)
        {
            Span<Entity> nearby = stackalloc Entity[32];
            _simulation.OverlapCircle(worldPos, MergeRadius, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
            if (overlapCount < nearby.Length)
            {
                for (int i = 0; i < overlapCount; i++)
                {
                    Entity existingEnt = nearby[i];
                    if (!_simulation.TryGetNetworkIdentity(existingEnt, out NetworkIdentity netIdentity) ||
                        !_byNetworkId.TryGetValue(netIdentity.NetworkId, out GroundLootEntry existing))
                    {
                        continue;
                    }

                    if (this.TryMergeIntoStack(existingEnt, netIdentity.NetworkId, existing with { IsFromProp = existing.IsFromProp || fromProp }, in item, worldPos, maxStack))
                    {
                        return;
                    }
                }
            }
            else
            {
                foreach (KeyValuePair<ulong, GroundLootEntry> kvp in _byNetworkId)
                {
                    if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity existingEnt) ||
                        !_simulation.Entities.IsAlive(existingEnt) ||
                        !_simulation.Entities.HasTransform(existingEnt))
                    {
                        continue;
                    }

                    if (this.TryMergeIntoStack(existingEnt, kvp.Key, kvp.Value with { IsFromProp = kvp.Value.IsFromProp || fromProp }, in item, worldPos, maxStack))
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
        if (!_byNetworkId.TryGetValue(networkId, out GroundLootEntry entry))
        {
            identity = default;
            return false;
        }

        ulong now = _currentTick();
        bool isProtected = entry.IsProtectedAt(now);
        uint protectionMs = isProtected
            ? (uint)Math.Min(uint.MaxValue, (entry.ProtectedUntilTick - now) * 1000UL / Math.Max((ushort)1, tickRate))
            : 0U;
        ItemSlot item = entry.Item;
        identity = SpawnIdentity.Unknown with
        {
            Kind = EntityKind.LootDrop,
            Name = entry.Currency switch
            {
                CurrencyKind.Gold => "Gold",
                CurrencyKind.Diamond => "Diamonds",
                _ => _itemRules().GetDisplayName(item.ItemId),
            },
            Archetype = entry.IsCurrency ? (ushort)0 : (ushort)item.ItemId,
            LootCount = entry.IsCurrency ? (int)Math.Min(int.MaxValue, entry.CurrencyAmount) : item.Quantity,
            WeaponUpgrade = entry.IsCurrency ? (byte)0 : ItemEnhancementPolicy.GetUpgradeLevel(in item),
            WeaponEnchantLines = entry.IsCurrency ? (byte)0 : _itemRules().Enchantments.GetGlow(item.Enchantments).Pack(),
            LootCurrency = (LootCurrency)entry.Currency,
            LootOwnerNetworkId = isProtected ? this.ResolveOwnerNetworkId(in entry) : 0UL,
            LootProtectionMs = protectionMs,
        };
        return true;
    }

    /// <summary>
    /// Adds to <paramref name="output"/> the stacks within auto-collect range of <paramref name="position"/> that are past
    /// their drop grace period. Stacks <paramref name="collector"/> threw away are skipped until it has walked beyond
    /// <see cref="DropperRearmRadius"/> of them once, so a dropped item is not sucked straight back into the bag.
    /// </summary>
    public void CollectAutoPickupCandidates(Vector2 position, Guid collector, List<ulong> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (_byNetworkId.Count == 0)
        {
            _unrearmedNetIds.Clear();
            return;
        }

        const float rearmSq = DropperRearmRadius * DropperRearmRadius;
        for (int i = _unrearmedNetIds.Count - 1; i >= 0; i--)
        {
            ulong key = _unrearmedNetIds[i];
            if (!_byNetworkId.TryGetValue(key, out GroundLootEntry droppedEntry) ||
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

            if (collector != Guid.Empty && droppedEntry.DroppedBy == collector)
            {
                float dSq = Vector2.DistanceSquared(position, _simulation.Entities.GetTransform(droppedEnt).Position);
                if (dSq > rearmSq)
                {
                    _byNetworkId[key] = droppedEntry with { DropperRearmed = true };
                    int last = _unrearmedNetIds.Count - 1;
                    _unrearmedNetIds[i] = _unrearmedNetIds[last];
                    _unrearmedNetIds.RemoveAt(last);
                }
            }
        }

        ulong now = _currentTick();
        const float collectSq = AutoCollectRadius * AutoCollectRadius;
        Span<Entity> nearby = stackalloc Entity[64];
        _simulation.OverlapCircle(position, AutoCollectRadius, nearby, out int overlapCount, WorldLayers.Loot, includeTriggers: true);
        if (overlapCount < nearby.Length)
        {
            for (int i = 0; i < overlapCount; i++)
            {
                Entity lootEnt = nearby[i];
                if (_simulation.TryGetNetworkIdentity(lootEnt, out NetworkIdentity netId) &&
                    _byNetworkId.TryGetValue(netId.NetworkId, out GroundLootEntry entry) &&
                    IsAutoCollectCandidate(in entry, lootEnt, _simulation, position, collector, now, collectSq))
                {
                    output.Add(netId.NetworkId);
                }
            }

            return;
        }

        foreach (KeyValuePair<ulong, GroundLootEntry> kv in _byNetworkId)
        {
            if (_simulation.TryGetEntityByNetworkId(kv.Key, out Entity lootEnt) &&
                _simulation.Entities.IsAlive(lootEnt) &&
                _simulation.Entities.HasTransform(lootEnt) &&
                IsAutoCollectCandidate(kv.Value, lootEnt, _simulation, position, collector, now, collectSq))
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

        ulong now = _currentTick();
        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(center, radius, nearby, out int count, WorldLayers.Loot, includeTriggers: true);
        for (int i = 0; i < count; i++)
        {
            if (_simulation.TryGetNetworkIdentity(nearby[i], out NetworkIdentity identity) &&
                _byNetworkId.TryGetValue(identity.NetworkId, out GroundLootEntry entry) &&
                entry.IsKillLoot && entry.OwnerCharacterId == owner && entry.IsProtectedAt(now))
            {
                output.Add(identity.NetworkId);
            }
        }
    }

    private bool TryMergeIntoStack(
        Entity existingEnt,
        ulong existingNetId,
        in GroundLootEntry existing,
        in ItemSlot item,
        Vector2 worldPos,
        int maxStack)
    {
        if (existing.OwnerCharacterId != Guid.Empty || existing.IsCurrency ||
            existing.Item.ItemId != item.ItemId || !existing.Item.IsStackable || existing.Item.Quantity >= maxStack)
        {
            return false;
        }

        Vector2 existingPos = _simulation.Entities.GetTransform(existingEnt).Position;
        if (Vector2.DistanceSquared(existingPos, worldPos) > (MergeRadius * MergeRadius))
        {
            return false;
        }

        int room = maxStack - existing.Item.Quantity;
        int added = Math.Min(room, item.Quantity);
        ItemSlot merged = existing.Item with { Quantity = existing.Item.Quantity + added };
        _byNetworkId[existingNetId] = existing with { Item = merged };
        _simulation.Entities.SetComponent(existingEnt, new LootDropComponent(merged, 0, _currentTick() + this.UnclaimedLifetimeTicks()));
        _onStackChanged(existingNetId, existingPos);

        int leftQty = item.Quantity - added;
        if (leftQty > 0)
        {
            ItemSlot overflow = item with { Quantity = leftQty };
            this.SpawnNewEntity(worldPos, in overflow, existing.IsFromProp);
        }

        return true;
    }

    private static bool IsAutoCollectCandidate(
        in GroundLootEntry entry,
        Entity lootEnt,
        WorldSimulation simulation,
        Vector2 collectorPos,
        Guid collector,
        ulong now,
        float collectSq)
    {
        if (collector != Guid.Empty && entry.DroppedBy == collector && !entry.DropperRearmed)
        {
            return false;
        }

        float distanceSq = Vector2.DistanceSquared(collectorPos, simulation.Entities.GetTransform(lootEnt).Position);
        return now >= entry.SpawnTick + AutoCollectGraceTicks && distanceSq <= collectSq;
    }

    /// <summary>
    /// Records that a pickup left <paramref name="remainder"/> units of the stack: removes and despawns it at zero,
    /// otherwise shrinks it, renews its lifetime and refreshes observers.
    /// </summary>
    public void ApplyPickup(ulong networkId, Entity lootEntity, Vector2 lootPosition, in GroundLootEntry entry, int remainder)
    {
        if (remainder <= 0)
        {
            _ = _byNetworkId.Remove(networkId);
            _simulation.DespawnEntity(lootEntity);
            return;
        }

        ItemSlot left = entry.Item with { Quantity = remainder };
        _byNetworkId[networkId] = entry with { Item = left };
        _simulation.Entities.SetComponent(lootEntity, new LootDropComponent(left, 0, _currentTick() + entry.LifetimeTicks));
        _onStackChanged(networkId, lootPosition);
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
        foreach (KeyValuePair<ulong, GroundLootEntry> kv in _byNetworkId)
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
        ulong netId = this.SpawnEntity(worldPos, in item, new LootClaim(Guid.Empty, 0UL, 0UL, this.UnclaimedLifetimeTicks()), 0, 0L);
        _byNetworkId[netId] = _byNetworkId[netId] with { IsFromProp = fromProp };
    }

    /// <summary>
    /// Lifetime of an unclaimed stack (harvest drops, top-ups): <c>economy.json → groundLoot.killLootLifetimeSeconds</c> at
    /// the world's tick rate, or the <see cref="GroundLootConfig"/> default when no economy is loaded (audit MAGIC-1).
    /// </summary>
    private ulong UnclaimedLifetimeTicks() => (_groundLootRules() ?? new GroundLootConfig()).LifetimeTicks(_simulation.Clock.TickRate);

    private ulong SpawnEntity(Vector2 worldPos, in ItemSlot item, in LootClaim claim, CurrencyKind currency, long amount, CurrencyReason creditReason = CurrencyReason.MonsterLoot)
    {
        ulong netId = _allocateNetworkId();
        ulong now = _currentTick();
        Entity lootEntity = _simulation.SpawnNetworkEntity(netId, worldPos, 8f);
        _simulation.Entities.SetCollider(lootEntity, new Collider2D(ColliderKind.Circle, 8f, default, IsTrigger: true, WorldLayers.Loot, 0U));
        _simulation.Entities.SetComponent(lootEntity, new LootDropComponent(item, 0, now + claim.LifetimeTicks));
        _byNetworkId[netId] = new GroundLootEntry(item, now, claim.OwnerCharacterId, claim.OwnerNetworkId, claim.ProtectedUntilTick, claim.LifetimeTicks, currency, amount, creditReason) { IsKillLoot = claim.IsKillLoot };
        return netId;
    }

    private ulong ResolveOwnerNetworkId(in GroundLootEntry entry)
    {
        ulong current = _ownerNetworkId(entry.OwnerCharacterId);
        return current != 0UL ? current : entry.OwnerNetworkId;
    }
}
