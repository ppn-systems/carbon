// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Graphics.Batching.Camera;

namespace Carbon.Desktop.Rendering.Camera;

/// <summary>
/// While a boss makes its entrance near the hero, the view leans towards it and comes back afterwards (ADR-134). It moves
/// the camera after <see cref="CameraRig2D"/> has placed it, and never brings the hero near the window's edge.
/// </summary>
public sealed class BossEntranceLean
{
    /// <summary>The most the view moves, in world units.</summary>
    public const float LeanUnits = 72f;

    private const float SightTiles = 10f;
    private const float EdgeTiles = 2f;
    private const float InSeconds = 0.35f;

    private Vector2 _toward;
    private float _blend;

    /// <summary>Leans <paramref name="camera"/> towards the nearest boss that is arriving.</summary>
    /// <param name="camera">The camera, already placed for this frame.</param>
    /// <param name="player">The hero.</param>
    /// <param name="remotes">The actors in view.</param>
    /// <param name="tileSize">Edge of a tile in world units.</param>
    /// <param name="allowed">Whether the view may lean: not with Reduce Motion, not inside a building.</param>
    /// <param name="dt">Frame seconds.</param>
    public void Apply(Camera2D camera, Vector2 player, IReadOnlyList<RemoteEntityView> remotes, float tileSize, bool allowed, float dt)
    {
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(remotes);
        float nearest = SightTiles * tileSize * SightTiles * tileSize;
        bool entering = false;
        for (int i = 0; allowed && i < remotes.Count; i++)
        {
            RemoteEntityView boss = remotes[i];
            float distance = Vector2.DistanceSquared(player, boss.Position);
            if (boss.Kind == EntityKind.Monster && boss.Rank == MonsterRank.Boss && distance <= nearest &&
                ArrivalBeats.IsArriving(boss.Rank, boss.ArrivalSeconds))
            {
                nearest = distance;
                entering = true;
                _toward = boss.Position - player;
            }
        }

        _blend = Math.Clamp(_blend + (dt / (entering ? InSeconds : -ArrivalBeats.LeanOutSeconds)), 0f, 1f);
        if (!allowed)
        {
            _blend = 0f;
        }

        if (_blend <= 0f)
        {
            return;
        }

        float length = _toward.Length();
        Vector2 offset = length > LeanUnits ? _toward * (LeanUnits / length) : _toward;
        float zoom = MathF.Max(0.1f, camera.Zoom);
        float free = EdgeTiles * tileSize;
        float spanX = MathF.Max(0f, (camera.ViewportSize.X * 0.5f / zoom) - free);
        float spanY = MathF.Max(0f, (camera.ViewportSize.Y * 0.5f / zoom) - free);
        offset = new Vector2(Math.Clamp(offset.X, -spanX, spanX), Math.Clamp(offset.Y, -spanY, spanY));
        camera.Position += offset * (_blend * _blend * (3f - (2f * _blend)));
    }
}
