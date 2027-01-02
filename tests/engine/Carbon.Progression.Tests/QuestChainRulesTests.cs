// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

public sealed class QuestChainRulesTests
{
    private static readonly QuestCatalog s_chain = QuestCatalog.LoadFromJson(
        """
        {"version":1,"quests":[
          {"id":"hunt","chapter":1,"kind":"Kill","target":"wild_slime","count":5,"recommendedLevel":1},
          {"id":"talk","chapter":1,"kind":"Talk","target":"elder","recommendedLevel":1},
          {"id":"together","chapter":1,"kind":"WorldBoss","recommendedLevel":1}]}
        """);

    public enum Stand
    {
        NotAccepted,
        Accepted,
        Met,
        ChainOver,
    }

    private static CharacterQuest At(int index, Stand stand) => stand switch
    {
        Stand.NotAccepted => new CharacterQuest(index, false, 0L, false),
        Stand.Accepted => new CharacterQuest(index, true, 1L, false),
        Stand.Met => new CharacterQuest(index, true, 5L, false),
        Stand.ChainOver or _ => new CharacterQuest(s_chain.Count, false, 0L, false),
    };

    [Theory]
    [InlineData(0, Stand.NotAccepted, QuestVerdict.Allowed, QuestVerdict.NotAccepted, QuestVerdict.NotSkippable)]
    [InlineData(0, Stand.Accepted, QuestVerdict.AlreadyAccepted, QuestVerdict.GoalNotMet, QuestVerdict.NotSkippable)]
    [InlineData(0, Stand.Met, QuestVerdict.AlreadyAccepted, QuestVerdict.Allowed, QuestVerdict.NotSkippable)]
    [InlineData(0, Stand.ChainOver, QuestVerdict.ChainOver, QuestVerdict.NotAccepted, QuestVerdict.ChainOver)]
    [InlineData(2, Stand.NotAccepted, QuestVerdict.Allowed, QuestVerdict.NotAccepted, QuestVerdict.Allowed)]
    [InlineData(2, Stand.Accepted, QuestVerdict.AlreadyAccepted, QuestVerdict.Allowed, QuestVerdict.Allowed)]
    public void Requests_AgainstEveryStanding(int index, Stand stand, QuestVerdict accept, QuestVerdict turnIn, QuestVerdict skip)
    {
        CharacterQuest quest = At(index, stand);

        QuestChainRules.MayAccept(s_chain, in quest).Should().Be(accept);
        QuestChainRules.MayTurnIn(s_chain, in quest, besideNpc: false).Should().Be(turnIn);
        QuestChainRules.MaySkip(s_chain, in quest).Should().Be(skip);
    }

    [Theory]
    [InlineData(false, QuestVerdict.NotBesideNpc)]
    [InlineData(true, QuestVerdict.Allowed)]
    public void TurnIn_OfATalkQuest_IsByItsNpc(bool beside, QuestVerdict verdict)
    {
        CharacterQuest quest = At(1, Stand.Accepted);

        QuestChainRules.MayTurnIn(s_chain, in quest, beside).Should().Be(verdict);
    }

    [Fact]
    public void Place_OfferedFoundAcceptedAdvancedTrackedAndPassedOn()
    {
        CharacterQuest offered = CharacterQuest.Offered(s_chain, 0, hidden: true);
        offered.Should().Be(new CharacterQuest(0, false, 0L, true, "hunt"));
        CharacterQuest.Offered(s_chain, s_chain.Count, hidden: false).QuestId.Should().BeNull();

        new CharacterQuest(0, true, 2L, false, "talk").FoundIn(s_chain).Should().Be(new CharacterQuest(1, true, 2L, false, "talk"));
        new CharacterQuest(1, true, 2L, true, "gone").FoundIn(s_chain).Should().Be(new CharacterQuest(1, false, 0L, true, "talk"));
        new CharacterQuest(9, false, 0L, false).FoundIn(s_chain).Should().Be(new CharacterQuest(3, false, 0L, false));

        CharacterQuest taken = offered.Accept(s_chain);
        taken.Should().Be(new CharacterQuest(0, true, 0L, true, "hunt"));

        CharacterQuest three = taken.Advance(3L, 5, out bool ready);
        three.Progress.Should().Be(3L);
        ready.Should().BeFalse();
        three.Advance(2L, 5, out ready).Should().Be(three, "progress never goes down");
        ready.Should().BeFalse();
        CharacterQuest full = three.Advance(9L, 5, out ready);
        full.Progress.Should().Be(5L, "never past the count");
        ready.Should().BeTrue();
        full.Advance(9L, 5, out ready).Should().Be(full);
        ready.Should().BeFalse("it was ready already");

        full.Track(tracked: true).Hidden.Should().BeFalse();
        full.PassOn(s_chain).Should().Be(new CharacterQuest(1, false, 0L, true, "talk"));
    }
}
