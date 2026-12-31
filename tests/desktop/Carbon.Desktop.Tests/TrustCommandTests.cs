// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Gameplay.Input.HudPresses;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Networking.World.Building;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary><c>/trust</c> and <c>/untrust</c> reach the building permission request and say what the server answered.</summary>
[Collection("GameText")]
public sealed class TrustCommandTests
{
    [Theory]
    [InlineData("/trust Mai Anh", "Perm(Mai Anh,True)")]
    [InlineData("/untrust Bo", "Perm(Bo,False)")]
    public void Submit_SendsTheBuildPermission(string typed, string sent)
    {
        ChatPanelState chat = new();
        chat.RestoreInput(typed);
        RecordingWorldSession session = NewSession();

        ChatInput.TrySubmitTrust(chat, session.Building).Should().BeTrue();

        session.Commands.Should().Equal(sent);
        chat.Draft.Text.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/trust")]
    [InlineData("hello")]
    [InlineData("/block Bo")]
    public void Submit_LeavesOtherLinesToTheChatPanel(string typed)
    {
        ChatPanelState chat = new();
        chat.RestoreInput(typed);
        RecordingWorldSession session = NewSession();

        ChatInput.TrySubmitTrust(chat, session.Building).Should().BeFalse();

        session.Commands.Should().BeEmpty();
        chat.Draft.Text.Should().Be(typed);
    }

    [Theory]
    [InlineData(OpStatus.Ok, "build.trust.granted")]
    [InlineData(OpStatus.NotFound, "build.trust.not_online")]
    [InlineData(OpStatus.Invalid, "build.trust.invalid")]
    [InlineData(OpStatus.Forbidden, "build.trust.dead")]
    [InlineData(OpStatus.RateLimited, "net.rate_limited")]
    [InlineData(OpStatus.Conflict, "build.trust.failed")]
    public void EveryStatus_HasItsAnswer(OpStatus status, string key)
    {
        string expected = GameText.Format(key, new TextArg("name", "Bo"));

        BuildPermissionRequest.Answer(status, "Bo", allow: true).Text.Should().Be(expected);
    }

    private static RecordingWorldSession NewSession() => new();
}
