// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// The figure the player has picked out: chosen, moved on to the next hostile one, and let go when it is gone or dead.
/// </summary>
/// <param name="roster">Who is here.</param>
/// <param name="gate">The world lock.</param>
internal sealed class TargetLock(EntityRoster roster, Lock gate)
{
    /// <summary>Gets the chosen figure's network id, 0 for none.</summary>
    public ulong NetworkId { get; private set; }

    /// <summary>Chooses a figure; 0, somebody unknown or somebody without health chooses nobody.</summary>
    public void Choose(ulong networkId)
    {
        lock (gate)
        {
            this.NetworkId = networkId != 0UL && roster.TryGet(networkId, out RemoteEntityState? figure) && !(figure.CurrentHealth <= 0f)
                ? networkId
                : 0UL;
        }
    }

    /// <summary>
    /// Chooses the nearest living monster within <paramref name="maxRange"/> of <paramref name="from"/>, or the one after the
    /// chosen one by distance.
    /// </summary>
    /// <returns>Whether there was one.</returns>
    public bool ChooseNextHostile(Vector2 from, float maxRange)
    {
        float maxDistanceSquared = maxRange * maxRange;
        List<(ulong NetworkId, float DistanceSquared)> candidates = [];

        lock (gate)
        {
            foreach (RemoteEntityState figure in roster)
            {
                if (figure.Kind != EntityKind.Monster || figure.CurrentHealth <= 0f)
                {
                    continue;
                }

                float distanceSquared = Vector2.DistanceSquared(from, figure.Motion.Position);
                if (distanceSquared <= maxDistanceSquared)
                {
                    candidates.Add((figure.NetworkId, distanceSquared));
                }
            }

            if (candidates.Count == 0)
            {
                this.NetworkId = 0UL;
                return false;
            }

            candidates.Sort(static (a, b) => a.DistanceSquared.CompareTo(b.DistanceSquared));
            int chosen = candidates.FindIndex(candidate => candidate.NetworkId == this.NetworkId);
            this.NetworkId = candidates[(chosen + 1) % candidates.Count].NetworkId;
            return true;
        }
    }

    /// <summary>Lets go of a figure that is gone or dead. The caller holds the world lock.</summary>
    public void DropIfLostLocked()
    {
        if (this.NetworkId != 0UL &&
            (!roster.TryGet(this.NetworkId, out RemoteEntityState? figure) || figure.CurrentHealth <= 0f))
        {
            this.NetworkId = 0UL;
        }
    }

    /// <summary>Lets go if <paramref name="networkId"/> is the chosen one. The caller holds the world lock.</summary>
    public void ReleaseIfLocked(ulong networkId)
    {
        if (this.NetworkId == networkId)
        {
            this.NetworkId = 0UL;
        }
    }

    /// <summary>Lets go. The caller holds the world lock.</summary>
    public void ReleaseLocked() => this.NetworkId = 0UL;
}
