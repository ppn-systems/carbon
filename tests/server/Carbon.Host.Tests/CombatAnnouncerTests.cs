// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CombatAnnouncerTests
{
    private const ulong Viewer = 77UL;

    [Fact]
    public void QueueSkillCast_PlayersNearby_BroadcastsTheCastAimedSixtyFourPixelsOut()
    {
        Announcing h = new(nearby: true);

        h.Announcer.QueueSkillCast(new Vector2(10f, 20f), Vector2.UnitY, 900UL, 3);

        OutboundSkillCast cast = h.Outbound.Pending.SkillCasts.Should().ContainSingle().Subject;
        (cast.AimX, cast.AimY).Should().Be((10f, 84f));
        h.Outbound.Pending.Recipients[cast.RecipientsOffset].Should().Be(Viewer);
    }

    [Fact]
    public void QueueCombatHit_NobodyNearby_SendsNothing()
    {
        Announcing h = new(nearby: false);

        h.Announcer.QueueCombatHit(Vector2.Zero, 1UL, 2UL, 5f, 10f, false, false);

        h.Outbound.Pending.CombatHits.Should().BeEmpty();
        h.Outbound.Pending.Recipients.Should().BeEmpty();
    }

    private sealed class Announcing
    {
        public Announcing(bool nearby) =>
            this.Announcer = new CombatAnnouncer(this.Outbound, (_, output) =>
            {
                output.Clear();
                if (nearby)
                {
                    output.Add(Viewer);
                }
            });

        public OutboundTickBuffer Outbound { get; } = new();

        public CombatAnnouncer Announcer { get; }
    }
}
