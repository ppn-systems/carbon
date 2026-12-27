// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.World.Actors;

namespace Carbon.Desktop.Rendering.World;

/// <summary>
/// Remembers when each drop on the ground was first seen and whether it was thrown there just now, so loot that falls
/// from a fight arcs and bounces while loot that was lying in a chunk as it loaded just lies. Purely presentational:
/// fixed tables, no allocation per frame, nothing read from or sent to the server.
/// </summary>
internal sealed class LootDropTracker
{
    /// <summary>Drops that can be remembered at once; more simply lie still.</summary>
    public const int Capacity = 128;

    /// <summary>A drop first seen this soon after a monster died beside it was dropped by it.</summary>
    public const float DeathWindowSeconds = 1f;

    /// <summary>How close to the dead monster such a drop lies, in world units.</summary>
    public const float DeathNearness = 48f;

    /// <summary>A drop first seen this close to the player, in a world already loaded, was just let go.</summary>
    public const float PlayerNearness = 200f;

    /// <summary>How long after the first frame of a world what is near the player counts as already lying there.</summary>
    public const float LoadingSeconds = 1.5f;

    /// <summary>
    /// How long a thrown drop stays unseen after it arrives: it can reach the client a few frames before the blow that threw
    /// it does.
    /// </summary>
    public const float ArrivalGraceSeconds = 0.15f;

    private const int MaxDeaths = 16;

    private readonly ulong[] _ids = new ulong[Capacity];
    private readonly float[] _firstSeen = new float[Capacity];
    private readonly bool[] _thrown = new bool[Capacity];
    private readonly bool[] _seen = new bool[Capacity];
    private readonly float[] _arrived = new float[Capacity];
    private readonly Vector2[] _at = new Vector2[Capacity];
    private readonly Vector2[] _deathAt = new Vector2[MaxDeaths];
    private readonly ulong[] _deathIds = new ulong[MaxDeaths];
    private readonly float[] _deathTimes = new float[MaxDeaths];
    private readonly float[] _deathNoted = new float[MaxDeaths];
    private int _nextDeath;
    private float _since = float.NaN;
    private float _now;
    private Vector2 _lastPlayer;
    private bool _overflowed;

    /// <summary>Forgets everything, as on entering another world.</summary>
    public void Reset()
    {
        Array.Clear(_ids);
        Array.Clear(_deathIds);
        _since = float.NaN;
        _overflowed = false;
    }

    /// <summary>
    /// Notes a monster dying at <paramref name="position"/> that lies there at <paramref name="landsAt"/>; repeated notes of
    /// the same one change nothing, except that a time not yet known (infinity: the blade is still on its way) is replaced
    /// by the one that is. What it dropped is held until then (see <see cref="IsHeld"/>).
    /// </summary>
    public void NoteDeath(ulong networkId, Vector2 position, float landsAt)
    {
        int known = Array.IndexOf(_deathIds, networkId);
        if (known >= 0 && float.IsPositiveInfinity(_deathTimes[known]))
        {
            if (!float.IsPositiveInfinity(landsAt))
            {
                _deathTimes[known] = landsAt;
                this.Release(_deathAt[known], landsAt);
            }

            return;
        }

        // A tile felled again long after counts as new.
        if (known >= 0 && _now - _deathTimes[known] <= DeathWindowSeconds)
        {
            return;
        }

        int at = known >= 0 ? known : _nextDeath;
        _nextDeath = known >= 0 ? _nextDeath : (_nextDeath + 1) % MaxDeaths;
        // A note that gives way while its landing is unknown lets go of what it held.
        if (float.IsPositiveInfinity(_deathTimes[at]))
        {
            this.Release(_deathAt[at], _now);
        }

        _deathNoted[at] = float.NaN;
        _deathIds[at] = networkId;
        _deathAt[at] = position;
        _deathTimes[at] = landsAt;
        this.HoldWhatArrivedFirst(position, landsAt);
    }

    // A landing nobody told: taken as landed now. It is counted from the first frame that finds it waiting.
    private void EndUnansweredWaits(float time)
    {
        for (int i = 0; i < MaxDeaths; i++)
        {
            if (!float.IsPositiveInfinity(_deathTimes[i]))
            {
                continue;
            }

            if (float.IsNaN(_deathNoted[i]))
            {
                _deathNoted[i] = time;
            }
            else if (time - _deathNoted[i] >= HeroAttackTiming.MaxHeldSeconds)
            {
                _deathTimes[i] = time;
                this.Release(_deathAt[i], time);
            }
        }
    }

    private void Release(Vector2 position, float landsAt)
    {
        for (int slot = 0; slot < Capacity; slot++)
        {
            if (_ids[slot] != 0UL && float.IsPositiveInfinity(_firstSeen[slot]) &&
                Vector2.DistanceSquared(_at[slot], position) <= DeathNearness * DeathNearness)
            {
                _firstSeen[slot] = landsAt;
            }
        }
    }

    // The drop can reach the client a frame before the blow or the death that threw it is known here.
    private void HoldWhatArrivedFirst(Vector2 position, float landsAt)
    {
        for (int slot = 0; slot < Capacity; slot++)
        {
            if (_ids[slot] != 0UL && landsAt > _now && _now - _arrived[slot] is >= 0f and <= HeroAttackTiming.MaxContactSeconds &&
                Vector2.DistanceSquared(_at[slot], position) <= DeathNearness * DeathNearness)
            {
                _thrown[slot] = true;
                _firstSeen[slot] = landsAt;
            }
        }
    }

    /// <summary>Takes this frame's drops: remembers the new ones and forgets those that are gone.</summary>
    public void Observe(IReadOnlyList<RemoteEntityView> remotes, Vector2 playerPos, float time)
    {
        // A new world, or a jump across this one: what comes into view now was already lying there.
        if (float.IsNaN(_since) || Vector2.DistanceSquared(playerPos, _lastPlayer) > PlayerNearness * PlayerNearness)
        {
            _since = time;
        }

        _lastPlayer = playerPos;
        _now = time;
        this.EndUnansweredWaits(time);

        // A drop that found the table full may be an old one by the time a slot frees.
        bool wasFull = _overflowed;
        _overflowed = false;
        Array.Clear(_seen);
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView remote = remotes[i];
            if (remote.Kind != EntityKind.LootDrop)
            {
                continue;
            }

            int slot = Array.IndexOf(_ids, remote.NetworkId);
            if (slot < 0)
            {
                slot = Array.IndexOf(_ids, 0UL);
                if (slot < 0)
                {
                    _overflowed = true;
                    continue;
                }

                _ids[slot] = remote.NetworkId;
                _at[slot] = remote.Position;
                _thrown[slot] = this.WasThrown(remote.Position, playerPos, time, wasFull, out float landsAt, out bool known);
                _arrived[slot] = time;

                // What no known blow or death threw yet may be told of a moment later: its arc waits for that.
                _firstSeen[slot] = !_thrown[slot] ? time : known ? MathF.Max(time, landsAt) : time + ArrivalGraceSeconds;
            }

            _seen[slot] = true;
        }

        for (int slot = 0; slot < Capacity; slot++)
        {
            if (!_seen[slot])
            {
                _ids[slot] = 0UL;
            }
        }
    }

    /// <summary>Where the drop is in its fall; one that was not seen being thrown lies still.</summary>
    public LootPose Pose(ulong networkId, float time, bool reduceMotion)
    {
        int slot = Array.IndexOf(_ids, networkId);
        return slot < 0 || !_thrown[slot] || reduceMotion
            ? LootPose.Lying
            : LootMotion.Sample(time - _firstSeen[slot], ((networkId * 2654435761UL) & 0x100UL) == 0UL ? -1f : 1f);
    }

    /// <summary>
    /// Whether a drop is not to be shown yet: what dropped it has not met the ground, or it arrived too short a while ago
    /// for that to be known. It can be picked up already.
    /// </summary>
    public bool IsHeld(ulong networkId)
    {
        int slot = Array.IndexOf(_ids, networkId);
        return slot >= 0 && _firstSeen[slot] > _now;
    }

    private bool WasThrown(Vector2 position, Vector2 playerPos, float time, bool wasFull, out float landsAt, out bool known)
    {
        landsAt = time;
        known = false;
        for (int i = 0; i < MaxDeaths; i++)
        {
            if (_deathIds[i] != 0UL && time - _deathTimes[i] <= DeathWindowSeconds && Vector2.DistanceSquared(position, _deathAt[i]) <= DeathNearness * DeathNearness)
            {
                landsAt = _deathTimes[i];
                known = true;
                return true;
            }
        }

        return !wasFull && time - _since >= LoadingSeconds && Vector2.DistanceSquared(position, playerPos) <= PlayerNearness * PlayerNearness;
    }
}
