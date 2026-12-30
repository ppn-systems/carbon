// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Permissions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.Core;

namespace Carbon.Host.Tests.Fakes;

/// <summary>Every built-in command wired to doubles; what reaches the world is written to <see cref="Effects"/>.</summary>
internal sealed class CommandHarness : IDisposable
{
    private readonly CarbonDatabase _db = CarbonDatabase.CreateInMemory();

    public CommandHarness()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();
        RoleCommandAuthorization authorization = new(catalog);
        ConnectionRoleTracker tracker = new(authorization);

        ICommandWorld world = Substitute.For<ICommandWorld>();
        IWorldZoneTransferService transfer = Substitute.For<IWorldZoneTransferService>();
        world.TileSize.Returns(32f);
        world.TickRate.Returns((ushort)30);
        world.CurrentTick.Returns(100UL);
        world.WorldIds.Returns(["skyhaven", "overworld"]);
        world.GetWorldSeed(Arg.Any<ulong>()).Returns(7UL);
        world.FlushDirtyPersistenceAsync(Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        Stub(
            () => world.SubmitAdminActionAsync(Arg.Any<WorldAdminRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()),
            call => new ValueTask<WorldAdminOutcome>(this.Answer(call.Arg<WorldAdminRequest>())));
        Stub(
            () => world.SubmitSeasonSwitchAsync(Arg.Any<ulong>(), Arg.Any<SeasonKind?>()),
            call =>
            {
                this.Effects.Add($"Season({call.Args()[1]})");
                return new ValueTask<WorldMutationOutcome>(new WorldMutationOutcome(OpStatus.Ok, 1U));
            });

        Stub(
            () => transfer.SubmitAdminWorldTransferAsync(Arg.Any<ulong>(), Arg.Any<string>(), Arg.Any<Vector2?>(), Arg.Any<CancellationToken>()),
            call =>
            {
                this.Effects.Add($"Transfer({call.ArgAt<ulong>(0)},{call.ArgAt<string>(1)})");
                return new ValueTask<WorldTransferOutcome>(new WorldTransferOutcome(OpStatus.Ok, call.ArgAt<string>(1)));
            });

        AnnouncementSink chatSink = new(this.Effects);
        ChatParts chat = new(new ChatRules(), chatSink, null);
        AccountStore accounts = _db.Accounts;

        CommandCaller Join(ulong connection, string name, string role)
        {
            Guid account = Guid.NewGuid();
            _ = accounts.TryCreateAsync(new AccountRecord(account, name, name.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false, role))
                .GetAwaiter().GetResult();
            chat.Presence.OnPlayerEntered(connection, Guid.NewGuid(), name, 1000UL + connection);
            return new CommandCaller(connection, account, name, tracker.RegisterSession(connection, account, name, role));
        }

        this.Owner = Join(10UL, "Hero", "owner");
        _ = Join(11UL, "Alice", "player");
        _ = Join(12UL, "Bob", "player");
        this.Guest = Join(13UL, "Gus", "player");
        this.Console = CommandCaller.CreateConsole(this.Owner.Role);

        IServerLifecyclePort lifecycle = Substitute.For<IServerLifecyclePort>();
        lifecycle.ReloadConfig().Returns((true, 7U, string.Empty));
        IServerStatusPort status = Substitute.For<IServerStatusPort>();
        status.DescribeStatus().Returns(["up=1"]);
        IServerBackupPort backup = Substitute.For<IServerBackupPort>();
        backup.BackupAsync().Returns(Task.FromResult((true, "written")));

        this.Dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = world,
            Loop = world,
            Sessions = world,
            ZoneTransfer = transfer,
            Roster = chat.Roster,
            ChatModeration = chat.Moderator,
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = authorization,
            RoleTracker = tracker,
            Accounts = accounts,
            RememberTokens = _db.RememberTokens,
            Logger = NullLogger.Instance,
            ServerLifecycle = lifecycle,
            ServerStatus = status,
            ServerBackup = backup,
            StopCountdown = new StopCountdown(_ => { }, () => { }, new ShutdownDoors(), [], [], new ManualClock()),
            ChatEvidence = Substitute.For<IChatEvidence>(),
            Notices = Substitute.For<ISystemNoticeService>(),
        });
    }

    public CommandDispatcher Dispatcher { get; }
    public CommandCaller Owner { get; }
    public CommandCaller Guest { get; }
    public CommandCaller Console { get; }
    public List<string> Effects { get; } = [];

    public void Dispose() => _db.Dispose();

    // Generic, so that the setup of a ValueTask method is not read as a ValueTask left unawaited.
    private static void Stub<T>(Func<T> call, Func<CallInfo, T> answer) => call().Returns(answer);

    private WorldAdminOutcome Answer(WorldAdminRequest request)
    {
        if (request.Kind == WorldAdminActionKind.ResolvePlayerSelector)
        {
            return new WorldAdminOutcome(OpStatus.Ok, "2", "11|Alice\n12|Bob");
        }

        this.Effects.Add(string.Create(
            CultureInfo.InvariantCulture,
            $"{request.Kind}({request.TargetConnectionId},{request.StringArg0},{request.FloatArg0},{request.FloatArg1},{request.IntArg0},{request.IntArg1},{request.BoolArg},{request.Weather})"));
        return new WorldAdminOutcome(OpStatus.Ok, "a0", "a1", "a2", "a3");
    }

    private sealed class AnnouncementSink(List<string> effects) : IChatOutboundSink
    {
        public void SendChatMessageEvent(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, bool isOutgoing)
        {
            if (!isOutgoing)
            {
                effects.Add($"Chat({channel},{text})");
            }
        }

        public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId) =>
            effects.Add($"Notice({kind},{string.Join(';', args)})");

        public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
        {
        }
    }
}
