// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A HUD hidden with F1 takes no click.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void HiddenHud_ClickOnTheGuildWarButton_ReachesTheWorldInstead()
    {
        GuildWarView war = new(
            GuildWarPhase.SignUp, default, "Wolves", "WLF", false, false, default, 0, 0, 0, 0, default, default, default, 0,
            DateTimeOffset.MaxValue, null, DateTimeOffset.MaxValue);
        _session.GuildWars.Current.Returns(war);
        RectangleF button = GuildWarWidget.ButtonRect(1280, war);
        Vector2 at = new(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f));
        this.Press(Key.F1);
        this.Hud.IsVisible.Should().BeFalse();

        this.Click(MouseButton.Left, at);

        _session.GuildWars.DidNotReceiveWithAnyArgs().TrySend(default, default!);
        _session.ReceivedWithAnyArgs().TryTriggerPrimaryAction(default, out _);
    }
}
