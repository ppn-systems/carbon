// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Rift.Rewards;
using Carbon.Application.World.Rift.Runs;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>What the members are told of a run. Call under the rift world's lock.</summary>
internal sealed class RiftReports(OutboundTickBuffer outbound, WorldTicks ticks)
{
    /// <summary>Sends each member who is here the run's state when it changed for them.</summary>
    public void Push(RiftRun run)
    {
        for (int i = 0; i < run.Members.Length; i++)
        {
            RiftMember member = run.Members[i];
            if (member.IsGone || member.ConnectionId == 0UL)
            {
                continue;
            }

            RiftStatusSnapshot status = this.Status(run, i);
            if (status != member.LastSent)
            {
                member.LastSent = status;
                outbound.Pending.RiftStatuses.Add((member.ConnectionId, status));
            }
        }
    }

    public void Ended(RiftRun run, RiftMember member, RiftEndReason reason, RiftReward reward)
    {
        if (member.ConnectionId != 0UL)
        {
            outbound.Pending.RiftStatuses.Add((member.ConnectionId, this.Status(run, Array.IndexOf(run.Members, member)) with
            {
                Phase = RiftPhase.Ended,
                EndReason = reason,
                Gold = reward.Gold,
                Shards = (byte)Math.Min(reward.Shards, byte.MaxValue),
                Scrolls = (byte)reward.Scrolls,
                ItemsMailed = reward.Mailed,
                RespawnSeconds = 0,
            }));
        }
    }

    private RiftStatusSnapshot Status(RiftRun run, int self)
    {
        int down = 0;
        int away = 0;
        for (int i = 0; i < run.Members.Length; i++)
        {
            down |= run.Members[i].RespawnTick != 0UL && !run.Members[i].IsGone ? 1 << i : 0;
            away |= run.Members[i].IsGone || run.Members[i].ConnectionId == 0UL ? 1 << i : 0;
        }

        return new RiftStatusSnapshot
        {
            Status = OpStatus.Ok,
            Phase = RiftPhase.Run,
            Tier = (byte)run.Tier,
            Level = (byte)RiftRules.LevelOf(run.Tier),
            FirstModifier = run.First,
            SecondModifier = run.Second,
            Room = (byte)(run.NamedRoom + 1),
            MonstersLeft = (byte)Math.Min(run.MonstersLeft, byte.MaxValue),
            SecondsLeft = (ushort)Math.Min(ticks.SecondsUp(run.TicksLeft(ticks.Now)), ushort.MaxValue),
            SelfIndex = (byte)self,
            MemberCount = (byte)run.Members.Length,
            DownMask = (byte)down,
            AwayMask = (byte)away,
            RespawnSeconds = (byte)Math.Min(ticks.SecondsUntil(run.Members[self].RespawnTick), byte.MaxValue),
            Member0 = run.Members[0].Name,
            Member1 = run.Members.Length > 1 ? run.Members[1].Name : null,
            Member2 = run.Members.Length > 2 ? run.Members[2].Name : null,
            Member3 = run.Members.Length > 3 ? run.Members[3].Name : null,
        };
    }
}
