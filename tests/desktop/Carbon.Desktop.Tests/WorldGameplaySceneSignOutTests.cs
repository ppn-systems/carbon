// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The Sign out button of the Esc menu (ADR-037 D4).</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    [Fact]
    public void EscMenu_TabToSignOutAndEnter_ForgetsTheSavedLogin()
    {
        RememberedAccount saved = new("kestrel", "127.0.0.1", 7777, new Bytes32(new byte[32]), ManualClock.DefaultStart.AddDays(7));
        _flow.Servers.Accounts.LoadForServer("127.0.0.1", 7777).Returns(saved);
        this.Press(Key.Escape);
        RectangleF signOut = SettingsRects.MenuSignOut(1280, 720);
        Vector2 centre = new(signOut.X + (signOut.Width * 0.5f), signOut.Y + (signOut.Height * 0.5f));
        for (int i = 0; i < MaxControls && _scene.HudRenderer!.Input.FocusedRect?.Contains(centre) != true; i++)
        {
            this.Press(Key.Tab);
        }

        this.PressAndSettle(Key.Enter);

        _ = _session.Received(1).LogoutAsync(Arg.Any<CancellationToken>());
        _flow.Servers.Accounts.Received(1).Clear("127.0.0.1", 7777);
        _ = _session.Received(1).RevokeRememberTokenAsync("127.0.0.1", 7777, saved.Token, Arg.Any<CancellationToken>());
    }
}
