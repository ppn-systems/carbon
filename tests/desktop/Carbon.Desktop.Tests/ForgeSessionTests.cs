// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Session;
using Carbon.Testing;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using System.Threading.Tasks;
using System.Reflection;
using System.Collections.Generic;
using System;
using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the forge and enchant result state that used to live in <c>MultiplayerSession</c>.</summary>
public sealed class ForgeSessionTests : IAsyncDisposable
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly MultiplayerSession _client = new(new ServerOptions(), new PathOptions());

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void ApplyForgeReply_Ok_StartsPulseRecordsOutcomeAndBumpsSerial()
    {
        ForgeResults forge = this.Results;

        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 4, protectionConsumed: false);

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

        forge.ApplyForgeReply(OpStatus.Conflict, EnhancementOutcome.Destroyed, 7, 0, protectionConsumed: false);

        forge.FeedbackTimer.Should().Be(0f, "a refusal is a notification only");
        forge.LastOutcome.Should().Be(EnhancementOutcome.None);
        forge.ForgeResultSerial.Should().Be(0U);
        this.Notices().Should().ContainSingle(notice => notice.Text == GameText.Get("forge.missing_costs"));
    }

    [Fact]
    public void TickLocked_RunsPulseDownToZero()
    {
        ForgeResults forge = this.Results;
        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.NoChange, 7, 3, protectionConsumed: true);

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
        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 5, protectionConsumed: false);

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
        Lock gate = ((ReplicatedWorld)typeof(MultiplayerSession).GetField("_world", Private)!.GetValue(_client)!).Gate;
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
        Task reply = Task.Run(() => forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 4, protectionConsumed: false));

        Func<Task> early = () => reply.WaitAsync(TimeSpan.FromMilliseconds(200));
        _ = await early.Should().ThrowAsync<TimeoutException>("the result and what is said of it change under the world lock").ConfigureAwait(true);
        forge.ForgeResultSerial.Should().Be(0U);

        release.Set();
        await Eventually.CompletesAsync(Task.WhenAll(frame, reply), "the frame and the reply end once the frame is released").ConfigureAwait(true);
        forge.ForgeResultSerial.Should().Be(1U);
    }

    private ForgeResults Results => (ForgeResults)typeof(MultiplayerSession).GetField("_forgeResults", Private)!.GetValue(_client)!;

    private List<HudNotice> Notices()
    {
        List<HudNotice> notices = [];
        _client.DrainHudNotifications(notices);
        return notices;
    }
}
