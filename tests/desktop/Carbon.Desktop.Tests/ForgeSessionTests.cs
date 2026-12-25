// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Configuration;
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

    private readonly MultiplayerSession _client = new(new DesktopOptions());

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void ApplyForgeReply_Ok_StartsPulseRecordsOutcomeAndBumpsSerial()
    {
        ForgeSession forge = this.Forge;

        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 4, protectionConsumed: false);

        forge.FeedbackTimer.Should().Be(1.25f, "a result pulses the anvil frame for 1.25 s");
        forge.LastSucceeded.Should().BeTrue();
        forge.LastOutcome.Should().Be(EnhancementOutcome.Success);
        forge.LastNewLevel.Should().Be(4);
        forge.ForgeResultSerial.Should().Be(1U);
        this.Notices().Should().ContainSingle(notice => notice.Text == GameText.Get("forge.note.success") || notice.Tone == NoticeTone.Success);
    }

    [Fact]
    public void ApplyForgeReply_Refused_KeepsStateButStillNotifies()
    {
        ForgeSession forge = this.Forge;

        forge.ApplyForgeReply(OpStatus.Conflict, EnhancementOutcome.Destroyed, 7, 0, protectionConsumed: false);

        forge.FeedbackTimer.Should().Be(0f, "a refusal is a notification only");
        forge.LastOutcome.Should().Be(EnhancementOutcome.None);
        forge.ForgeResultSerial.Should().Be(0U);
        this.Notices().Should().ContainSingle(notice => notice.Text == GameText.Get("forge.missing_costs"));
    }

    [Fact]
    public void TickLocked_RunsPulseDownToZero()
    {
        ForgeSession forge = this.Forge;
        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.NoChange, 7, 3, protectionConsumed: true);

        forge.TickLocked(1f);
        forge.FeedbackTimer.Should().BeApproximately(0.25f, 1e-5f);
        forge.TickLocked(1f);

        forge.FeedbackTimer.Should().Be(0f, "the pulse never goes negative");
        forge.LastSucceeded.Should().BeFalse("NoChange is not a success");
    }

    [Fact]
    public void ResetLocked_ClearsPulseOnly_KeepsOutcomeLevelAndSerial()
    {
        ForgeSession forge = this.Forge;
        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 5, protectionConsumed: false);

        forge.ResetLocked();

        forge.FeedbackTimer.Should().Be(0f);
        forge.LastSucceeded.Should().BeFalse();
        forge.LastOutcome.Should().Be(EnhancementOutcome.Success, "world entry never cleared the last outcome");
        forge.LastNewLevel.Should().Be(5);
        forge.ForgeResultSerial.Should().Be(1U);
    }

    [Fact]
    public void ApplyEnchantReply_RecordsResultAndBumpsSerialEvenOnRefusal()
    {
        ForgeSession forge = this.Forge;
        EnchantOutcomeView refused = new(EnchantError.NotEnoughGold, EnchantAction.Enchant, 3, 0, 0, 0);

        forge.ApplyEnchantReply(refused, OpStatus.Invalid);

        forge.EnchantResultSerial.Should().Be(1U, "the panel shakes on a refusal, so every reply counts");
        forge.LastEnchantResult.Should().Be(refused);
    }

    [Fact]
    public async Task ApplyForgeReply_WhileTheWorldIsLocked_WaitsForIt()
    {
        ForgeSession forge = this.Forge;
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
        await Task.WhenAll(frame, reply).WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(true);
        forge.ForgeResultSerial.Should().Be(1U);
    }

    private ForgeSession Forge => (ForgeSession)typeof(MultiplayerSession).GetField("_forge", Private)!.GetValue(_client)!;

    private List<HudNotice> Notices()
    {
        List<HudNotice> notices = [];
        _client.DrainHudNotifications(notices);
        return notices;
    }
}
