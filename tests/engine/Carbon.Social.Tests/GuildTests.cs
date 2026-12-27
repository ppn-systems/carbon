// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Social.Tests;

/// <summary>What a guild does with its own members, for every rank of the one who asks and of the one it is about.</summary>
public sealed class GuildTests
{
    private const GuildRank Outsider = GuildRank.None;

    private static readonly DateTimeOffset s_founded = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly GuildRank[] s_ranks = [Outsider, GuildRank.Member, GuildRank.Officer, GuildRank.Leader];

    public static TheoryData<GuildRank, GuildRank> RankPairs()
    {
        TheoryData<GuildRank, GuildRank> pairs = new();
        foreach (GuildRank actor in s_ranks)
        {
            foreach (GuildRank target in s_ranks)
            {
                pairs.Add(actor, target);
            }
        }

        return pairs;
    }

    [Theory]
    [MemberData(nameof(RankPairs))]
    public void Kick_RemovesOnlyALowerRank_OnBehalfOfAnOfficerOrTheLeader(GuildRank actor, GuildRank target)
    {
        GuildRefusal expected = Outsiders(actor, target)
            ?? (actor >= GuildRank.Officer && actor > target ? GuildRefusal.None : GuildRefusal.NotPermitted);

        Change(actor, target, static (guild, a, b) => guild.Kick(a, b), expected, after: expected == GuildRefusal.None ? null : target);
    }

    [Theory]
    [MemberData(nameof(RankPairs))]
    public void Promote_MakesAMemberAnOfficer_OnBehalfOfTheLeader(GuildRank actor, GuildRank target)
    {
        GuildRefusal expected = Outsiders(actor, target)
            ?? (actor == GuildRank.Leader && target == GuildRank.Member ? GuildRefusal.None : GuildRefusal.NotPermitted);

        Change(actor, target, static (guild, a, b) => guild.Promote(a, b), expected, expected == GuildRefusal.None ? GuildRank.Officer : target);
    }

    [Theory]
    [MemberData(nameof(RankPairs))]
    public void Demote_MakesAnOfficerAMember_OnBehalfOfTheLeader(GuildRank actor, GuildRank target)
    {
        GuildRefusal expected = Outsiders(actor, target)
            ?? (actor == GuildRank.Leader && target == GuildRank.Officer ? GuildRefusal.None : GuildRefusal.NotPermitted);

        Change(actor, target, static (guild, a, b) => guild.Demote(a, b), expected, expected == GuildRefusal.None ? GuildRank.Member : target);
    }

    [Theory]
    [MemberData(nameof(RankPairs))]
    public void HandOverLead_IsTheLeadersToDo_AndLeavesThemAnOfficer(GuildRank actor, GuildRank target)
    {
        GuildRefusal expected = Outsiders(actor, target) ?? (actor == GuildRank.Leader ? GuildRefusal.None : GuildRefusal.NotPermitted);

        (Guild guild, Guid a, Guid _) = Change(
            actor, target, static (g, x, y) => g.HandOverLead(x, y), expected, expected == GuildRefusal.None ? GuildRank.Leader : target);

        guild.RankOf(a).Should().Be(expected == GuildRefusal.None ? GuildRank.Officer : actor);
    }

    [Theory]
    [InlineData(GuildRank.Member)]
    [InlineData(GuildRank.Officer)]
    [InlineData(GuildRank.Leader)]
    public void AMember_AsksNothingOfThemselves(GuildRank rank)
    {
        Guild guild = Guild.Restore(Guid.NewGuid(), "Knights", "KN", s_founded, string.Empty, 0, [Seat("Me", rank)]);
        Guid me = guild.Members[0].CharacterId;

        new[] { guild.Kick(me, me), guild.Promote(me, me), guild.Demote(me, me), guild.HandOverLead(me, me) }
            .Should().AllBeEquivalentTo(GuildRefusal.NotPermitted);
        guild.Members.Should().ContainSingle().Which.Rank.Should().Be(rank);
    }

    [Theory]
    [InlineData(Outsider, 3, GuildRefusal.NotMember, 3)]
    [InlineData(GuildRank.Member, 3, GuildRefusal.None, 2)]
    [InlineData(GuildRank.Officer, 3, GuildRefusal.None, 2)]
    [InlineData(GuildRank.Leader, 3, GuildRefusal.NotPermitted, 3)]
    [InlineData(GuildRank.Member, 1, GuildRefusal.LastMember, 1)]
    [InlineData(GuildRank.Leader, 1, GuildRefusal.LastMember, 1)]
    public void Leave_ByRankAndSize(GuildRank rank, int size, GuildRefusal expected, int left)
    {
        List<GuildMember> members = [.. Enumerable.Range(0, size).Select(i => Seat($"M{i}", GuildRank.Member))];
        if (rank != Outsider)
        {
            members[0] = members[0] with { Rank = rank };
        }

        Guild guild = Guild.Restore(Guid.NewGuid(), "Knights", "KN", s_founded, string.Empty, 0, members);
        Guid leaver = rank == Outsider ? Guid.NewGuid() : members[0].CharacterId;

        guild.Leave(leaver).Should().Be(expected);

        guild.Members.Should().HaveCount(left);
    }

    [Theory]
    [InlineData(Outsider, GuildRefusal.NotMember)]
    [InlineData(GuildRank.Member, GuildRefusal.NotPermitted)]
    [InlineData(GuildRank.Officer, GuildRefusal.None)]
    [InlineData(GuildRank.Leader, GuildRefusal.None)]
    public void SetNotice_IsForOfficersAndTheLeader(GuildRank rank, GuildRefusal expected)
    {
        Guild guild = Guild.Restore(Guid.NewGuid(), "Knights", "KN", s_founded, "Old", 0, [Seat("Me", rank == Outsider ? GuildRank.Leader : rank)]);
        Guid editor = rank == Outsider ? Guid.NewGuid() : guild.Members[0].CharacterId;

        guild.SetNotice(editor, "New").Should().Be(expected);

        guild.Notice.Should().Be(expected == GuildRefusal.None ? "New" : "Old");
    }

    [Fact]
    public void Found_SeatsTheFounderAsLeader()
    {
        Guild guild = Guild.Found(Guid.NewGuid(), "Knights", "KN", s_founded, Seat("Ann", GuildRank.Member));

        guild.Members.Should().ContainSingle().Which.Rank.Should().Be(GuildRank.Leader);
        (guild.Notice, guild.Renown, guild.CreatedUtc).Should().Be((string.Empty, 0, s_founded));
    }

    [Fact]
    public void Join_RefusesAMemberAndAFullGuild_AndChangesNothing()
    {
        Guild guild = Guild.Found(Guid.NewGuid(), "Knights", "KN", s_founded, Seat("Ann", GuildRank.Leader));
        for (int i = 1; i < SocialLimits.MaxGuildMembers; i++)
        {
            guild.IsFull.Should().BeFalse();
            guild.Join(Seat($"M{i}", GuildRank.Member)).Should().Be(GuildRefusal.None);
        }

        guild.IsFull.Should().BeTrue();
        guild.Join(guild.Members[1]).Should().Be(GuildRefusal.AlreadyMember);
        guild.Join(Seat("Late", GuildRank.Member)).Should().Be(GuildRefusal.Full);
        guild.Members.Should().HaveCount(SocialLimits.MaxGuildMembers);
    }

    [Fact]
    public void Restore_KeepsWhatWasSaved_EvenOverTheLimit()
    {
        List<GuildMember> members = [.. Enumerable.Range(0, SocialLimits.MaxGuildMembers + 1).Select(i => Seat($"M{i}", GuildRank.Member))];

        Guild guild = Guild.Restore(Guid.NewGuid(), "Knights", "KN", s_founded, "Hello", 7, members);
        members.Clear();

        guild.Members.Should().HaveCount(SocialLimits.MaxGuildMembers + 1);
        (guild.Notice, guild.Renown).Should().Be(("Hello", 7));
    }

    [Fact]
    public void Refresh_UpdatesWhatAMemberIsShownAs_AndIgnoresAnyoneElse()
    {
        Guild guild = Guild.Found(Guid.NewGuid(), "Knights", "KN", s_founded, Seat("Ann", GuildRank.Leader));
        Guid ann = guild.Members[0].CharacterId;

        guild.Refresh(ann, "Anna", 900UL, 2, 55L);
        guild.Refresh(Guid.NewGuid(), "Nobody", 1UL, 1, 1L);
        guild.AddRenown(5);
        guild.AddRenown(20);

        guild.Members.Should().ContainSingle().Which.Should().Be(new GuildMember(ann, "Anna", GuildRank.Leader, 900UL, 2, 55L, 3L));
        guild.TryGetMember("ANNA", out GuildMember found).Should().BeTrue();
        found.CharacterId.Should().Be(ann);
        guild.Renown.Should().Be(25);
    }

    // Who is not a member can neither ask nor be the object of a change.
    private static GuildRefusal? Outsiders(GuildRank actor, GuildRank target) =>
        actor == Outsider || target == Outsider ? GuildRefusal.NotMember : null;

    /// <summary>Applies a change between two distinct characters and checks the answer and the target's rank after it.</summary>
    private static (Guild Guild, Guid Actor, Guid Target) Change(
        GuildRank actor, GuildRank target, Func<Guild, Guid, Guid, GuildRefusal> change, GuildRefusal expected, GuildRank? after)
    {
        GuildMember a = Seat("Actor", actor);
        GuildMember b = Seat("Target", target);
        List<GuildMember> members = [Seat("Other", GuildRank.Member)];
        members.AddRange(new[] { a, b }.Where(m => m.Rank != Outsider));
        Guild guild = Guild.Restore(Guid.NewGuid(), "Knights", "KN", s_founded, string.Empty, 0, members);

        change(guild, a.CharacterId, b.CharacterId).Should().Be(expected);

        guild.RankOf(b.CharacterId).Should().Be(after ?? Outsider);
        if (expected != GuildRefusal.None)
        {
            guild.Members.Should().Equal(members);
        }

        return (guild, a.CharacterId, b.CharacterId);
    }

    private static GuildMember Seat(string name, GuildRank rank) => new(Guid.NewGuid(), name, rank, JoinedUnixSeconds: 3L);
}
