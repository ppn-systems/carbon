// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Actors.Mounts;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads the others near the camera from the session. Fixed size and allocation-free after construction.</summary>
internal sealed class PasserLook
{
    private readonly NearestPassers _nearest = new();
    private readonly Passer[] _passers = new Passer[NearestPassers.Capacity];

    /// <summary>Gets the passers of this frame, nearest first, valid until the next look.</summary>
    public ReadOnlyMemory<Passer> Look(IWorldSession session, Vector2 listener)
    {
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        _nearest.Clear(listener);
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind is EntityKind.Player or EntityKind.Monster)
            {
                _nearest.Offer(i, remotes[i].Position);
            }
        }

        for (int rank = 0; rank < _nearest.Count; rank++)
        {
            _passers[rank] = Of(session, remotes[_nearest[rank]]);
        }

        return _passers.AsMemory(0, _nearest.Count);
    }

    private static Passer Of(IWorldSession session, in RemoteEntityView remote)
    {
        ChunkWorld2D world = session.ChunkWorld;
        int tileX = (int)MathF.Floor(remote.Position.X / world.TileSize);
        int tileY = (int)MathF.Floor(remote.Position.Y / world.TileSize);
        bool player = remote.Kind == EntityKind.Player;
        bool aboard = BoatAboard.Is(session, session, in remote);
        return new Passer(
            remote.NetworkId,
            remote.Position,
            player ? (ushort)0 : remote.ArchetypeId,
            remote.Rank == MonsterRank.Boss,
            player ? RiddenBy(session, in remote) : (ushort)0,
            aboard,
            (remote.MaxHealth > 0f && remote.CurrentHealth <= 0f) || remote.JumpHeight > 0.01f,
            aboard ? default : world.Water.GetSwimStateAt(remote.Position),
            world.Ground.PeekTile(tileX, tileY).Biome,
            WorldSoundProbe.FloorAt(world.Buildings, tileX, tileY));
    }

    private static ushort RiddenBy(IWorldSession session, in RemoteEntityView rider) =>
        (ushort)MountRiding.Resolve(
            session.ChunkWorld,
            session.WorldKind,
            session.WorldId,
            ActorMotion.HeldDefinition(session, rider.EquippedWeaponId),
            rider.VisualEffects,
            rider.Position);
}
