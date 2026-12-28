// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Characters;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-204 D1: the owner of a local world may have five heroes; everybody else has one.</summary>
public sealed class HouseholdHeroesTests
{
    public enum Who
    {
        Owner,
        Guest,
        OwnerOfOneLife,
        PlayerOfAServer,
    }

    [Theory]
    [InlineData(Who.Owner, 5)]
    [InlineData(Who.Guest, 1)]
    [InlineData(Who.OwnerOfOneLife, 1)]
    [InlineData(Who.PlayerOfAServer, 1)]
    public async Task CreateCharacter_PastTheLimit_IsRefused(Who who, int allowed)
    {
        (TestAccounts auth, Guid account, List<CharacterRecord> heroes) = await AccountOfAsync(who).ConfigureAwait(true);

        List<bool> answers = [];
        for (int i = 0; i <= allowed; i++)
        {
            CharacterCreateOutcome outcome = await CreateAsync(auth, account, $"hero{i}").ConfigureAwait(true);
            answers.Add(outcome.Succeeded);
        }

        answers.Should().Equal([.. Enumerable.Repeat(true, allowed), false]);
        heroes.Should().HaveCount(allowed);
    }

    [Fact]
    public async Task CreateCharacter_OfTheOwner_MakesEveryHeroAMemberAndOnlyTheFirstTheHead()
    {
        (TestAccounts auth, Guid account, List<CharacterRecord> heroes) = await AccountOfAsync(Who.Owner).ConfigureAwait(true);

        _ = await CreateAsync(auth, account, "first").ConfigureAwait(true);
        _ = await CreateAsync(auth, account, "second").ConfigureAwait(true);

        heroes.Select(h => (h.Flags & CharacterTraits.LaterHero) != 0).Should().Equal(false, true);
        heroes.Select(h => auth.Household.OwnerOf(h.Id)).Distinct().Should().ContainSingle();
    }

    [Fact]
    public async Task CreateCharacter_OfAGuest_LeavesThemAStranger()
    {
        (TestAccounts auth, Guid account, List<CharacterRecord> heroes) = await AccountOfAsync(Who.Guest).ConfigureAwait(true);

        _ = await CreateAsync(auth, account, "friend").ConfigureAwait(true);

        auth.Household.Includes(heroes[0].Id).Should().BeFalse();
    }

    [Fact]
    public void LastPlayedFirst_PutsTheHeroPlayedLastAheadOfTheNamesBeforeIt()
    {
        CharacterRecord[] heroes = [Played("aaron", 10), Played("zed", 30), Played("mira", 20), Played("Bram", 0), Played("anh", 0)];

        Array.Sort(heroes, HeroOrder.LastPlayedFirst);

        heroes.Select(h => h.Name).Should().Equal("zed", "mira", "aaron", "anh", "Bram");
    }

    private static CharacterRecord Played(string name, long at) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 100UL, default, 0f, 0f, 1f, 1f, 0, [], DateTimeOffset.UnixEpoch, LastOnlineUtcMs: at);

    private static Task<CharacterCreateOutcome> CreateAsync(TestAccounts auth, Guid account, string name) =>
        auth.Characters.CreateCharacterAsync(account, name, TestLooks.Human, 0f, 0f);

    private static async Task<(TestAccounts Auth, Guid Account, List<CharacterRecord> Heroes)> AccountOfAsync(Who who)
    {
        List<CharacterRecord> heroes = [];
        ICharacterStore characters = Substitute.For<ICharacterStore>();
        characters.ListByAccountAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<IReadOnlyList<CharacterRecord>>([.. heroes]));
        characters.TryCreateAsync(Arg.Any<CharacterRecord>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            heroes.Add(call.Arg<CharacterRecord>());
            return Task.FromResult(true);
        });

        InMemoryAccountStore accounts = new();
        string name = who == Who.Guest ? "friend" : WorldDoor.LocalOwnerName;
        Guid id = Guid.NewGuid();
        _ = await accounts.TryCreateAsync(new AccountRecord(id, name, name, new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, IsBanned: false)).ConfigureAwait(true);
        TestAccounts auth = new(
            accounts,
            characters,
            door: who == Who.PlayerOfAServer ? WorldDoor.Public() : new WorldDoor(localWorld: true),
            oneLife: who == Who.OwnerOfOneLife);
        return (auth, id, heroes);
    }
}
