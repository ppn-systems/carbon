// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.Core.Companions;

/// <summary>
/// Says what each pet does while nothing asks anything of it (prompt 293 D5, D6): out of the water it shakes itself,
/// after a while it sits, and sitting it looks the way the nearest player looks. Moving or fighting ends all of it.
/// </summary>
internal sealed class PetSettling
{
    /// <summary>Seconds of standing after which it sits.</summary>
    internal const float SitAfterSeconds = 4f;

    /// <summary>How near a player has to be for a sitting pet to look their way.</summary>
    internal const float CompanyPx = 64f;

    /// <summary>
    /// Seconds after a swing within which a wet pet does not shake: a little more than lies between two bites, or it would
    /// shake in the middle of a fight.
    /// </summary>
    internal const float ShakeAfterSwingSeconds = 2.5f;

    /// <summary>Seconds a wet pet stands before it shakes: it often takes a last step to its heel.</summary>
    internal const float ShakeAfterStillSeconds = 0.4f;

    private readonly List<(Vector2 Position, Vector2 Facing)> _players = new();
    private readonly PetGladness _gladness = new();

    /// <summary>Advances every pet by one frame.</summary>
    /// <param name="seconds">Frame time.</param>
    /// <param name="world">Everybody else in the replicated world.</param>
    /// <param name="player">Where the player stands and looks; <see langword="null"/> while unknown.</param>
    /// <param name="chunks">The terrain, which says where water is; <see langword="null"/> before there is one.</param>
    /// <param name="pets">What the server last told of the player's own pet.</param>
    public void Advance(
        float seconds, EntityRoster world, (Vector2 Position, Vector2 Facing)? player, ChunkWorld2D? chunks, PetView pets)
    {
        _gladness.Hear(seconds, pets);
        _players.Clear();
        if (player is { } local)
        {
            _players.Add(local);
        }

        foreach (RemoteEntityState figure in world)
        {
            if (figure.Kind == EntityKind.Player)
            {
                _players.Add((figure.Motion.Position, figure.Motion.FacingDir));
            }
        }

        foreach (RemoteEntityState figure in world)
        {
            if (figure.Repose is { } repose)
            {
                this.Settle(seconds, figure, repose, chunks);
            }
        }
    }

    private void Settle(float seconds, RemoteEntityState pet, PetRepose repose, ChunkWorld2D? chunks)
    {
        bool wading = chunks is not null && chunks.Water.GetWaterTierAt(pet.Motion.Position) != Maps.Hydrology.WaterDepthTier.Dry;
        bool swings = pet.Action.IsRunning || pet.Attack.Phase != AttackPhase.None;
        bool busy = swings || ActorGait.IsDrawnWalking(pet.Motion.Velocity);
        repose.SinceSwing = swings ? 0f : repose.SinceSwing + seconds;
        repose.IsWet |= wading;
        repose.Look = null;
        _gladness.Advance(seconds, pet.NetworkId, repose, swings, !busy && !wading && repose.ShakeSeconds < 0f && !repose.IsWet);
        if (busy || wading)
        {
            // A shake cut short is still to come.
            repose.IsWet |= repose.ShakeSeconds >= 0f;
            repose.StillSeconds = 0f;
            repose.ShakeSeconds = -1f;
            return;
        }

        if (repose.IsWet)
        {
            repose.StillSeconds += seconds;
            if (repose.SinceSwing < ShakeAfterSwingSeconds || repose.StillSeconds < ShakeAfterStillSeconds)
            {
                return;
            }

            repose.IsWet = false;
            repose.StillSeconds = 0f;
            repose.ShakeSeconds = 0f;
        }
        else if (repose.ShakeSeconds >= 0f)
        {
            repose.ShakeSeconds += seconds;
            if (repose.ShakeSeconds >= PetPosture.ShakeSeconds)
            {
                repose.ShakeSeconds = -1f;
            }
        }
        else
        {
            repose.StillSeconds += seconds;
            if (repose.SitSeconds >= 0f)
            {
                repose.Look = this.NearestPlayerFacing(pet.Motion.Position);
            }
        }
    }

    private Vector2? NearestPlayerFacing(Vector2 from)
    {
        Vector2? facing = null;
        float nearest = CompanyPx * CompanyPx;
        foreach ((Vector2 position, Vector2 looks) in _players)
        {
            float squared = Vector2.DistanceSquared(position, from);
            if (squared <= nearest && looks != Vector2.Zero)
            {
                nearest = squared;
                facing = looks;
            }
        }

        return facing;
    }
}
