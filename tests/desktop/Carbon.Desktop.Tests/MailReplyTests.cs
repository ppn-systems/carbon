// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Gameplay.Mail;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Mail;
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
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());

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
        _state.Mail = new MailContents(0, 1, [new MailEntry(3UL, true, false, "Ann", "hi", 0L, 60, [])], 20L, 30L, 2, 100_000L);
        _state.MailView.Selected = 3UL;
        _state.MailView.Recipient.SetText(draftFor);
        _state.MailView.Message.SetText("kept");
        _state.MailView.Gold.SetText("7");
        this.ClickReply();

        _state.MailView.Tab.Should().Be(MailTab.Write);
        _state.MailView.Recipient.Text.Should().Be("Ann");
        _state.MailView.Message.Text.Should().Be(message);
        _state.MailView.Gold.Text.Should().Be(gold);
    }

    [Fact]
    public void Reply_OnALetterFromTheGame_DoesNothing()
    {
        _state.Mail = new MailContents(0, 1, [new MailEntry(3UL, true, false, string.Empty, string.Empty, 0L, 60, [])], 20L, 30L, 2, 100_000L);
        _state.MailView.Selected = 3UL;
        _state.MailView.Recipient.SetText("Bob");
        _state.MailView.Message.SetText("kept");

        this.ClickReply();

        _state.MailView.Tab.Should().Be(MailTab.Inbox);
        _state.MailView.Recipient.Text.Should().Be("Bob");
        _state.MailView.Message.Text.Should().Be("kept");
    }

    private void ClickReply()
    {
        (float ox, float oy) = MailLayout.Origin(Width, Height);
        RectangleF reply = MailLayout.ReplyRect(ox, oy);

        new MailInteraction(_session, _hud).HandleWindowInput(
            default(DesktopInputFrame) with
            {
                MouseScreenPosition = new Vector2(reply.X + (reply.Width * 0.5f), reply.Y + (reply.Height * 0.5f)),
                LeftClickPressed = true,
            },
            Width,
            Height,
            0.016f);
    }
}
