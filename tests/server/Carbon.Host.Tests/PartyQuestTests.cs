// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Progression.Quests;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-101 D6 with ADR-107: a kill credited to a near member counts for that member's quest too.</summary>
public sealed class PartyQuestTests
{
    [Fact]
    public async Task Kill_InAParty_CountsForTheQuestOfEveryNearMember()
    {
        using PartyFixture game = await PartyFixture.CreateAsync();
        ulong[] party = await game.PartyAsync("An", "Binh", "Chi");
        int hunt = 0;
        while (QuestCatalog.Embedded[hunt].Id != "first_hunt")
        {
            hunt++;
        }

        foreach (ulong member in party)
        {
            game.Game.Player(member).Quest = new CharacterQuest(hunt, true, 0L, false);
        }

        game.Game.Place(party[2], game.Game.Position(party[0]) + new Vector2(40f * 32f, 0f));

        game.Kill(party[0], 1_000UL);

        game.Game.Player(party[0]).Quest.Progress.Should().Be(1L, "the killer is counted once");
        game.Game.Player(party[1]).Quest.Progress.Should().Be(1L, "a near member shares the kill");
        game.Game.Player(party[2]).Quest.Progress.Should().Be(0L, "too far away to share");
    }
}
