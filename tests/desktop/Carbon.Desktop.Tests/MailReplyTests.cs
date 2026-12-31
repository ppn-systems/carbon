// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The reply button of an opened letter.</summary>
public sealed class MailReplyTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public MailReplyTests() =>
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData("", "kept", "7")]
    [InlineData("ANN", "kept", "7")]
    [InlineData("Bob", "", "")]
    public void Reply_KeepsTheDraftOnlyWhenItWasNotForSomebodyElse(string draftFor, string message, string gold)
    {
        _hud.MailWindow.Show(new MailContents(0, 1, [new MailEntry(3UL, true, false, "Ann", "hi", 0L, 60, [])], 20L, 30L, 2, 100_000L));
        _hud.MailWindow.View.Selected = 3UL;
        _hud.MailWindow.View.Recipient.SetText(draftFor);
        _hud.MailWindow.View.Message.SetText("kept");
        _hud.MailWindow.View.Gold.SetText("7");
        this.ClickReply();

        _hud.MailWindow.View.Tab.Should().Be(MailTab.Write);
        _hud.MailWindow.View.Recipient.Text.Should().Be("Ann");
        _hud.MailWindow.View.Message.Text.Should().Be(message);
        _hud.MailWindow.View.Gold.Text.Should().Be(gold);
    }

    [Fact]
    public void Reply_OnALetterFromTheGame_DoesNothing()
    {
        _hud.MailWindow.Show(new MailContents(0, 1, [new MailEntry(3UL, true, false, string.Empty, string.Empty, 0L, 60, [])], 20L, 30L, 2, 100_000L));
        _hud.MailWindow.View.Selected = 3UL;
        _hud.MailWindow.View.Recipient.SetText("Bob");
        _hud.MailWindow.View.Message.SetText("kept");

        this.ClickReply();

        _hud.MailWindow.View.Tab.Should().Be(MailTab.Inbox);
        _hud.MailWindow.View.Recipient.Text.Should().Be("Bob");
        _hud.MailWindow.View.Message.Text.Should().Be("kept");
    }

    private void Deliver(DesktopInputFrame input, int width, int height) => _hud.Input.DeliverInput(_session, WindowFrames.Of(in input, width, height));

    private void ClickReply()
    {
        RectangleF reply = MailLayout.For(Width, Height).Reply;

        this.Deliver(
            default(DesktopInputFrame) with
            {
                MouseScreenPosition = new Vector2(reply.X + (reply.Width * 0.5f), reply.Y + (reply.Height * 0.5f)),
                LeftClickPressed = true,
            },
            Width,
            Height);
    }
}
