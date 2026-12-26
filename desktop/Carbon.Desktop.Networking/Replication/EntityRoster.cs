// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Prediction.Remote;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Who is here: the figures in view by network id, the monsters playing their death and those just gone. It answers who
/// came, left or was killed, and it forgets everybody in one call. The caller holds the world lock for every member.
/// </summary>
internal sealed class EntityRoster
{
    private readonly Dictionary<ulong, RemoteEntityState> _figures = new();
    private readonly DyingMonsterBuffer _dying = new();

    // Despawns that may still turn out to be kills: the killing hit can arrive after them.
    private readonly RecentDespawnBuffer _departed = new();

    public EntityRoster(Lock gate) => this.Target = new TargetLock(this, gate);

    /// <summary>Gets the figure the player has picked out.</summary>
    public TargetLock Target { get; }

    /// <summary>Gets a number that moves whenever what is shown may have changed.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets how many figures are in view.</summary>
    public int Count => _figures.Count;

    /// <summary>Gets the walk over the figures; a value, so that a frame walks them without allocating.</summary>
    public Dictionary<ulong, RemoteEntityState>.ValueCollection.Enumerator GetEnumerator() => _figures.Values.GetEnumerator();

    public bool TryGet(ulong networkId, [NotNullWhen(true)] out RemoteEntityState? figure) => _figures.TryGetValue(networkId, out figure);

    /// <summary>Says that something shown about a figure changed.</summary>
    public void Changed() => this.Revision = unchecked(this.Revision + 1);

    /// <summary>
    /// Takes a figure that was spawned. A spawn that is sent again for one in view keeps its age and facing. A monster first
    /// seen arriving faces the player (ADR-134).
    /// </summary>
    /// <param name="figure">The figure built from the spawn.</param>
    /// <param name="serverTime">Newest server time seen, for the first interpolation snapshot.</param>
    /// <param name="player">Where the local player stands.</param>
    public void Came(RemoteEntityState figure, double serverTime, Vector2 player)
    {
        _ = figure.Interpolation.PushSnapshot(new TransformSnapshot(serverTime, figure.Position, figure.Velocity));
        if (_figures.TryGetValue(figure.NetworkId, out RemoteEntityState? earlier))
        {
            figure.TakeOver(earlier);
        }
        else if (figure.Kind == EntityKind.Monster && float.IsFinite(figure.Arrival.Seconds) && Vector2.DistanceSquared(player, figure.Position) > 1f)
        {
            // The server turns it to its target and sends no facing for one that stands.
            figure.TurnTowards(player);
        }

        _figures[figure.NetworkId] = figure;
        this.Changed();
    }

    /// <summary>Takes a figure out of view; hand it to <see cref="Departed"/> with how it last looked.</summary>
    public bool Leave(ulong networkId, [NotNullWhen(true)] out RemoteEntityState? figure)
    {
        this.Target.ReleaseIfLocked(networkId);
        this.Changed();
        return _figures.Remove(networkId, out figure);
    }

    /// <summary>A monster that left was killed, or may still turn out to have been.</summary>
    public void Departed(RemoteEntityState figure, in RemoteEntityView view)
    {
        if (figure.Kind != EntityKind.Monster)
        {
            return;
        }

        // A monster that despawns at or below 2% of its health counts as killed: health 0 is the normal kill, and the
        // share covers a last health update that comes after the despawn. One that only left view keeps its health.
        if (figure.Death.IsKilled || (figure.MaxHealth > 0f && figure.CurrentHealth <= figure.MaxHealth * 0.02f))
        {
            _dying.Add(in view);
        }
        else
        {
            _departed.Add(in view);
        }
    }

    /// <summary>A monster in view was killed by a hit: it goes at once and plays its death.</summary>
    public void Slain(in RemoteEntityView view)
    {
        _ = _figures.Remove(view.NetworkId);
        _dying.Add(in view);
        this.Changed();
    }

    /// <summary>A killing hit that comes after the despawn: the monster that left plays its death after all.</summary>
    public bool TryKillDeparted(ulong networkId, out RemoteEntityView view)
    {
        if (!_departed.TryTake(networkId, out view))
        {
            return false;
        }

        this.Target.ReleaseIfLocked(networkId);
        _dying.Add(in view);
        return true;
    }

    /// <summary>Gets how a monster that just left last looked, for a hit that comes after it.</summary>
    public bool TryFindDeparted(ulong networkId, out RemoteEntityView view) => _departed.TryPeek(networkId, out view);

    /// <summary>Takes one frame of the deaths and of those just gone.</summary>
    public void Advance(float seconds)
    {
        _dying.Advance(seconds);
        _departed.Advance(seconds);
    }

    /// <summary>Copies the monsters that are playing their death.</summary>
    public int CopyDyingTo(Span<DyingMonsterView> destination) => _dying.CopyTo(destination);

    /// <summary>Gets how often every figure was forgotten.</summary>
    public int TimesForgotten { get; private set; }

    /// <summary>Forgets every figure, death and departure, and the target (a lost connection, another world).</summary>
    public void ForgetEverybody()
    {
        this.TimesForgotten++;
        _figures.Clear();
        this.ForgetAllButTheFigures(ownNetworkId: 0UL);
    }

    /// <summary>
    /// Forgets all but the figures already announced, which may have come before the reply that says their world: the own
    /// hero among them, the deaths, the departures and the target.
    /// </summary>
    public void ForgetAllButTheFigures(ulong ownNetworkId)
    {
        _ = _figures.Remove(ownNetworkId);
        _dying.Clear();
        _departed.Clear();
        this.Target.ReleaseLocked();
        this.Changed();
    }
}
