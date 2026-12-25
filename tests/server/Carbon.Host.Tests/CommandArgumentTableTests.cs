// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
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
using Carbon.Contracts.Social;
using Carbon.Host.Tests.Fakes;
using Carbon.Infrastructure.Persistence.InMemory;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.Core;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Every built-in command with the forms it takes and what it answers to a missing, a wrong and a surplus word, from a
/// player and from the console (ADR-132). A row is <c>who line =&gt; answer | requests to the world</c>; <c>p</c> is an
/// owner who is in the world, <c>g</c> a plain player, <c>c</c> the console.
/// </summary>
public sealed class CommandArgumentTableTests
{
    private const string TableFile = "CommandArgumentTable.txt";

    [Fact]
    public async Task EveryBuiltInCommand_AnswersItsArgumentsAsTheTableSays()
    {
        string[] rows = await File.ReadAllLinesAsync(Path.Combine(AppContext.BaseDirectory, TableFile)).ConfigureAwait(true);
        List<string> expected = [];
        List<string> actual = [];
        foreach (string row in rows)
        {
            if (row.Length == 0 || row[0] == '#')
            {
                continue;
            }

            string input = row[..row.IndexOf(" => ", StringComparison.Ordinal)];
            expected.Add(row);
            actual.Add(input + " => " + await RunAsync(input[0], input[2..]).ConfigureAwait(true));
        }

        string dump = Environment.GetEnvironmentVariable("CARBON_DUMP_COMMAND_TABLE") ?? string.Empty;
        if (dump.Length > 0)
        {
            await File.WriteAllLinesAsync(dump, actual).ConfigureAwait(true);
        }

        actual.Should().Equal(expected);
    }

    private static async Task<string> RunAsync(char who, string line)
    {
        Harness harness = new();
        CommandCaller caller = who switch
        {
            'c' => harness.Console,
            'g' => harness.Guest,
            _ => harness.Owner,
        };
        CommandOutcome outcome = await harness.Dispatcher.ExecuteAsync(caller, line).ConfigureAwait(true);

        StringBuilder text = new(Describe(outcome));
        foreach (string effect in harness.Effects)
        {
            _ = text.Append(" | ").Append(effect);
        }

        return text.ToString();
    }

    private static string Describe(CommandOutcome outcome)
    {
        // The lines of /help are the usage of each command; the table of the commands below covers those.
        string args = outcome.Code == CommandFeedbackCode.HelpEntry ? "…" : string.Join(';', outcome.Args ?? []);
        string text = $"{outcome.Code}{(outcome.IsError ? "!" : string.Empty)}({args})";
        return outcome.AdditionalLines is { Count: > 0 } more
            ? text + " +" + string.Join(" +", more.Select(Describe))
            : text;
    }

    private sealed class Harness
    {
        public Harness()
        {
            RoleCatalog catalog = RoleCatalog.CreateDefault();
            RoleCommandAuthorization authorization = new(catalog);
            ConnectionRoleTracker tracker = new(authorization);

            IAuthoritativeWorld world = Substitute.For<IAuthoritativeWorld>();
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
            ChatService chat = new(new ChatRules(), chatSink, Substitute.For<INearbyPlayerQuery>(), null, () => 100UL);
            InMemoryAccountStore accounts = new();

            CommandCaller Join(ulong connection, string name, string role)
            {
                Guid account = Guid.NewGuid();
                _ = accounts.TryCreateAsync(new AccountRecord(account, name, name.ToUpperInvariant(), default, [1], DateTimeOffset.UnixEpoch, false, role))
                    .GetAwaiter().GetResult();
                chat.OnPlayerEntered(connection, Guid.NewGuid(), name, 1000UL + connection);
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
            backup.BackupAsync(default).ReturnsForAnyArgs(Task.FromResult((true, "written")));

            this.Dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
            {
                World = world,
                ZoneTransfer = transfer,
                Roster = chat,
                ChatModeration = chat,
                OutboundSink = Substitute.For<ICommandOutboundSink>(),
                Authorization = authorization,
                RoleTracker = tracker,
                Accounts = accounts,
                RememberTokens = new InMemoryRememberTokenStore(),
                Logger = NullLogger.Instance,
                ServerLifecycle = lifecycle,
                ServerStatus = status,
                ServerBackup = backup,
                StopCountdown = new StopCountdown(_ => { }, () => { }, new ShutdownDoors(), [], [], TimeProvider.System),
                ChatEvidence = Substitute.For<IChatEvidence>(),
                Notices = Substitute.For<ISystemNoticeService>(),
            });
        }

        public CommandDispatcher Dispatcher { get; }
        public CommandCaller Owner { get; }
        public CommandCaller Guest { get; }
        public CommandCaller Console { get; }
        public List<string> Effects { get; } = [];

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
    }

    private sealed class AnnouncementSink(List<string> effects) : IChatOutboundSink
    {
        public void SendChatMessage(ReadOnlySpan<ulong> recipientConnectionIds, ChatChannel channel, ulong senderId, string senderName, string text, ulong serverTick, bool isOutgoing)
        {
            if (!isOutgoing)
            {
                effects.Add($"Chat({channel},{text})");
            }
        }

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
            effects.Add($"Notice({kind},{string.Join(';', args)})");

        public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedList(ulong connectionId, string[] names)
        {
        }
    }
}
