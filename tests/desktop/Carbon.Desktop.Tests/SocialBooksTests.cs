// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the server says about friends and guilds, read into lists without a session.</summary>
public sealed class SocialBooksTests
{
    [Fact]
    public void FriendBook_After_Stranger_GivesNothing()
    {
        FriendEntry[] current = [new FriendEntry("ana", false, 10UL, 1, 5L)];

        using FriendPresenceChangedEvent news = new() { Friend = new FriendWire { Name = "bo", IsOnline = true } };

        FriendBook.After(current, news).Should().BeNull();
    }

    [Fact]
    public void FriendBook_After_FriendCameOnline_PutsThemFirstAndKeepsAnUnsentPower()
    {
        FriendEntry[] current = [new FriendEntry("ana", false, 10UL, 1, 5L), new FriendEntry("bo", false, 20UL, 2, 6L)];

        using FriendPresenceChangedEvent news = new() { Friend = new FriendWire { Name = "BO", IsOnline = true, ClassId = (HeroArchetypeClass)3 } };

        FriendEntry[]? after = FriendBook.After(current, news);

        after.Should().Equal(new FriendEntry("bo", true, 20UL, 3, 0L), new FriendEntry("ana", false, 10UL, 1, 5L));
        current[0].Name.Should().Be("ana", "the list already published is not changed");
    }

    [Fact]
    public void GuildBook_Applications_ARowOfANameAlone_ReadsAsUnknown()
    {
        using GuildApplicationsChangedEvent news = new() { Applicants = [new GuildApplicantWire { Name = "ana", ClassId = (HeroArchetypeClass)255 }] };

        GuildApplicationEntry[] entries = GuildBook.Applications(news);

        entries.Should().Equal(new GuildApplicationEntry("ana", HeroAtLeast, 255, false, 0L));
    }

    [Fact]
    public void GuildTags_Take_EmptyTagRemovesAndReplaceForgetsTheRest()
    {
        GuildTags tags = new();
        using GuildTagsChangedEvent both = new() { Tags = [Tag("ana", "AA"), Tag("bo", "BB")] };
        using GuildTagsChangedEvent removal = new() { Tags = [Tag("ana", string.Empty)] };
        using GuildTagsChangedEvent replacement = new() { Tags = [Tag("cy", "CC")], Replace = true };

        tags.TakeLocked(both);
        tags.OfLocked("ANA").Should().Be("AA");

        tags.TakeLocked(removal);
        tags.OfLocked("ana").Should().BeEmpty();
        tags.OfLocked("bo").Should().Be("BB");

        tags.TakeLocked(replacement);
        tags.OfLocked("bo").Should().BeEmpty();
        tags.OfLocked("cy").Should().Be("CC");
    }

    private static GuildTagWire Tag(string name, string tag) => new() { Name = name, Tag = tag };

    private static ulong HeroAtLeast => Carbon.Desktop.Networking.Core.Entities.HeroVitals.AtLeast(0UL);
}
