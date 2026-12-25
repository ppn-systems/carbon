// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Economy.Loot;
using Carbon.Items.Components;
using Carbon.Items.Containers;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Loot;

/// <summary>
/// What lies on the ground: the one place that knows what a stack is, by the network id of its entity, which keeps only
/// when it despawns. Called only from inside the world tick lock.
/// </summary>
internal sealed class GroundLootBook
{
    /// <summary>The radius of a stack's collider.</summary>
    public const float ColliderRadius = 8f;

    private const int TileQueryBuffer = 32;

    private readonly WorldSimulation _simulation;
    private readonly IWorldClock _clock;
    private readonly Action<ulong> _onStackChanged;
    private readonly Dictionary<ulong, GroundDrop> _byNetworkId = new();
    private readonly List<LocatedDrop> _onTile = new(TileQueryBuffer);
    private readonly List<ulong> _dead = new(32);

    /// <summary>Initializes a new instance of the <see cref="GroundLootBook"/> class.</summary>
    /// <param name="simulation">The world simulation that owns the loot entities.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="onStackChanged">Called when an existing stack's contents change, so observers can be refreshed.</param>
    public GroundLootBook(WorldSimulation simulation, IWorldClock clock, Action<ulong> onStackChanged)
    {
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _onStackChanged = onStackChanged ?? throw new ArgumentNullException(nameof(onStackChanged));
    }

    /// <summary>Gets the number of tracked ground stacks.</summary>
    public int Count => _byNetworkId.Count;

    /// <summary>Gets the tracked stacks, for tests.</summary>
    public IEnumerable<GroundDrop> Entries => _byNetworkId.Values;

    /// <summary>Gets the tracked stack for <paramref name="networkId"/>.</summary>
    public bool TryGet(ulong networkId, out GroundDrop drop) => _byNetworkId.TryGetValue(networkId, out drop);

    /// <summary>Gets the stack for <paramref name="networkId"/> with its entity and place, while that entity stands.</summary>
    public bool TryLocate(ulong networkId, out LocatedDrop located)
    {
        located = default;
        return _byNetworkId.TryGetValue(networkId, out GroundDrop drop) && this.TryPlace(networkId, in drop, out located);
    }

    /// <summary>Records a stack that now lies, or what is known of one anew; observers are not told.</summary>
    public void Set(ulong networkId, in GroundDrop drop) => _byNetworkId[networkId] = drop;

    /// <summary>Records that a stack's contents changed: it lives <paramref name="lifetimeTicks"/> from now and is shown again.</summary>
    public void Restock(ulong networkId, Entity entity, in GroundDrop drop, ulong lifetimeTicks)
    {
        _byNetworkId[networkId] = drop;
        _simulation.Entities.SetComponent(entity, new LootDropComponent(_clock.CurrentTick + lifetimeTicks));
        _onStackChanged(networkId);
    }

    /// <summary>
    /// Records that a pickup left <paramref name="remainder"/> units of the stack: removes and despawns it at zero,
    /// otherwise shrinks it, renews its lifetime and shows it again.
    /// </summary>
    public void Take(in LocatedDrop located, int remainder)
    {
        if (remainder <= 0)
        {
            _ = _byNetworkId.Remove(located.NetworkId);
            _simulation.DespawnEntity(located.Entity);
            return;
        }

        ItemSlot left = located.Drop.Item with { Quantity = remainder };
        this.Restock(located.NetworkId, located.Entity, located.Drop with { Item = left }, located.Drop.LifetimeTicks);
    }

    /// <summary>
    /// Fills <paramref name="into"/> with the stacks whose collider meets the circle at <paramref name="center"/>, in the
    /// order of the overlap grid. A query that fills its buffer of <paramref name="bufferSize"/> may have left some out, so
    /// the book is read instead, in its own order: no stack in reach is ever missed.
    /// </summary>
    public void Near(Vector2 center, float radius, int bufferSize, List<LocatedDrop> into)
    {
        ArgumentNullException.ThrowIfNull(into);
        into.Clear();
        if (_byNetworkId.Count == 0)
        {
            return;
        }

        Span<Entity> nearby = stackalloc Entity[bufferSize];
        _simulation.Overlaps.Circle(center, radius, nearby, out int count, WorldLayers.Loot, includeTriggers: true);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                if (_simulation.TryGetNetworkIdentity(nearby[i], out NetworkIdentity identity) &&
                    _byNetworkId.TryGetValue(identity.NetworkId, out GroundDrop drop))
                {
                    Vector2 position = _simulation.Entities.GetTransform(nearby[i]).Position;
                    into.Add(new LocatedDrop(identity.NetworkId, nearby[i], drop, position));
                }
            }

            return;
        }

        float reachSq = (radius + ColliderRadius) * (radius + ColliderRadius);
        foreach (KeyValuePair<ulong, GroundDrop> pair in _byNetworkId)
        {
            if (this.TryPlace(pair.Key, pair.Value, out LocatedDrop located) && located.DistanceSq(center) <= reachSq)
            {
                into.Add(located);
            }
        }
    }

    /// <summary>Gets whether a stack rests on the given world tile.</summary>
    public bool HasLootAtTile(int tileX, int tileY, float tileSize)
    {
        Vector2 tileCenter = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        this.Near(tileCenter, tileSize * 0.75f, TileQueryBuffer, _onTile);
        float invTile = 1f / tileSize;
        for (int i = 0; i < _onTile.Count; i++)
        {
            Vector2 position = _onTile[i].Position;
            if ((int)MathF.Floor(position.X * invTile) == tileX && (int)MathF.Floor(position.Y * invTile) == tileY)
            {
                return true;
            }
        }

        return false;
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

        _dead.Clear();
        foreach (KeyValuePair<ulong, GroundDrop> pair in _byNetworkId)
        {
            if (!_simulation.TryGetEntityByNetworkId(pair.Key, out Entity entity) || !_simulation.Entities.IsAlive(entity))
            {
                _dead.Add(pair.Key);
            }
        }

        for (int i = 0; i < _dead.Count; i++)
        {
            _ = _byNetworkId.Remove(_dead[i]);
        }
    }

    private bool TryPlace(ulong networkId, in GroundDrop drop, out LocatedDrop located)
    {
        if (_simulation.TryGetEntityByNetworkId(networkId, out Entity entity) &&
            _simulation.Entities.IsAlive(entity) &&
            _simulation.Entities.HasTransform(entity))
        {
            located = new LocatedDrop(networkId, entity, drop, _simulation.Entities.GetTransform(entity).Position);
            return true;
        }

        located = default;
        return false;
    }
}
