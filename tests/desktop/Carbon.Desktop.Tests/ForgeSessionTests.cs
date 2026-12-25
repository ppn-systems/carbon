// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the forge and enchant result state that used to live in <c>MultiplayerSession</c>.</summary>
public sealed class ForgeSessionTests
{
    private readonly Lock _gate = new();
    private int _forgeCallbacks;
    private bool _forgeCallbackHeldLock;
    private int _enchantCallbacks;

    [Fact]
    public void ApplyForgeReply_Ok_StartsPulseRecordsOutcomeAndBumpsSerial()
    {
        ForgeSession forge = this.Create();

        forge.ApplyForgeReply(OpStatus.Ok, EnhancementOutcome.Success, 7, 4, protectionConsumed: false);

        forge.FeedbackTimer.Should().Be(1.25f, "a result pulses the anvil frame for 1.25 s");
        forge.LastSucceeded.Should().BeTrue();
        forge.LastOutcome.Should().Be(EnhancementOutcome.Success);
        forge.LastNewLevel.Should().Be(4);
        forge.ForgeResultSerial.Should().Be(1U);
        _forgeCallbacks.Should().Be(1);
        _forgeCallbackHeldLock.Should().BeTrue("the HUD side effects run under the world lock");
    }

    [Fact]
    public void ApplyForgeReply_Refused_KeepsStateButStillNotifies()
    {
        ForgeSession forge = this.Create();

        forge.ApplyForgeReply(OpStatus.Conflict, EnhancementOutcome.Destroyed, 7, 0, protectionConsumed: false);

        forge.FeedbackTimer.Should().Be(0f, "a refusal is a notification only");
        forge.LastOutcome.Should().Be(EnhancementOutcome.None);
        forge.ForgeResultSerial.Should().Be(0U);
        _forgeCallbacks.Should().Be(1, "the refusal toast is raised by the callback");
    }

    [Fact]
    public void TickLocked_RunsPulseDownToZero()
    {
        ForgeSession forge = this.Create();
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
        ForgeSession forge = this.Create();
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
        ForgeSession forge = this.Create();
        EnchantOutcomeView refused = new(EnchantError.NotEnoughGold, EnchantAction.Enchant, 3, 0, 0, 0);

        forge.ApplyEnchantReply(refused, OpStatus.Invalid);

        forge.EnchantResultSerial.Should().Be(1U, "the panel shakes on a refusal, so every reply counts");
        lock (_gate)
        {
            forge.LastEnchantResultLocked.Should().Be(refused);
        }

        _enchantCallbacks.Should().Be(1);
    }

    private ForgeSession Create() => new(
        () => null,
        _gate,
        (_, _, _, _, _) =>
        {
            _forgeCallbacks++;
            _forgeCallbackHeldLock = _gate.IsHeldByCurrentThread;
        },
        (_, _) => _enchantCallbacks++,
        static _ => { });
}
