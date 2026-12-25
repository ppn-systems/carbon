// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Contracts.Common;
using Carbon.Infrastructure.Persistence.InMemory;
using Carbon.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Carbon.Host.Tests.Fakes;

/// <summary>The built-in commands over stores, a world and ports that a test can make fail and read back.</summary>
internal sealed class OrderDesk
{
    private readonly ConnectionRoleTracker _tracker;
    private readonly ChatService _chat;
    private readonly IRememberTokenStore _tokens;
    private readonly IAccountStore _accounts;

    public OrderDesk(
        IAccountStore? accounts = null,
        IRememberTokenStore? tokens = null,
        TimeProvider? time = null,
        ICommandOutboundSink? sink = null,
        Task? backup = null)
    {
        this.Catalog = RoleCatalog.CreateDefault();
        RoleCommandAuthorization authorization = new(this.Catalog);
        _tracker = new ConnectionRoleTracker(authorization);
        _accounts = accounts ?? new InMemoryAccountStore();
        _tokens = tokens ?? new InMemoryRememberTokenStore();

        this.World = Substitute.For<IAuthoritativeWorld, IWorldZoneTransferService>();
        this.World.TileSize.Returns(32f);
        this.World.CurrentTick.Returns(100UL);
        this.World.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.CompletedTask);
        this.AnswerAdminActions(static _ => new WorldAdminOutcome(OpStatus.Ok, "a0", "a1", "a2", "a3"));

        _chat = new ChatService(new ChatRules(), Substitute.For<IChatOutboundSink>(), Substitute.For<INearbyPlayerQuery>(), null, () => 100UL);
        this.Lifecycle = Substitute.For<IServerLifecyclePort>();
        this.Disconnect = Substitute.For<IConnectionDisconnectPort>();

        this.Dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = this.World,
            ZoneTransfer = (IWorldZoneTransferService)this.World,
            Roster = _chat,
            ChatModeration = _chat,
            OutboundSink = sink ?? Substitute.For<ICommandOutboundSink>(),
            Time = time ?? new ManualClock(),
            ServerBackup = backup is null ? null : new BackupAfter(backup),
            Authorization = authorization,
            RoleTracker = _tracker,
            Accounts = _accounts,
            RememberTokens = _tokens,
            DisconnectPort = this.Disconnect,
            ServerLifecycle = this.Lifecycle,
            Logger = NullLogger.Instance,
        });

        this.Console = CommandCaller.CreateConsole(this.Catalog.ResolveRoleOrDefault("owner"));
    }

    public RoleCatalog Catalog { get; }

    public IAuthoritativeWorld World { get; }

    public IServerLifecyclePort Lifecycle { get; }

    public IConnectionDisconnectPort Disconnect { get; }

    public CommandDispatcher Dispatcher { get; }

    public CommandCaller Console { get; }

    public ChatService Chat => _chat;

    public void AnswerAdminActions(Func<WorldAdminRequest, WorldAdminOutcome> answer) =>
        Stub(
            () => this.World.SubmitAdminActionAsync(Arg.Any<WorldAdminRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()),
            call => new ValueTask<WorldAdminOutcome>(answer(call.Arg<WorldAdminRequest>())));

    public void AnswerTransfers(WorldTransferOutcome answer) =>
        Stub(
            () => ((IWorldZoneTransferService)this.World).SubmitAdminWorldTransferAsync(
                Arg.Any<ulong>(), Arg.Any<string>(), Arg.Any<Vector2?>(), Arg.Any<CancellationToken>()),
            _ => new ValueTask<WorldTransferOutcome>(answer));

    // Generic, so that the setup of a ValueTask method is not read as a ValueTask left unawaited.
    private static void Stub<T>(Func<T> call, Func<NSubstitute.Core.CallInfo, T> answer) => call().Returns(answer);

    /// <summary>Stores an account that is not signed in.</summary>
    public async Task<AccountRecord> AccountAsync(string name, string role = "player", bool banned = false)
    {
        AccountRecord record = new(Guid.NewGuid(), name, name.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, banned, role);
        _ = await _accounts.TryCreateAsync(record).ConfigureAwait(false);
        return record;
    }

    /// <summary>Signs <paramref name="account"/> in on <paramref name="connection"/> and puts its hero in the world.</summary>
    public CommandCaller Enter(ulong connection, AccountRecord account, string hero)
    {
        CompiledRole role = _tracker.RegisterSession(connection, account.Id, account.Username, account.RoleId);
        _chat.OnPlayerEntered(connection, Guid.NewGuid(), hero, 1000UL + connection);
        return new CommandCaller(connection, account.Id, hero, role);
    }

    /// <summary>Stores an account and signs it in with a hero of its own name.</summary>
    public async Task<CommandCaller> JoinAsync(ulong connection, string name, string role = "player") =>
        this.Enter(connection, await this.AccountAsync(name, role).ConfigureAwait(false), name);

    public Task<CommandOutcome> RunAsync(CommandCaller caller, string line) =>
        this.Dispatcher.ExecuteAsync(caller, line, CancellationToken.None);

    public async Task<AccountRecord> StoredAsync(string name) =>
        (await _accounts.FindByUsernameAsync(name.ToUpperInvariant()).ConfigureAwait(false))!;

    private sealed class BackupAfter(Task written) : IServerBackupPort
    {
        public async Task<(bool Ok, string Message)> BackupAsync(CancellationToken ct = default)
        {
            await written.ConfigureAwait(false);
            return (true, "written");
        }
    }
}
