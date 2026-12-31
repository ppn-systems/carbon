// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Economy.Crafting;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy.Enchanting;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the forge and enchant result state that used to live in <c>MultiplayerSession</c>.</summary>
public sealed class ForgeSessionTests : IAsyncDisposable
{

    private readonly MultiplayerSession _client = new(new ServerOptions(), new PathOptions());

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void ApplyForgeReply_Ok_StartsPulseRecordsOutcomeAndBumpsSerial()
    {
        ForgeResults forge = this.Results;

        forge.ApplyForgeReply(OpStatus.Ok, Series(EnhancementOutcome.Success, 7, 4, scroll: false));

        forge.FeedbackTimer.Should().Be(1.25f, "a result pulses the anvil frame for 1.25 s");
        forge.LastOutcome.Should().Be(EnhancementOutcome.Success);
        forge.LastNewLevel.Should().Be(4);
        forge.ForgeResultSerial.Should().Be(1U);
        this.Notices().Should().ContainSingle(notice => notice.Text == GameText.Get("forge.note.success") || notice.Tone == NoticeTone.Success);
    }

    [Fact]
    public void ApplyForgeReply_Refused_KeepsStateButStillNotifies()
    {
        ForgeResults forge = this.Results;

        forge.ApplyForgeReply(OpStatus.Conflict, Series(EnhancementOutcome.Destroyed, 7, 0, scroll: false));

        forge.FeedbackTimer.Should().Be(0f, "a refusal is a notification only");
        forge.LastOutcome.Should().Be(EnhancementOutcome.None);
        forge.ForgeResultSerial.Should().Be(0U);
        this.Notices().Should().ContainSingle(notice => notice.Text == GameText.Get("forge.missing_costs"));
    }

    [Fact]
    public void ApplyDrillReply_Refused_StillBumpsSerialAndTellsNoSeries()
    {
        ForgeResults forge = this.Results;
        forge.ApplyDrillReply(OpStatus.Ok, new DrillSeriesView(1, 0, 3, SeriesStop.Reached, 750));

        forge.ApplyDrillReply(OpStatus.RateLimited, DrillSeriesView.None);

        forge.DrillResultSerial.Should().Be(2U, "every answer ends the press");
        forge.LastDrill.Should().Be(DrillSeriesView.None);
        this.Notices().Should().ContainSingle();
    }

    [Fact]
    public void TickLocked_RunsPulseDownToZero()
    {
        ForgeResults forge = this.Results;
        forge.ApplyForgeReply(OpStatus.Ok, Series(EnhancementOutcome.NoChange, 7, 3, scroll: true));

        forge.TickLocked(1f);
        forge.FeedbackTimer.Should().BeApproximately(0.25f, 1e-5f);
        forge.TickLocked(1f);

        forge.FeedbackTimer.Should().Be(0f, "the pulse never goes negative");
        forge.LastOutcome.Should().Be(EnhancementOutcome.NoChange);
    }

    [Fact]
    public void Forget_ClearsPulseOnly_KeepsOutcomeLevelAndSerial()
    {
        ForgeResults forge = this.Results;
        forge.ApplyForgeReply(OpStatus.Ok, Series(EnhancementOutcome.Success, 7, 5, scroll: false));

        forge.Forget();

        forge.FeedbackTimer.Should().Be(0f);
        forge.LastOutcome.Should().Be(EnhancementOutcome.Success, "world entry never cleared the last outcome");
        forge.LastNewLevel.Should().Be(5);
        forge.ForgeResultSerial.Should().Be(1U);
    }

    [Fact]
    public void ApplyEnchantReply_RecordsResultAndBumpsSerialEvenOnRefusal()
    {
        ForgeResults forge = this.Results;
        EnchantOutcomeView refused = new(EnchantError.NotEnoughGold, EnchantAction.Enchant, 3, 0, 0, 0);

        forge.ApplyEnchantReply(refused, OpStatus.Invalid);

        forge.EnchantResultSerial.Should().Be(1U, "the panel shakes on a refusal, so every reply counts");
        forge.LastEnchantResult.Should().Be(refused);
    }

    [Fact]
    public async Task ApplyForgeReply_WhileTheWorldIsLocked_WaitsForIt()
    {
        ForgeResults forge = this.Results;
        Lock gate = _client.Parts.Core.World.Gate;
        using ManualResetEventSlim release = new();
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task frame = Task.Run(() =>
        {
            lock (gate)
            {
                held.SetResult();
                _ = release.Wait(TimeSpan.FromSeconds(30));
            }
        });
        await held.Task.ConfigureAwait(true);
        Task reply = Task.Run(() => forge.ApplyForgeReply(OpStatus.Ok, Series(EnhancementOutcome.Success, 7, 4, scroll: false)));

        Func<Task> early = () => reply.WaitAsync(TimeSpan.FromMilliseconds(200));
        _ = await early.Should().ThrowAsync<TimeoutException>("the result and what is said of it change under the world lock").ConfigureAwait(true);
        forge.ForgeResultSerial.Should().Be(0U);

        release.Set();
        await Eventually.CompletesAsync(Task.WhenAll(frame, reply), "the frame and the reply end once the frame is released").ConfigureAwait(true);
        forge.ForgeResultSerial.Should().Be(1U);
    }

    private ForgeResults Results => _client.Parts.Hero.ForgeResults;

    private List<HudNotice> Notices()
    {
        List<HudNotice> notices = [];
        _client.Events.DrainHudNotifications(notices);
        return notices;
    }

    private static int Before(EnhancementOutcome outcome, int level) =>
        outcome is EnhancementOutcome.Success ? level - 1 : outcome is EnhancementOutcome.Downgrade ? level + 1 : level;

    // One attempt as a reply tells it (ADR-197).
    internal static ForgeSeriesView Series(EnhancementOutcome outcome, byte item, int level, bool scroll) =>
        new(item, 1, (byte)Before(outcome, level), (byte)level, outcome is EnhancementOutcome.Success ? SeriesStop.Reached : SeriesStop.CountUsed, outcome, scroll, 0, 0L, scroll ? 1 : 0, []);
}
