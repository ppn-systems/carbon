// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;

namespace Carbon.Desktop.Audio.Voices.Combat;

/// <summary>
/// The boss (ADR-134): it roars at its entrance, or else at its first wound, and at each new phase; the nearest wounded one
/// within reach is engaged, and is let go of
/// only farther off than it took hold. Who has roared is remembered until the world changes. Allocation-free after construction.
/// </summary>
internal sealed class BossVoice(GameAudio audio)
{
    /// <summary>Distance (world pixels) at which a wounded boss counts as engaged.</summary>
    public const float EngageDistance = 640f;

    /// <summary>Distance (world pixels) up to which an engaged boss stays engaged.</summary>
    public const float ReleaseDistance = 800f;

    // The blow that kills a boss is presented after the boss has left view, so it is remembered for a moment.
    private const float MemorySeconds = 3f;
    private const float RoarWindowSeconds = 0.5f;
    private const int Remembered = 32;

    private readonly BossPhaseWatch _phases = new();
    private readonly SightMemory _sight = new(Remembered);
    private readonly ulong[] _roared = new ulong[Remembered];
    private int _next;
    private ulong _engaged;
    private ulong _fallen;
    private float _fallenSeconds;

    private ulong _nearest;
    private float _nearestDistance;
    private bool _nearestArrived;
    private Vector2 _nearestPosition;

    /// <summary>Gets a value indicating whether a boss fight is on.</summary>
    public bool Engaged => _engaged != 0;

    /// <summary>Lets the time pass in which a boss that left can still be killed.</summary>
    public void Advance(float dt) => _fallenSeconds = MathF.Max(0f, _fallenSeconds - dt);

    /// <summary>Starts a look at who is in sight.</summary>
    public void Look()
    {
        _sight.Look();
        _nearest = 0;
        _nearestDistance = float.MaxValue;
    }

    /// <summary>Takes one entity in sight; only a living boss is of interest.</summary>
    public void Observe(in RemoteEntityView entity, Vector2 hero)
    {
        if (entity.Kind != EntityKind.Monster || entity.Rank != MonsterRank.Boss || entity.CurrentHealth <= 0f)
        {
            return;
        }

        // A phase it fell into while out of sight is what was already going on (the watch still takes it).
        bool here = _sight.See(entity.NetworkId).Here;
        float distance = Vector2.Distance(entity.Position, hero);
        bool near = distance < EngageDistance;
        this.HearTurningPoint(in entity, near, here);
        bool inReach = near || (entity.NetworkId == _engaged && distance <= ReleaseDistance);
        if (entity.CurrentHealth < entity.MaxHealth && inReach && distance < _nearestDistance)
        {
            _nearest = entity.NetworkId;
            _nearestDistance = distance;
            _nearestPosition = entity.Position;
            _nearestArrived = float.IsFinite(entity.ArrivalSeconds);
        }
    }

    /// <summary>Says which boss is engaged; call it after everybody was observed.</summary>
    public void Settle()
    {
        // A boss seen arriving has roared already; one that was there all along roars at its first wound.
        if (_nearest != 0 && !_nearestArrived && !this.HasRoared(_nearest))
        {
            this.Remember(_nearest);
            audio.PlayAt(AudioCueIds.BossRoar, _nearestPosition);
        }

        _engaged = _nearest;
        if (_nearest != 0)
        {
            _fallen = _nearest;
            _fallenSeconds = MemorySeconds;
        }
    }

    /// <summary>Voices the death of the boss, when <paramref name="networkId"/> was one; says whether it was.</summary>
    public bool Dies(ulong networkId, Vector2 position)
    {
        if (networkId == 0 || networkId != _fallen || _fallenSeconds <= 0f)
        {
            return false;
        }

        audio.PlayAt(AudioCueIds.BossDeath, position);
        _fallen = 0;
        _engaged = 0;
        return true;
    }

    /// <summary>Lets go of the fight and of who was in sight (the link dropped); who has roared stays.</summary>
    public void ForgetSight()
    {
        _engaged = 0;
        _fallen = 0;
        _sight.Forget();
    }

    /// <summary>Ends the fight (the world changed).</summary>
    public void Forget()
    {
        Array.Clear(_roared);
        this.ForgetSight();
    }

    private bool HasRoared(ulong networkId) => Array.IndexOf(_roared, networkId) >= 0;

    private void Remember(ulong networkId)
    {
        _roared[_next] = networkId;
        _next = (_next + 1) % Remembered;
    }

    private void HearTurningPoint(in RemoteEntityView boss, bool near, bool here)
    {
        bool passed = _phases.Passes(boss.NetworkId, boss.CurrentHealth, boss.MaxHealth, out bool rage) && here;
        bool enters = boss.ArrivalSeconds >= ArrivalBeats.RoarSeconds && boss.ArrivalSeconds < ArrivalBeats.RoarSeconds + RoarWindowSeconds &&
            !this.HasRoared(boss.NetworkId);
        if (near && enters)
        {
            this.Remember(boss.NetworkId);
        }

        if (near && (enters || passed))
        {
            audio.PlayAt(WorldSoundCues.BossCue(passed && rage), boss.Position);
        }
    }
}
