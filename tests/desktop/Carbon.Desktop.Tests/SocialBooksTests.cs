// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends.S2C;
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
    public void Column_At_ShortOrMissing_GivesTheFallback()
    {
        Column.At<byte>([7], 0, 255).Should().Be(7);
        Column.At<byte>([7], 1, 255).Should().Be(255);
        Column.At<byte>(null, 0, 255).Should().Be(255);
    }

    [Fact]
    public void FriendBook_After_Stranger_GivesNothing()
    {
        FriendEntry[] current = [new FriendEntry("ana", false, 10UL, 1, 5L)];

        using FriendPresenceChangedEvent news = new() { Name = "bo", Online = true };

        FriendBook.After(current, news).Should().BeNull();
    }

    [Fact]
    public void FriendBook_After_FriendCameOnline_PutsThemFirstAndKeepsAnUnsentPower()
    {
        FriendEntry[] current = [new FriendEntry("ana", false, 10UL, 1, 5L), new FriendEntry("bo", false, 20UL, 2, 6L)];

        using FriendPresenceChangedEvent news = new() { Name = "BO", Online = true, ClassId = 3 };

        FriendEntry[]? after = FriendBook.After(current, news);

        after.Should().Equal(new FriendEntry("bo", true, 20UL, 3, 0L), new FriendEntry("ana", false, 10UL, 1, 5L));
        current[0].Name.Should().Be("ana", "the list already published is not changed");
    }

    [Fact]
    public void GuildBook_Applications_ShortColumns_ReadAsUnknown()
    {
        using GuildApplicationsChangedEvent news = new() { ApplicantNames = ["ana"] };

        GuildApplicationEntry[] entries = GuildBook.Applications(news);

        entries.Should().Equal(new GuildApplicationEntry("ana", HeroAtLeast, 255, false, 0L));
    }

    [Fact]
    public void GuildTags_Take_EmptyTagRemovesAndReplaceForgetsTheRest()
    {
        GuildTags tags = new();
        using GuildTagsChangedEvent both = new() { Names = ["ana", "bo"], Tags = ["AA", "BB"] };
        using GuildTagsChangedEvent removal = new() { Names = ["ana"], Tags = [string.Empty] };
        using GuildTagsChangedEvent replacement = new() { Names = ["cy"], Tags = ["CC"], Replace = true };

        tags.TakeLocked(both);
        tags.OfLocked("ANA").Should().Be("AA");

        tags.TakeLocked(removal);
        tags.OfLocked("ana").Should().BeEmpty();
        tags.OfLocked("bo").Should().Be("BB");

        tags.TakeLocked(replacement);
        tags.OfLocked("bo").Should().BeEmpty();
        tags.OfLocked("cy").Should().Be("CC");
    }

    private static ulong HeroAtLeast => Carbon.Desktop.Networking.Player.HeroVitals.AtLeast(0UL);
}
