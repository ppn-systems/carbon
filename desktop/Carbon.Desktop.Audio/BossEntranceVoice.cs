// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;

namespace Carbon.Desktop.Audio;

/// <summary>
/// What a boss is heard doing at its turning points (ADR-134): it roars when its entrance comes to it, and when it falls
/// into its next phase. Fixed storage, no allocation.
/// </summary>
internal sealed class BossEntranceVoice(GameAudio audio)
{
    private const float RoarWindowSeconds = 0.5f;
    private const int Remembered = 8;

    private readonly BossPhaseWatch _phases = new();
    private readonly ulong[] _roared = new ulong[Remembered];
    private int _next;

    /// <summary>Gets whether <paramref name="boss"/> arrives in sight, so that its first wound brings no roar.</summary>
    public static bool Arrived(in RemoteEntityView boss) => float.IsFinite(boss.ArrivalSeconds);

    /// <summary>Takes one living boss in view; <paramref name="near"/> says whether it is close enough to be heard.</summary>
    public void Observe(in RemoteEntityView boss, Vector2 at, bool near)
    {
        bool passed = _phases.Passes(boss.NetworkId, boss.CurrentHealth / boss.MaxHealth, out bool rage);
        bool enters = boss.ArrivalSeconds >= ArrivalBeats.RoarSeconds && boss.ArrivalSeconds < ArrivalBeats.RoarSeconds + RoarWindowSeconds &&
            Array.IndexOf(_roared, boss.NetworkId) < 0;
        if (enters)
        {
            _roared[_next] = boss.NetworkId;
            _next = (_next + 1) % Remembered;
        }

        if (near && (enters || passed))
        {
            audio.PlayAt(passed && rage ? AudioCueIds.BossEnrage : AudioCueIds.BossRoar, at);
        }
    }
}
