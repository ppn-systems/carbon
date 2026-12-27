// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;
using static Carbon.Host.Tests.Fakes.SocialDesk;

namespace Carbon.Host.Tests;

/// <summary>A guild vault that cannot be asked leaves the guild as it is and says so (ADR-085).</summary>
public sealed class GuildStoreFailureTests
{
    [Theory]
    [InlineData(GuildAction.Leave)]
    [InlineData(GuildAction.Disband)]
    public async Task EmptyingAGuild_WithAVaultThatCannotBeAsked_ChangesNothingAndAnswers(GuildAction action)
    {
        IGuildVaultStore vault = Substitute.For<IGuildVaultStore>();
        _ = vault.HasItemsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("the store is down"));
        SocialDesk desk = new SocialDesk(vault: vault).EnterAll();
        await desk.Social.Requests.GuildAsync(Ann, GuildAction.Create, null, "Knights", "KN").ConfigureAwait(true);

        await desk.Social.Requests.GuildAsync(Ann, action, null).ConfigureAwait(true);

        desk.Sink.NoticesTo(Ann).Should().EndWith(SystemNoticeKind.GuildStoreFailed);
        desk.Social.GuildCount.Should().Be(1);
    }
}
