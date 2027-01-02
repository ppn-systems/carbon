// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Player.Combat;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;

namespace Carbon.App.Networking.Player.Activities;

/// <summary>Taking from the world: the harvest key, which finds the nearest prop, and picking up what lies there.</summary>
internal sealed class Gathering
{
    private const int SearchTiles = 2;

    private readonly PacketOutbox _outbox;
    private readonly Riding _riding;
    private readonly Func<bool> _refusesSwing;
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly OwnActs _acts;
    private readonly GameplayCommandSender _commands;

    /// <summary>Initializes the gathering.</summary>
    /// <remarks><paramref name="refusesSwing"/> asks, once there is a prop, whether the hand is busy or too tired.</remarks>
    public Gathering(
        PacketOutbox outbox,
        Riding riding,
        Func<bool> refusesSwing,
        ReplicatedWorld world,
        LocalAvatar avatar,
        OwnActs acts,
        GameplayCommandSender commands)
    {
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _riding = riding ?? throw new ArgumentNullException(nameof(riding));
        _refusesSwing = refusesSwing ?? throw new ArgumentNullException(nameof(refusesSwing));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IHeroRequests.TryHarvestNearbyProp"/>
    public bool TryHarvest()
    {
        if (!_outbox.CanSend || _riding.IsRidingNow())
        {
            return false;
        }

        Vector2 from = _avatar.Position;
        if (!this.TryFindNearest(from, out int tileX, out int tileY, out MapProp prop) || _refusesSwing())
        {
            return false;
        }

        _acts.BeginAimed(PlayerAct.Swing, prop.WorldPosition - from);
        _avatar.RecordHarvest(tileX, tileY, Stopwatch.GetElapsedTime(0).TotalSeconds);
        _ = _commands.SendPropHarvestAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc cref="Abstractions.World.Ports.IHeroRequests.TryPickupLoot"/>
    public bool TryPickup(ulong lootNetworkId)
    {
        if (lootNetworkId == 0UL || !_outbox.CanSend)
        {
            return false;
        }

        _acts.Begin(PlayerAct.Pluck);
        _ = _commands.SendPickupLootAsync(lootNetworkId);
        return true;
    }

    private bool TryFindNearest(Vector2 from, out int tileX, out int tileY, out MapProp nearest)
    {
        int centreX = (int)MathF.Floor(from.X / _avatar.TileSize);
        int centreY = (int)MathF.Floor(from.Y / _avatar.TileSize);
        tileX = 0;
        tileY = 0;
        nearest = default;
        bool found = false;
        float best = float.MaxValue;

        for (int dy = -SearchTiles; dy <= SearchTiles; dy++)
        {
            for (int dx = -SearchTiles; dx <= SearchTiles; dx++)
            {
                int x = centreX + dx;
                int y = centreY + dy;
                // Nothing behind a standing cracked wall is near enough to swing at (ADR-228 D11).
                if (HiddenChambers.Hides(_world.ChunkWorld!, x, y) ||
                    !_world.ChunkWorld!.Props.TryGetPropAt(x, y, out MapProp prop) || prop.Destructibility.IsDestroyed)
                {
                    continue;
                }

                float distance = Vector2.DistanceSquared(from, prop.WorldPosition);
                if (distance < best)
                {
                    best = distance;
                    tileX = x;
                    tileY = y;
                    nearest = prop;
                    found = true;
                }
            }
        }

        return found;
    }
}
