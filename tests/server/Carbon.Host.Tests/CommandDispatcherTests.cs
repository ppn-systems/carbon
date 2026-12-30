// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Commands.Parsing;
using Carbon.Application.Permissions;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
using Carbon.Host.Lifecycle.Operations;
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Nalix.Abstractions.Primitives;
using Xunit;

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

    [Theory]
    [InlineData(null, CommandTokenizeStatus.Empty, "", new string[0])]
    [InlineData(" \t ", CommandTokenizeStatus.Empty, "", new string[0])]
    [InlineData("/   ", CommandTokenizeStatus.Empty, "", new string[0])]
    [InlineData("/ Say a", CommandTokenizeStatus.Ok, "say", new[] { "a" })]
    [InlineData("//say", CommandTokenizeStatus.Ok, "/say", new string[0])]
    [InlineData("\"\"", CommandTokenizeStatus.Ok, "", new string[0])]
    [InlineData("say \"\" x", CommandTokenizeStatus.Ok, "say", new[] { "", "x" })]
    [InlineData("say \"a b\"c d\"e", CommandTokenizeStatus.Ok, "say", new[] { "a b", "c", "d\"e" })]
    [InlineData("say \"a\\\\b\\n\" c\\d", CommandTokenizeStatus.Ok, "say", new[] { "a\\bn", "c\\d" })]
    [InlineData("say ok \"", CommandTokenizeStatus.UnclosedQuote, "", new string[0])]
    [InlineData("say \"a\\", CommandTokenizeStatus.UnclosedQuote, "", new string[0])]
    [InlineData("say \"a\\\"", CommandTokenizeStatus.UnclosedQuote, "", new string[0])]
    public void Tokenize_EdgeInput_YieldsStatusVerbAndArguments(string? raw, CommandTokenizeStatus status, string verb, string[] args)
    {
        TokenizedCommand parsed = CommandTokenizer.Tokenize(raw);

        parsed.Status.Should().Be(status);
        parsed.Verb.Should().Be(verb);
        parsed.Args.Should().Equal(args);
    }

    [Fact]
    public void BuildCommandTree_FiltersStrictlyByCallerRolePermissions()
    {
        using DispatcherHarness h = DispatcherHarness.Create();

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
        using DispatcherHarness h = DispatcherHarness.Create();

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

        // Owner promotes NormalGuy -> gm: persists + updates live role + pushes updated CommandTreeChangedEvent.
        CommandOutcome roleRes = await h.Dispatcher.ExecuteAsync(h.OwnerCaller, "/role NormalGuy gm").ConfigureAwait(true);
        roleRes.IsError.Should().BeFalse();
        roleRes.Code.Should().Be(CommandFeedbackCode.RoleUpdated);
        AccountRecord? updatedAcct = await h.Accounts.FindByIdAsync(h.PlayerCaller.AccountId).ConfigureAwait(true);
        updatedAcct!.RoleId.Should().Be("gm");
        h.RoleTracker.ResolveConnectionRole(h.PlayerCaller.ConnectionId).Id.Should().Be("gm");
        h.OutboundSink.SentTrees.Should().Contain(t => t.ConnectionId == h.PlayerCaller.ConnectionId);

        // Owner bans NormalGuy: persists ban, revokes remember tokens, disconnects live session.
        Bytes32 hash = new([.. new byte[32]]);
        await h.RememberTokens.InsertAsync(new RememberTokenRecord(hash, h.PlayerCaller.AccountId, ManualClock.DefaultStart.AddDays(1)), 5).ConfigureAwait(true);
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
        using DispatcherHarness h = DispatcherHarness.Create();
        using StringReader input = new("/seed\n\n/stop\n");
        using StringWriter output = new();
        ServerConsoleCommandLoop loop = new(h.Dispatcher, h.Authorization, NullLogger.Instance, input, output);

        await loop.RunAsync(default).ConfigureAwait(true);

        output.ToString().Should().Contain("[Console:OK] Seed");
        output.ToString().Should().Contain("[Console:OK] ServerStopping");
        h.ShutdownRequested.Should().BeTrue();
    }

    private sealed class DispatcherHarness : IDisposable
    {
        private DispatcherHarness(
            CarbonDatabase database,
            CommandDispatcher dispatcher,
            RoleCommandAuthorization authorization,
            ConnectionRoleTracker roleTracker,
            AccountStore accounts,
            RememberTokenStore rememberTokens,
            RecordingCommandSink outboundSink,
            CommandCaller playerCaller,
            CommandCaller modCaller,
            CommandCaller ownerCaller,
            CommandCaller consoleCaller)
        {
            this.Database = database;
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
        public AccountStore Accounts { get; }
        public ICommandWorld World { get; private init; } = null!;
        public CarbonDatabase Database { get; private init; } = null!;
        public RememberTokenStore RememberTokens { get; }
        public RecordingCommandSink OutboundSink { get; }
        public CommandCaller PlayerCaller { get; }
        public CommandCaller ModCaller { get; }
        public CommandCaller OwnerCaller { get; }
        public CommandCaller ConsoleCaller { get; }
        public List<(ulong ConnectionId, string Reason)> Disconnected { get; } = [];

        public List<(Guid AccountId, ulong Kept)> DisconnectedAccounts { get; } = [];
        public bool ShutdownRequested { get; set; }

        public void Dispose() => this.Database.Dispose();

        public static DispatcherHarness Create()
        {
            CarbonDatabase database = CarbonDatabase.CreateInMemory();
            RoleCatalog catalog = RoleCatalog.CreateDefault();
            RoleCommandAuthorization auth = new(catalog);
            ConnectionRoleTracker tracker = new(auth);
            AccountStore accounts = database.Accounts;
            RememberTokenStore tokens = database.RememberTokens;
            RecordingCommandSink sink = new();

            ICommandWorld world = Substitute.For<ICommandWorld>();
            world.WorldSeed.Returns(424242UL);
            world.GetWorldSeed(Arg.Any<ulong>()).Returns(424242UL);
            world.TileSize.Returns(32f);
            world.CurrentTick.Returns(100UL);
            world.FlushDirtyPersistenceAsync(default).ReturnsForAnyArgs(Task.CompletedTask);

            ChatParts chat = new(new ChatRules(), sink, null);

            Guid playerAcctId = Guid.NewGuid();
            Guid modAcctId = Guid.NewGuid();
            Guid ownerAcctId = Guid.NewGuid();
            accounts.TryCreateAsync(new AccountRecord(playerAcctId, "normalacct", "NORMALACCT", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false, "player")).GetAwaiter().GetResult();
            accounts.TryCreateAsync(new AccountRecord(modAcctId, "modacct", "MODACCT", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false, "moderator")).GetAwaiter().GetResult();
            accounts.TryCreateAsync(new AccountRecord(ownerAcctId, "owneracct", "OWNERACCT", new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false, "owner")).GetAwaiter().GetResult();

            chat.Presence.OnPlayerEntered(10UL, Guid.NewGuid(), "NormalGuy", 1001UL);
            chat.Presence.OnPlayerEntered(11UL, Guid.NewGuid(), "ModGuy", 1002UL);
            chat.Presence.OnPlayerEntered(12UL, Guid.NewGuid(), "OwnerBoss", 1003UL);

            CompiledRole playerRole = tracker.RegisterSession(10UL, playerAcctId, "normalacct", "player");
            CompiledRole modRole = tracker.RegisterSession(11UL, modAcctId, "modacct", "moderator");
            CompiledRole ownerRole = tracker.RegisterSession(12UL, ownerAcctId, "owneracct", "owner");

            DispatcherHarness? holder = null;
            CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
            {
                World = world,
                Loop = world,
                Sessions = world,
                Roster = chat.Roster,
                ChatModeration = chat.Moderator,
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
                database,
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

        public void SendCommandFeedbackEvent(ulong connectionId, CommandFeedbackCode code, bool isError, string[] args) =>
            this.SentFeedback.Add((connectionId, code, isError, args));

        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing)
        {
        }

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId)
        {
        }

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
        {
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
