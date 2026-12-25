// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Which way a standing villager looks: at the player who came near enough to talk, after a moment of its own, and south
/// again once they have been gone a while. A walking villager looks where it goes. It only says how the villager is
/// drawn; the server knows nothing of it.
/// </summary>
internal sealed class VillagerGaze
{
    /// <summary>How far beyond the talking reach the player has to be before the villager lets them go.</summary>
    internal const float SlackPx = 32f;

    /// <summary>Seconds beyond that before it looks south again.</summary>
    internal const float ForgetSeconds = 1.6f;

    /// <summary>Shortest and longest time a villager takes to notice the player, in seconds.</summary>
    internal const float NoticeMinSeconds = 0.08f;

    internal const float NoticeMaxSeconds = 0.2f;

    // The speed, squared, above which the actor is drawn walking.
    private const float WalkingSpeedSquared = 9f;

    private static readonly Vector2 s_south = new(0f, 1f);

    private readonly float _noticeSeconds;
    private float _withinSeconds;
    private float _beyondSeconds;
    private bool _watching;
    private Vector2? _look;

    public VillagerGaze(ulong networkId)
    {
        // Fibonacci hashing: neighbouring ids notice at different moments.
        uint hash = (uint)(unchecked(networkId * 0x9E3779B97F4A7C15UL) >> 40);
        _noticeSeconds = NoticeMinSeconds + ((NoticeMaxSeconds - NoticeMinSeconds) * (hash % 1024u / 1023f));
    }

    /// <summary>Gets which way the villager is drawn: its gaze, or <paramref name="heading"/> while it has none.</summary>
    public Vector2 Facing(Vector2 heading) => _look ?? heading;

    /// <summary>Advances by one frame.</summary>
    /// <param name="seconds">Frame time.</param>
    /// <param name="position">Where the villager stands.</param>
    /// <param name="velocity">How fast it moves.</param>
    /// <param name="player">Where the player stands.</param>
    public void Advance(float seconds, Vector2 position, Vector2 velocity, Vector2 player)
    {
        if (velocity.LengthSquared() > WalkingSpeedSquared)
        {
            _watching = false;
            _look = null;
            _withinSeconds = 0f;
            _beyondSeconds = 0f;
            return;
        }

        Vector2 toPlayer = player - position;
        float distance = toPlayer.Length();
        if (distance <= StationReach.NpcPx)
        {
            _beyondSeconds = 0f;
            _withinSeconds += seconds;
            _watching |= _withinSeconds >= _noticeSeconds;
        }
        else
        {
            _withinSeconds = 0f;
            _beyondSeconds = distance > StationReach.NpcPx + SlackPx ? _beyondSeconds + seconds : 0f;
            if (_beyondSeconds >= ForgetSeconds)
            {
                _watching = false;
                _look = s_south;
            }
        }

        if (_watching && distance > 0f)
        {
            _look = toPlayer / distance;
        }
    }
}
