// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Contracts.Social;
using Carbon.Host.Lifecycle;
using Carbon.Infrastructure.Persistence.InMemory;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;
using Carbon.Application.Commands.Parsing;

namespace Carbon.Host.Tests;

/// <summary>Tokenizer, RBAC tree sync, anti-escalation, moderation, and console EOF tests (ADR-065).</summary>
public sealed class CommandDispatcherTests
{
    [Fact]
    public void Tokenizer_HandlesLeadingSlashQuotedArgumentsEscapesAndBounds()
    {
        TokenizedCommand say = CommandTokenizer.Tokenize("/say \"hello \\\"world\\\"\"");
        say.Status.Should().Be(CommandTokenizeStatus.Ok);
        say.Verb.Should().Be("say");
        say.Args.Should().Equal("hello \"world\"");

        TokenizedCommand tp = CommandTokenizer.Tokenize("  /TP  Steve  100  200 ");
        tp.Status.Should().Be(CommandTokenizeStatus.Ok);
        tp.Verb.Should().Be("tp");
        tp.Args.Should().Equal("Steve", "100", "200");

        CommandTokenizer.Tokenize("/say \"unclosed").Status
            .Should().Be(CommandTokenizeStatus.UnclosedQuote);

        CommandTokenizer.Tokenize("/").Status
            .Should().Be(CommandTokenizeStatus.Empty);

        CommandTokenizer.Tokenize("/" + new string('a', ChatLimits.MaxCommandLength)).Status
            .Should().Be(CommandTokenizeStatus.TooLong);
    }

    [Fact]
    public void BuildCommandTree_FiltersStrictlyByCallerRolePermissions()
    {
        DispatcherHarness h = DispatcherHarness.Create();

        string[] playerTree = h.Dispatcher.BuildCommandTree(h.PlayerCaller);
        playerTree.Should().Contain(e => e.StartsWith("help|", StringComparison.Ordinal));
        playerTree.Should().Contain(e => e.StartsWith("time|", StringComparison.Ordinal));
        playerTree.Should().NotContain(e => e.StartsWith("tp|", StringComparison.Ordinal));
        playerTree.Should().NotContain(e => e.StartsWith("ban|", StringComparison.Ordinal));

        string[] ownerTree = h.Dispatcher.BuildCommandTree(h.OwnerCaller);
        ownerTree.Should().Contain(e => e.StartsWith("tp|", StringComparison.Ordinal));
        ownerTree.Should().Contain(e => e.StartsWith("ban|", StringComparison.Ordinal));
        ownerTree.Should().Contain(e => e.StartsWith("stop|", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Dispatcher_EnforcesRbacAntiEscalationBanRevocationAndReload()
    {
        DispatcherHarness h = DispatcherHarness.Create();

        CommandOutcome denied = await h.Dispatcher.ExecuteAsync(h.PlayerCaller, "/tp 10 20").ConfigureAwait(true);
        denied.IsError.Should().BeTrue();
        denied.Code.Should().Be(CommandFeedbackCode.PermissionDenied);

        CommandOutcome subDenied = await h.Dispatcher.ExecuteAsync(h.PlayerCaller, "/time set noon").ConfigureAwait(true);
        subDenied.IsError.Should().BeTrue();
        subDenied.Code.Should().Be(CommandFeedbackCode.PermissionDenied);

        // Moderator tries to kick Owner -> rejected by priority anti-escalation.
        CommandOutcome kickHigher = await h.Dispatcher.ExecuteAsync(h.ModCaller, "/kick OwnerBoss reason").ConfigureAwait(true);
        kickHigher.IsError.Should().BeTrue();
        kickHigher.Code.Should().Be(CommandFeedbackCode.TargetHigherPriority);
        h.Disconnected.Should().BeEmpty();

        // Moderator kicks normal Player -> succeeds.
        CommandOutcome kickLower = await h.Dispatcher.ExecuteAsync(h.ModCaller, "/kick NormalGuy afk").ConfigureAwait(true);
        kickLower.IsError.Should().BeFalse();
        kickLower.Code.Should().Be(CommandFeedbackCode.PlayerKicked);
        h.Disconnected.Should().ContainSingle(d => d.ConnectionId == h.PlayerCaller.ConnectionId && d.Reason == "afk");

        // Owner promotes NormalGuy -> gm: persists + updates live role + pushes updated CommandTreeSync.
        CommandOutcome roleRes = await h.Dispatcher.ExecuteAsync(h.OwnerCaller, "/role NormalGuy gm").ConfigureAwait(true);
        roleRes.IsError.Should().BeFalse();
        roleRes.Code.Should().Be(CommandFeedbackCode.RoleUpdated);
        AccountRecord? updatedAcct = await h.Accounts.FindByIdAsync(h.PlayerCaller.AccountId).ConfigureAwait(true);
        updatedAcct!.RoleId.Should().Be("gm");
        h.RoleTracker.ResolveConnectionRole(h.PlayerCaller.ConnectionId).Id.Should().Be("gm");
        h.OutboundSink.SentTrees.Should().Contain(t => t.ConnectionId == h.PlayerCaller.ConnectionId);

        // Owner bans NormalGuy: persists ban, revokes remember tokens, disconnects live session.
        Bytes32 hash = new([.. new byte[32]]);
        await h.RememberTokens.InsertAsync(new RememberTokenRecord(hash, h.PlayerCaller.AccountId, DateTimeOffset.UtcNow.AddDays(1)), 5).ConfigureAwait(true);
        CommandOutcome banRes = await h.Dispatcher.ExecuteAsync(h.OwnerCaller, "/ban NormalGuy grief").ConfigureAwait(true);
        banRes.IsError.Should().BeFalse();
        banRes.Code.Should().Be(CommandFeedbackCode.PlayerBanned);
        (await h.Accounts.FindByIdAsync(h.PlayerCaller.AccountId).ConfigureAwait(true))!.IsBanned.Should().BeTrue();
        (await h.RememberTokens.FindAsync(hash).ConfigureAwait(true)).Should().BeNull();
        // ADR-124 D7: kick and ban each take the account out of the world before the connection closes.
        h.World.Received(2).ExpelAccount(h.PlayerCaller.AccountId);
        h.DisconnectedAccounts.Should().Equal((h.PlayerCaller.AccountId, 0UL));

        // Reload broadcasts updated trees.
        int beforeBroadcast = h.OutboundSink.SentTrees.Count;
        CommandOutcome reloadRes = await h.Dispatcher.ExecuteAsync(h.ConsoleCaller, "/reload").ConfigureAwait(true);
        reloadRes.Code.Should().Be(CommandFeedbackCode.ConfigReloaded);
        h.OutboundSink.SentTrees.Count.Should().BeGreaterThan(beforeBroadcast);
    }

    [Fact]
    public async Task ConsoleCommandLoop_ExecutesCommandsAndExitsCleanlyOnEof()
    {
        DispatcherHarness h = DispatcherHarness.Create();
        using StringReader input = new("/seed\n\n/stop\n");
        using StringWriter output = new();
        ServerConsoleCommandLoop loop = new(h.Dispatcher, h.Authorization, NullLogger.Instance, input, output);

        await loop.RunAsync(default).ConfigureAwait(true);

        output.ToString().Should().Contain("[Console:OK] Seed");
        output.ToString().Should().Contain("[Console:OK] ServerStopping");
        h.ShutdownRequested.Should().BeTrue();
    }

    private sealed class DispatcherHarness
    {
        private DispatcherHarness(
            CommandDispatcher dispatcher,
            RoleCommandAuthorization authorization,
            ConnectionRoleTracker roleTracker,
            InMemoryAccountStore accounts,
            InMemoryRememberTokenStore rememberTokens,
            RecordingCommandSink outboundSink,
            CommandCaller playerCaller,
            CommandCaller modCaller,
            CommandCaller ownerCaller,
            CommandCaller consoleCaller)
        {
            this.Dispatcher = dispatcher;
            this.Authorization = authorization;
            this.RoleTracker = roleTracker;
            this.Accounts = accounts;
            this.RememberTokens = rememberTokens;
            this.OutboundSink = outboundSink;
            this.PlayerCaller = playerCaller;
            this.ModCaller = modCaller;
            this.OwnerCaller = ownerCaller;
            this.ConsoleCaller = consoleCaller;
        }

        public CommandDispatcher Dispatcher { get; }
        public RoleCommandAuthorization Authorization { get; }
        public ConnectionRoleTracker RoleTracker { get; }
        public InMemoryAccountStore Accounts { get; }
        public IAuthoritativeWorld World { get; private init; } = null!;
        public InMemoryRememberTokenStore RememberTokens { get; }
        public RecordingCommandSink OutboundSink { get; }
        public CommandCaller PlayerCaller { get; }
        public CommandCaller ModCaller { get; }
        public CommandCaller OwnerCaller { get; }
        public CommandCaller ConsoleCaller { get; }
        public List<(ulong ConnectionId, string Reason)> Disconnected { get; } = [];

        public List<(Guid AccountId, ulong Kept)> DisconnectedAccounts { get; } = [];
        public bool ShutdownRequested { get; set; }

        public static DispatcherHarness Create()
        {
            RoleCatalog catalog = RoleCatalog.CreateDefault();
            RoleCommandAuthorization auth = new(catalog);
            ConnectionRoleTracker tracker = new(auth);
            InMemoryAccountStore accounts = new();
            InMemoryRememberTokenStore tokens = new();
            RecordingCommandSink sink = new();

            IAuthoritativeWorld world = Substitute.For<IAuthoritativeWorld>();
            world.WorldSeed.Returns(424242UL);
            world.GetWorldSeed(Arg.Any<ulong>()).Returns(424242UL);
            world.TileSize.Returns(32f);
            world.CurrentTick.Returns(100UL);
            world.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.CompletedTask);

            ChatService chat = new(new ChatRules(), sink, Substitute.For<INearbyPlayerQuery>(), null, () => 100UL);

            Guid playerAcctId = Guid.NewGuid();
            Guid modAcctId = Guid.NewGuid();
            Guid ownerAcctId = Guid.NewGuid();
            accounts.TryCreateAsync(new AccountRecord(playerAcctId, "normalacct", "NORMALACCT", new PasswordVerifier(string.Empty), DateTimeOffset.UtcNow, false, "player")).GetAwaiter().GetResult();
            accounts.TryCreateAsync(new AccountRecord(modAcctId, "modacct", "MODACCT", new PasswordVerifier(string.Empty), DateTimeOffset.UtcNow, false, "moderator")).GetAwaiter().GetResult();
            accounts.TryCreateAsync(new AccountRecord(ownerAcctId, "owneracct", "OWNERACCT", new PasswordVerifier(string.Empty), DateTimeOffset.UtcNow, false, "owner")).GetAwaiter().GetResult();

            chat.OnPlayerEntered(10UL, Guid.NewGuid(), "NormalGuy", 1001UL);
            chat.OnPlayerEntered(11UL, Guid.NewGuid(), "ModGuy", 1002UL);
            chat.OnPlayerEntered(12UL, Guid.NewGuid(), "OwnerBoss", 1003UL);

            CompiledRole playerRole = tracker.RegisterSession(10UL, playerAcctId, "normalacct", "player");
            CompiledRole modRole = tracker.RegisterSession(11UL, modAcctId, "modacct", "moderator");
            CompiledRole ownerRole = tracker.RegisterSession(12UL, ownerAcctId, "owneracct", "owner");

            DispatcherHarness? holder = null;
            CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
            {
                World = world,
                Roster = chat,
                ChatModeration = chat,
                OutboundSink = sink,
                Authorization = auth,
                RoleTracker = tracker,
                Accounts = accounts,
                RememberTokens = tokens,
                Logger = NullLogger.Instance,
                DisconnectPort = new TestDisconnectPort(() => holder!),
                ServerLifecycle = new TestServerLifecyclePort(() => holder!),
            });
            holder = new DispatcherHarness(
                dispatcher,
                auth,
                tracker,
                accounts,
                tokens,
                sink,
                new CommandCaller(10UL, playerAcctId, "NormalGuy", playerRole),
                new CommandCaller(11UL, modAcctId, "ModGuy", modRole),
                new CommandCaller(12UL, ownerAcctId, "OwnerBoss", ownerRole),
                CommandCaller.CreateConsole(ownerRole))
            { World = world };
            return holder;
        }
    }

    private sealed class RecordingCommandSink : ICommandOutboundSink, IChatOutboundSink
    {
        public List<(ulong ConnectionId, string[] Entries)> SentTrees { get; } = [];
        public List<(ulong ConnectionId, CommandFeedbackCode Code, bool IsError, string[] Args)> SentFeedback { get; } = [];

        public void SendCommandTree(ulong connectionId, string[] entries) =>
            this.SentTrees.Add((connectionId, entries));

        public void SendCommandFeedback(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args, ulong serverTick) =>
            this.SentFeedback.Add((connectionId, code, isError, args));

        public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing)
        {
        }

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
        {
        }

        public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedList(ulong connectionId, string[] names)
        {
        }
    }

    private sealed class InMemoryAccountStore : IAccountStore
    {
        public Task<bool> TryChangePasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier verifier, CancellationToken ct = default) =>
            Task.FromResult(false);

        public Task<bool> TryRenewPasswordAsync(Guid accountId, PasswordVerifier expected, PasswordVerifier renewed, CancellationToken ct = default) =>
            Task.FromResult(false);

        private readonly Dictionary<Guid, AccountRecord> _byId = [];
        private readonly Dictionary<string, Guid> _byName = new(StringComparer.Ordinal);

        public Task<AccountRecord?> FindByUsernameAsync(string normalizedUsername, CancellationToken ct = default) =>
            Task.FromResult(_byName.TryGetValue(normalizedUsername, out Guid id) && _byId.TryGetValue(id, out AccountRecord? r) ? r : null);

        public Task<AccountRecord?> FindByIdAsync(Guid accountId, CancellationToken ct = default) =>
            Task.FromResult(_byId.TryGetValue(accountId, out AccountRecord? r) ? r : null);

        public Task<bool> TryCreateAsync(AccountRecord account, CancellationToken ct = default)
        {
            if (_byName.ContainsKey(account.NormalizedUsername))
            {
                return Task.FromResult(false);
            }

            _byId[account.Id] = account;
            _byName[account.NormalizedUsername] = account.Id;
            return Task.FromResult(true);
        }

        public Task<bool> SetBannedAsync(Guid accountId, bool isBanned, CancellationToken ct = default)
        {
            if (!_byId.TryGetValue(accountId, out AccountRecord? existing))
            {
                return Task.FromResult(false);
            }

            _byId[accountId] = existing with { IsBanned = isBanned };
            return Task.FromResult(true);
        }

        public Task<bool> SetRoleAsync(Guid accountId, string roleId, CancellationToken ct = default)
        {
            if (!_byId.TryGetValue(accountId, out AccountRecord? existing))
            {
                return Task.FromResult(false);
            }

            _byId[accountId] = existing with { RoleId = roleId };
            return Task.FromResult(true);
        }
    }

    private sealed class TestDisconnectPort(Func<DispatcherHarness> getHolder) : IConnectionDisconnectPort
    {
        public void DisconnectSession(ulong connectionId, string reason) => getHolder().Disconnected.Add((connectionId, reason));

        public void DisconnectAccount(Guid accountId, ulong keptConnectionId, string reason) =>
            getHolder().DisconnectedAccounts.Add((accountId, keptConnectionId));
    }

    private sealed class TestServerLifecyclePort(Func<DispatcherHarness> getHolder) : IServerLifecyclePort
    {
        public (bool Ok, uint ManifestVersion, string Refused) ReloadConfig() => (true, 7U, string.Empty);

        public void RequestShutdown() => getHolder().ShutdownRequested = true;
    }
}
