// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Core.Companions;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Says whom each standing villager looks at, in this order: the player near enough to talk, after a moment of its own;
/// else a standing neighbour, who looks back and stops when it does; else south. A walking villager looks where it goes,
/// though a short step does not turn its eyes.
/// </summary>
internal sealed class VillagerAttention
{
    /// <summary>How far beyond the talking reach the player has to be before a villager lets them go.</summary>
    internal const float SlackPx = 32f;

    /// <summary>Seconds beyond that before it lets go.</summary>
    internal const float ForgetSeconds = 1.6f;

    /// <summary>A walk shorter than this is a step: eyes stay where they are. A trader's steps are.</summary>
    internal const float StepSeconds = 0.5f;

    /// <summary>The step it keeps watching the player through: longer, so that a smith at work does not turn its back.</summary>
    internal const float WatchingStepSeconds = 1.5f;

    /// <summary>Seconds of standing before it turns to a neighbour or south.</summary>
    internal const float SettleSeconds = 2f;

    /// <summary>How near two villagers stand to notice each other.</summary>
    internal const float NeighbourPx = 80f;

    /// <summary>Shortest and longest a look between neighbours lasts.</summary>
    internal const float MeetingMinSeconds = 4f;

    internal const float MeetingMaxSeconds = 6f;

    /// <summary>After one, neither looks at anyone for this long.</summary>
    internal const float MeetingRestSeconds = 30f;

    // The clock is cut in slots; in each, a pair has one moment from which on it may meet.
    private const double SlotSeconds = 6.0;
    private const float SlotSpreadSeconds = 5f;

    private static readonly Vector2 s_south = new(0f, 1f);

    private readonly List<RemoteEntityState> _free = new();
    private double _now;

    /// <summary>Advances every villager by one frame.</summary>
    /// <param name="seconds">Frame time.</param>
    /// <param name="world">Everybody else in the replicated world.</param>
    /// <param name="player">Where the player stands; <see langword="null"/> while unknown.</param>
    public void Advance(float seconds, EntityRoster world, Vector2? player)
    {
        _now += seconds;
        _free.Clear();
        foreach (RemoteEntityState figure in world)
        {
            RemoteEntityState villager = figure;
            if (villager.Regard is not { } regard)
            {
                continue;
            }

            bool walking = ActorGait.IsDrawnWalking(villager.Motion.Velocity);
            regard.WalkingSeconds = walking ? regard.WalkingSeconds + seconds : 0f;
            regard.StandingSeconds = walking ? 0f : regard.StandingSeconds + seconds;
            if (regard.WalkingSeconds >= (regard.WatchesHero ? WatchingStepSeconds : StepSeconds))
            {
                this.LookAway(regard, world);
                continue;
            }

            if (player is Vector2 hero)
            {
                WatchPlayer(seconds, villager, regard, hero);
            }

            if (regard.WatchesHero)
            {
                this.EndMeeting(regard, world);
                Turn(regard, villager.Motion.Position, player ?? villager.Motion.Position);
            }
            else if (regard.PartnerId != 0UL)
            {
                this.KeepMeeting(villager, regard, world);
            }
            else if (regard.StandingSeconds >= SettleSeconds)
            {
                regard.Look = s_south;
                if (_now >= regard.NextMeetingAt)
                {
                    _free.Add(villager);
                }
            }
        }

        this.StartMeetings();
    }

    private static void WatchPlayer(float seconds, RemoteEntityState villager, VillagerRegard regard, Vector2 player)
    {
        float distance = Vector2.Distance(villager.Motion.Position, player);
        if (distance <= InteractionReach.TalkPx)
        {
            regard.BeyondSeconds = 0f;
            regard.WithinSeconds += seconds;
            regard.WatchesHero |= regard.WithinSeconds >= regard.NoticeSeconds;
            return;
        }

        regard.WithinSeconds = 0f;
        regard.BeyondSeconds = distance > InteractionReach.TalkPx + SlackPx ? regard.BeyondSeconds + seconds : 0f;
        if (regard.BeyondSeconds >= ForgetSeconds)
        {
            regard.WatchesHero = false;
        }
    }

    private static void Turn(VillagerRegard regard, Vector2 from, Vector2 to)
    {
        Vector2 toward = to - from;
        float distance = toward.Length();
        if (distance > 0f)
        {
            regard.Look = toward / distance;
        }
    }

    // Walking off: nobody is watched any more, and whoever looked back stops too.
    private void LookAway(VillagerRegard regard, EntityRoster world)
    {
        this.EndMeeting(regard, world);
        regard.WatchesHero = false;
        regard.WithinSeconds = 0f;
        regard.BeyondSeconds = 0f;
        regard.Look = null;
    }

    private void EndMeeting(VillagerRegard regard, EntityRoster world)
    {
        if (regard.PartnerId == 0UL)
        {
            return;
        }

        if (world.TryGet(regard.PartnerId, out RemoteEntityState? partner) && partner.Regard is { PartnerId: not 0UL } other)
        {
            this.Part(other);
        }

        this.Part(regard);
    }

    // One side of a meeting that is over: it rests from looking and, unless the player has its eyes, faces south.
    private void Part(VillagerRegard regard)
    {
        regard.PartnerId = 0UL;
        regard.NextMeetingAt = _now + MeetingRestSeconds;
        if (!regard.WatchesHero)
        {
            regard.Look = s_south;
        }
    }

    private void KeepMeeting(RemoteEntityState villager, VillagerRegard regard, EntityRoster world)
    {
        if (_now >= regard.MeetingEndsAt || !world.TryGet(regard.PartnerId, out RemoteEntityState? partner))
        {
            this.EndMeeting(regard, world);
            return;
        }

        Turn(regard, villager.Motion.Position, partner.Motion.Position);
    }

    private void StartMeetings()
    {
        long slot = (long)(_now / SlotSeconds);
        double intoSlot = _now - (slot * SlotSeconds);
        for (int i = 0; i < _free.Count; i++)
        {
            RemoteEntityState first = _free[i];
            if (first.Regard!.PartnerId != 0UL)
            {
                continue;
            }

            RemoteEntityState? nearest = null;
            float nearestSquared = NeighbourPx * NeighbourPx;
            for (int j = i + 1; j < _free.Count; j++)
            {
                RemoteEntityState second = _free[j];
                float squared = Vector2.DistanceSquared(first.Motion.Position, second.Motion.Position);
                if (second.Regard!.PartnerId == 0UL && squared <= nearestSquared &&
                    intoSlot >= SlotSpreadSeconds * VillagerChance.Share(first.NetworkId, second.NetworkId, slot))
                {
                    nearest = second;
                    nearestSquared = squared;
                }
            }

            if (nearest is not null)
            {
                this.Meet(first, nearest, slot);
            }
        }
    }

    private void Meet(RemoteEntityState first, RemoteEntityState second, long slot)
    {
        // A second draw, apart from the one that chose the moment.
        double until = _now + MeetingMinSeconds +
            ((MeetingMaxSeconds - MeetingMinSeconds) * VillagerChance.Share(first.NetworkId, second.NetworkId, ~slot));
        first.Regard!.PartnerId = second.NetworkId;
        second.Regard!.PartnerId = first.NetworkId;
        first.Regard.MeetingEndsAt = until;
        second.Regard.MeetingEndsAt = until;
        Turn(first.Regard, first.Motion.Position, second.Motion.Position);
        Turn(second.Regard, second.Motion.Position, first.Motion.Position);
    }
}
