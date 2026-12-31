// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Desktop.Networking.Player.Movement;
using Carbon.Simulation.World;

namespace Carbon.Desktop.Networking.World.Lifecycle;

/// <summary>
/// What the server's yes is turned into: the avatar, the clock, the hero and the world, at once for an entry and through
/// the frame's inbox for a return.
/// </summary>
/// <param name="world">The replicated world.</param>
/// <param name="avatar">The local avatar.</param>
/// <param name="hero">The local player's numbers.</param>
/// <param name="clock">The server clock.</param>
/// <param name="zone">The zone's chunk world.</param>
/// <param name="movement">The predicted movement.</param>
/// <param name="bag">The bag.</param>
internal sealed class WorldArrival(
    ReplicatedWorld world,
    LocalAvatar avatar,
    LocalPlayerState hero,
    ServerClock clock,
    ZoneWorldSession zone,
    MovementSession movement,
    InventoryBag bag)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly LocalPlayerState _hero = hero ?? throw new ArgumentNullException(nameof(hero));
    private readonly ServerClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly ZoneWorldSession _zone = zone ?? throw new ArgumentNullException(nameof(zone));
    private readonly MovementSession _movement = movement ?? throw new ArgumentNullException(nameof(movement));
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));

    /// <summary>Gets the hero in the world, the one a return asks for.</summary>
    public Guid Hero => _avatar.CharacterId;

    /// <summary>Puts the hero of the answer into its world now.</summary>
    public void Arrive(SelectCharacterReply enter, Guid characterId, string name, SessionPartings partings)
    {
        lock (_world.Gate)
        {
            this.TakeLocked(enter, partings);
            _avatar.CharacterId = characterId;
            _avatar.CharacterName = name;
            _zone.InitializeZoneWorldLocked(
                enter.WorldId,
                enter.WorldKind,
                enter.GeneratorKind,
                enter.WorldSeed,
                enter.Frequency,
                new Vector2(enter.PositionX, enter.PositionY));
        }
    }

    /// <summary>Takes a hero that is back: its world is built or kept by the frame.</summary>
    public void Return(SelectCharacterReply enter, SessionPartings partings)
    {
        lock (_world.Gate)
        {
            this.TakeLocked(enter, partings);

            // The world swap runs on the main thread, before the chunk deltas requested next (same FIFO inbox), so the
            // renderer never sees ChunkWorld2D/WorldSimulation replaced mid-frame (audit TS-2). Only plain values are
            // captured: `enter` is a pooled packet disposed when the reconnect returns.
            _world.Post(WorldInboxEvent.ForRejoin(
                new Vector2(enter.PositionX, enter.PositionY),
                enter.WorldSeed,
                enter.Frequency,
                enter.WorldId,
                enter.WorldKind,
                enter.GeneratorKind));
        }
    }

    /// <summary>Asks for the changed chunks around where the hero was put.</summary>
    /// <returns>A task that ends once those chunks are answered for.</returns>
    public Task AskForSurroundingsAsync(SelectCharacterReply enter) =>
        _zone.Surroundings.AskAroundAsync(new Vector2(enter.PositionX, enter.PositionY));

    /// <summary>Rebuilds or re-centres the world after a return; runs under the inbox drain.</summary>
    public void RebuildWorldForRejoin(in WorldInboxEvent evt)
    {
        // The server may have put the character elsewhere meanwhile: out of a guild war, a tower or a rift.
        string worldId = ReplicatedWorld.Named(evt.WorldId);
        string generatorKind = ReplicatedWorld.Named(evt.GeneratorKind);
        Vector2 rejoinPos = evt.RejoinPosition;
        lock (_world.Gate)
        {
            if (_world.ChunkWorld is not null &&
                _world.Simulation is not null &&
                _world.Simulation.Entities.IsAlive(_avatar.Entity) &&
                _world.Seed == evt.WorldSeed &&
                string.Equals(_world.Id, worldId, StringComparison.Ordinal) &&
                string.Equals(_world.GeneratorKind, generatorKind, StringComparison.Ordinal))
            {
                _world.Simulation.BindNetworkIdentity(_avatar.Entity, _avatar.NetworkId);
                _world.Simulation.Entities.GetTransform(_avatar.Entity).Position = rejoinPos;
                _world.Simulation.EnqueueCommand(SimulationCommand.Teleport(_avatar.Entity, rejoinPos));
                _zone.Surroundings.RecentreLocked(rejoinPos);
            }
            else
            {
                _zone.InitializeZoneWorldLocked(worldId, evt.WorldKind, generatorKind, evt.WorldSeed, evt.Frequency, rejoinPos);
            }
        }
    }

    private void TakeLocked(SelectCharacterReply enter, SessionPartings partings)
    {
        _world.Entities.ForgetAllButTheFigures(enter.PlayerNetworkId);
        _ = _world.AdvanceGeneration();
        partings.RunLocked(new Departure(Partings.Answer));
        _movement.RestartLocked(enter.CurrentStamina);
        _clock.Time = enter.TickRate > 0 ? enter.ServerTick / (double)enter.TickRate : 0.0;
        _avatar.VisualOffset = Vector2.Zero;
        _bag.SelectedSlot = enter.SelectedHotbarSlot < 9 ? enter.SelectedHotbarSlot : (byte)0;
        _hero.ApplyEnterWorld(enter);
        _avatar.TileSize = enter.TileSize > 0f ? enter.TileSize : 32f;
        _clock.TickRate = enter.TickRate > 0 ? enter.TickRate : (ushort)30;
        _avatar.NetworkId = enter.PlayerNetworkId;
    }
}
