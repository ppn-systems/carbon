// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Rendering.World.Arenas;

namespace Carbon.Desktop.Gameplay.Duels;

/// <summary>Turns the state of a duel and of a guild war into what the ground shows of them: the ring and the flags.</summary>
/// <param name="terrain">The ground the arena is drawn on and who stands on it.</param>
/// <param name="state">What the HUD knows of the duel and the war this frame.</param>
internal sealed class ArenaGroundFeed(IWorldTerrainView terrain, HudUiState state)
{
    // The ring is never wholly absent in a countdown: its first strokes stand by the fighters at once.
    private const float FirstStroke = 0.02f;

    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly HudUiState _state = state ?? throw new ArgumentNullException(nameof(state));

    /// <summary>Hands this frame's sight to the presenters of the ground.</summary>
    public void Show(DuelRingPresenter ring, WarFlagPresenter flags)
    {
        ArgumentNullException.ThrowIfNull(ring);
        ArgumentNullException.ThrowIfNull(flags);
        this.ShowRing(ring);
        if (_state.GuildWar is { OnField: true } war)
        {
            flags.Show(war.Arena, war.CentreFlag, war.NorthFlag, war.SouthFlag);
        }
        else
        {
            flags.Clear();
        }
    }

    private void ShowRing(DuelRingPresenter ring)
    {
        if (_state.Duel is not { Phase: DuelPhase.Countdown or DuelPhase.Fighting } duel)
        {
            ring.Dissolve(_state.DuelEnding?.Result == DuelResult.Victory);
            return;
        }

        float left = (float)(duel.EndsAt - _state.FrameTime).TotalSeconds;
        ring.Show(new DuelRingSight(
            duel.Center,
            duel.Radius,
            _terrain.ChunkWorld.TileSize,
            duel.Phase == DuelPhase.Countdown ? Math.Clamp(1f - (left / DuelTimings.CountdownSeconds), FirstStroke, 1f) : 1f,
            _terrain.LocalPlayerInterpolatedPosition,
            this.PositionOf(duel.OpponentNetworkId)));
    }

    private Vector2? PositionOf(ulong networkId)
    {
        IReadOnlyList<RemoteEntityView> remotes = _terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == networkId && remotes[i].Kind == EntityKind.Player)
            {
                return remotes[i].Position;
            }
        }

        return null;
    }
}
