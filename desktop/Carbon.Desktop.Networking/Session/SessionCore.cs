// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Movement;
using Carbon.Desktop.Networking.World.Lifecycle;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>What every other part of a session stands on: the link, the synced config, the world and what tells the frame.</summary>
internal sealed class SessionCore
{
    public CancellationTokenSource Lifetime { get; } = new();

    public ReplicatedWorld World { get; } = new();

    public ServerConnection Connection { get; }

    public GameConfigSession GameData { get; }

    public LocalPlayerState Local { get; }

    public SessionFeedback Feedback { get; }

    public RefusalNotices Refusals { get; }

    public LocalAvatar Avatar { get; }

    public ServerClock Clock { get; } = new();

    /// <summary>Gets the time the world has lived, which stands while a local world is paused.</summary>
    public PausableClock WorldTime { get; } = new(TimeProvider.System);

    public PacketOutbox Outbox { get; }

    public GameplayCommandSender Commands { get; }

    public StatusEffectState StatusEffects { get; } = new();

    public PendingCorrection Correction { get; } = new();

    public SessionPartings Partings { get; }

    public CharacterRoster Roster { get; }

    public SignInAttempt SignIn { get; }

    public ProfileNameCheck NameCheck { get; }

    public RememberTokens Tokens { get; }

    public SessionCore(ServerOptions server, PathOptions paths, TimeProvider time, Action<TcpSession, CompositeSubscription> linked,
        Action<DatagramSession, CompositeSubscription> datagrams, Action<ConfigCatalog> configApplied)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(paths);
        this.Feedback = new SessionFeedback(this.World.Gate);
        this.Connection = new ServerConnection(
            server.ServerPublicKeyHex,
            linked,
            datagrams,
            this.Feedback.Notify,
            time,
            this.Lifetime.Token);
        this.GameData = new GameConfigSession(paths, this.Connection, configApplied);
        this.Local = new LocalPlayerState(this.World.Gate);
        this.Refusals = new RefusalNotices(this.Feedback.Notify, static () => Environment.TickCount64);
        this.Avatar = new LocalAvatar(this.World);
        this.Partings = new SessionPartings(this.World.Gate);
        this.SignIn = new SignInAttempt(this.Connection, this.ClearWorldState);
        this.NameCheck = new ProfileNameCheck(this.Connection, this.ClearWorldState);
        this.Tokens = new RememberTokens(this.Connection, this.ClearWorldState);
        this.Roster = new CharacterRoster(this.Connection, look => this.Local.Growth.Look = look, server.CharacterName);
        this.Outbox = new PacketOutbox(() => this.Connection.Tcp, () => this.Avatar.IsReady);
        this.Commands = new GameplayCommandSender(this.Connection.Sender);
    }

    /// <summary>Gets whether a world is entered and the link to it is up.</summary>
    public bool IsInWorld() => this.Avatar.IsReady && this.Connection.IsConnected;

    /// <summary>The character is left: everything a sign-out forgets.</summary>
    public void ClearWorldState() => this.Partings.Part(new Departure(Carbon.Desktop.Networking.World.Lifecycle.Partings.SignOut));

    /// <summary>The name key of a monster kind, when the config knows it.</summary>
    public string? MonsterNameKey(ushort archetypeId) =>
        this.GameData.EntityNames.Resolve(EntityKind.Monster, archetypeId, LootCurrency.None, null);
}
