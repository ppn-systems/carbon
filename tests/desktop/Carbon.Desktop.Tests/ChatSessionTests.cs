// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class ChatSessionTests
{
    [Fact]
    public async Task LeavingTheWorld_DropsAQueuedWhisper_SoTheNextCharacterNeverSeesIt()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(false);
        ChatSession chat = (ChatSession)session.Chat;
        using (ChatMessageEvent whisper = new() { Channel = ChatChannel.Whisper, SenderName = "Ann", Text = "for you only" })
        {
            chat.OnChatMessageEvent(whisper);
        }

        await session.LogoutAsync().ConfigureAwait(true);

        List<ChatLine> lines = [];
        chat.DrainIncoming(lines);
        lines.Should().BeEmpty();
    }

    [Fact]
    public async Task TheNextEntry_GetsItsFeeAndCommandsAfterTheReset()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(false);
        ChatSession chat = (ChatSession)session.Chat;
        using ChatSettingsChangedEvent settings = new() { WorldFeeDiamonds = 2 };
        using CommandTreeChangedEvent commands = new() { Entries = ["kick||/kick <name>"] };
        chat.OnChatSettingsChangedEvent(settings);
        chat.OnCommandTreeChangedEvent(commands);

        await session.LogoutAsync().ConfigureAwait(true);

        chat.WorldFeeDiamonds.Should().Be(0);
        chat.AvailableCommands.Should().BeEmpty();

        chat.OnChatSettingsChangedEvent(settings);
        chat.OnCommandTreeChangedEvent(commands);

        chat.WorldFeeDiamonds.Should().Be(2);
        chat.AvailableCommands.Should().NotBeEmpty();
    }
}
