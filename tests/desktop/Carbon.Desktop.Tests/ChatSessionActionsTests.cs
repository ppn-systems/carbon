// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Input.HudPresses;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the chat's commands reach in a world, and that the world scene connects the chat to it.</summary>
[Collection("GameText")]
public sealed class ChatSessionActionsTests : IDisposable
{
    private readonly SubstituteWorldSession _fake = new();
    private readonly ISocialSession _social = Substitute.For<ISocialSession>();
    private readonly IPlayerTradeSession _trade = Substitute.For<IPlayerTradeSession>();
    private readonly IWorldSession _session;

    public ChatSessionActionsTests()
    {
        _social.Snapshot.Returns(SocialSnapshot.Empty);
        _fake.Social = _social;
        _fake.Inner.PlayerTrade.Returns(_trade);
        _session = _fake;
    }

    public void Dispose() => ((IAsyncDisposable)_fake).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void Online_FriendGuildAndTradeReachTheSession()
    {
        ChatSessionActions actions = this.Actions(singleplayer: false);

        actions.RequestFriend("Bob");
        actions.FoundGuild("Wolves", "WLF");
        actions.InviteToGuild("Ann");
        actions.LeaveGuild();
        actions.Trade(7UL);

        _social.FriendRequests.Received(1).TryRequest("Bob");
        _social.GuildRequests.Received(1).TryFound("Wolves", "WLF");
        _social.GuildRequests.Received(1).TryInvite("Ann");
        _social.MembershipRequests.Received(1).TryLeave();
        _trade.Received(1).TryRequest(7UL);
    }

    [Fact]
    public void Singleplayer_TheyDoNothing()
    {
        ChatSessionActions actions = this.Actions(singleplayer: true);

        actions.RequestFriend("Bob");
        actions.FoundGuild("Wolves", "WLF");
        actions.InviteToGuild("Ann");
        actions.LeaveGuild();
        actions.Trade(7UL);

        _social.FriendRequests.ReceivedCalls().Should().BeEmpty();
        _social.GuildRequests.ReceivedCalls().Should().BeEmpty();
        _social.MembershipRequests.ReceivedCalls().Should().BeEmpty();
        _trade.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public void TheWorldScene_ConnectsTheChat_SoATypedFriendCommandIsSent()
    {
        IInputContext silk = Substitute.For<IInputContext>();
        IKeyboard keyboard = Substitute.For<IKeyboard>();
        silk.Keyboards.Returns([keyboard]);
        silk.Mice.Returns([]);
        using InputState input = new(silk);
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1337UL));
        _fake.Inner.IsReady.Returns(true);
        _fake.Inner.ChunkWorld.Returns(world);
        _fake.Inner.WorldSeed.Returns(1337UL);
        _fake.Inner.LocalPlayerInterpolatedPosition.Returns(world.SpawnWorldPosition);
        _fake.Inner.RemoteEntities.Returns(new List<RemoteEntityView>());
        IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        using ISceneDirector scenes = Substitute.For<ISceneDirector>();
        SceneContext context = new(window, new Camera2D(1280f, 720f), scenes);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = _fake,
            Options = new DesktopOptions(),
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
        }.Build();
        using WorldGameplayScene scene = new(flow);
        scene.Load(context);
        scene.Enter(context);
        scene.HudState.Chat.BeginCommandTyping();

        foreach (char letter in "friend Bob")
        {
            keyboard.KeyChar += Raise.Event<Action<IKeyboard, char>>(keyboard, letter);
        }

        keyboard.KeyDown += Raise.Event<Action<IKeyboard, Key, int>>(keyboard, Key.Enter, 0);
        input.Update();
        scene.Update(context, 1.0 / 60.0);

        _social.FriendRequests.Received(1).TryRequest("Bob");
    }

    private ChatSessionActions Actions(bool singleplayer) =>
        new(_session, new HudUiState { IsOwnWorld = singleplayer }, null!, null!, null!);
}
