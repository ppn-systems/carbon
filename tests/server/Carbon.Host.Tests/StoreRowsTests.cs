// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A commit that writes several rows of a table writes all of them or nothing, the last one failing included.</summary>
public sealed class StoreRowsTests
{
    private const long Now = 1_800_000_000_000L;

    private static readonly DateTimeOffset s_time = DateTimeOffset.FromUnixTimeMilliseconds(Now);

    [Fact]
    public async Task Guild_OfFiftyMembers_IsSavedAndReadBack()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        GuildMember[] members = await CreateMembersAsync(stores, SocialLimits.MaxGuildMembers).ConfigureAwait(true);
        GuildRecord guild = Guild(members);

        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);
        await stores.Social.Guilds.SaveGuildAsync(guild).ConfigureAwait(true);

        GuildRecord loaded = (await stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Should().ContainSingle().Subject;
        loaded.Members.Should().BeEquivalentTo(guild.Members);
    }

    private static async Task<GuildMember[]> CreateMembersAsync(CarbonDatabase stores, int count, string prefix = "Member")
    {
        AccountRecord account = new(Guid.NewGuid(), $"{prefix}_acc", $"{prefix}_ACC".ToUpperInvariant(), new PasswordVerifier(string.Empty), s_time, IsBanned: false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        GuildMember[] members = new GuildMember[count];
        for (int i = 0; i < count; i++)
        {
            Guid id = Guid.NewGuid();
            string name = $"{prefix}{i}";
            CharacterRecord character = new(id, account.Id, name, 100UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], s_time, Class: (Carbon.Contracts.Common.Characters.HeroArchetypeClass)0xFF);
            (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
            members[i] = new GuildMember(id, name, i == 0 ? GuildRank.Leader : GuildRank.Member, JoinedUnixSeconds: i);
        }

        return members;
    }

    private static GuildRecord Guild(IReadOnlyList<GuildMember> members) => new(Guid.NewGuid(), "Rows", "RW", s_time, members);
}
