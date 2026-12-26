// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The frame runs the action timers and the forge pulse down under the world lock the network threads write them under.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class FrameTimerLockTests
{
    [Fact]
    public async Task Update_WhileTheWorldLockIsHeld_LeavesTheTimersAlone()
    {
        LiveHero hero = await LiveHero.EnterAsync(_ => { }).ConfigureAwait(true);
        await using (hero.ConfigureAwait(true))
        {
            MultiplayerSession client = hero.Client;
            ReplicatedWorld world = Private<ReplicatedWorld>(client, "_world");
            LocalActionState action = Private<LocalActionState>(client, "_action");
            ForgeResults forge = Private<ForgeResults>(client, "_forgeResults");
            typeof(ForgeResults).GetProperty(nameof(ForgeResults.FeedbackTimer))!.SetValue(forge, 1f);
            action.HitFlashTimer = 1f;
            float flashWhileHeld;
            float pulseWhileHeld;
            Thread frame = new(() => client.Update(0.1, Vector2.Zero, sprint: false));

            lock (world.Gate)
            {
                frame.Start();
                SpinWait.SpinUntil(() => (frame.ThreadState & ThreadState.WaitSleepJoin) != 0, TimeSpan.FromSeconds(10))
                    .Should().BeTrue("the frame waits for the lock");
                flashWhileHeld = action.HitFlashTimer;
                pulseWhileHeld = forge.FeedbackTimer;
            }

            frame.Join(TimeSpan.FromSeconds(10)).Should().BeTrue();
            flashWhileHeld.Should().Be(1f);
            pulseWhileHeld.Should().Be(1f);
            action.HitFlashTimer.Should().BeLessThan(1f);
            forge.FeedbackTimer.Should().BeLessThan(1f);
        }
    }

    private static T Private<T>(MultiplayerSession client, string field) =>
        (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client)!;
}
