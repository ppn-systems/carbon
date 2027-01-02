// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Connection;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player;
using Carbon.App.Networking.Player.Activities;
using Carbon.Contracts.Common;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A quest request the server refuses says why, once. The server here refuses a caller that is not signed in.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class RefusalQuestTests
{
    [Fact]
    public async Task ARejectedHandIn_GivesOneNotice()
    {
        RefusingHost host = await RefusingHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = new(null, (_, _) => { }, (_, _) => { }, _ => { }, new ManualClock(), CancellationToken.None);
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", host.TcpPort, static () => { }, CancellationToken.None).ConfigureAwait(true);
        SessionFeedback feedback = new(new Lock());
        ReplicatedWorld world = new();
        QuestSession quests = new(Outbox.Over(tcp), new SyncedQuestCatalog(), new SyncedNpcCatalog(), feedback, world, new LocalAvatar(world));

        quests.TryTurnIn(7UL, 0).Should().BeTrue();

        await Eventually.UntilAsync(() => Notices(feedback).Length > 0, "the server refuses the hand-in").ConfigureAwait(true);
        Notices(feedback).Should().Equal(HudNotice.Warning(GameText.Get("quest.error_refused")));
    }

    [Fact]
    public void RefusalKey_TooFast_IsTheRateLimitLine() =>
        QuestSession.RefusalKey(OpStatus.RateLimited, "quest.error_refused").Should().Be("net.rate_limited");

    private static HudNotice[] Notices(SessionFeedback feedback)
    {
        lock (feedback.Gate)
        {
            return [.. feedback.Notices];
        }
    }
}
