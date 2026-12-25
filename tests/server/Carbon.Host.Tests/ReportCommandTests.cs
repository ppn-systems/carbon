// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Permissions;
using Carbon.Contracts.Social;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary><c>/report</c>: which lines are kept and for how long, the limits, the warning it writes and who hears of it.</summary>
public sealed class ReportCommandTests
{
    private const ulong Ann = 1UL;
    private const ulong Bob = 2UL;
    private const ulong Mod = 3UL;

    private static readonly Guid s_annId = Guid.NewGuid();
    private static readonly Guid s_bobId = Guid.NewGuid();
    private static readonly Guid s_modId = Guid.NewGuid();

    [Fact]
    public async Task Report_WritesOneWarningWithChannelLinesAndOnlyWhispersTheReporterReceived()
    {
        Harness h = new();
        await h.Say(Bob, ChatChannel.World, "to everyone").ConfigureAwait(true);
        await h.Say(Bob, ChatChannel.Nearby, "to those near").ConfigureAwait(true);
        await h.Say(Bob, ChatChannel.Whisper, "to the reporter", "ann").ConfigureAwait(true);
        await h.Say(Bob, ChatChannel.Whisper, "to somebody else", "mod").ConfigureAwait(true);
        await h.Chat.BlockLists.SetBlockedAsync(Ann, "bob", block: true).ConfigureAwait(true);
        await h.Say(Bob, ChatChannel.Whisper, "blocked before it arrived", "ann").ConfigureAwait(true);
        await h.Say(Ann, ChatChannel.World, "the reporter's own line").ConfigureAwait(true);

        CommandOutcome outcome = await h.Report("Ann", "/report bob being rude").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.ReportSent);
        outcome.Args.Should().Equal("bob");
        string warning = h.Logger.Warnings.Should().ContainSingle().Which;
        warning.Should().Contain("Reporter=ann ").And.Contain($"ReporterAccount={h.Accounts[Ann]}")
            .And.Contain("Target=bob ").And.Contain($"TargetAccount={h.Accounts[Bob]}").And.Contain("Reason=being rude ")
            .And.Contain("[2026-12-01 12:00:00Z World] to everyone | [")
            .And.Contain("Nearby] to those near").And.Contain("Whisper] to the reporter")
            .And.NotContain("somebody else").And.NotContain("blocked before").And.NotContain("own line");
    }

    [Fact]
    public async Task Report_KeepsTheLastTenLines()
    {
        Harness h = new();
        for (int i = 0; i < 12; i++)
        {
            await h.Say(Bob, ChatChannel.World, $"line number {i:00}").ConfigureAwait(true);
            h.Time.Advance(TimeSpan.FromSeconds(30));
        }

        _ = await h.Report("Ann", "/report bob spam").ConfigureAwait(true);

        h.Evidence.TryGetReportSubject("bob", s_annId, out ReportSubject subject).Should().BeTrue();
        subject.Lines.Select(line => line.Text).Should().Equal(Enumerable.Range(2, 10).Select(i => $"line number {i:00}"));
    }

    [Theory]
    [InlineData("/report", CommandFeedbackCode.InvalidSyntax)]
    [InlineData("/report bob", CommandFeedbackCode.InvalidSyntax)]
    [InlineData("/report nobody spam", CommandFeedbackCode.PlayerNotFound)]
    [InlineData("/report ANN spam", CommandFeedbackCode.ReportSelf)]
    public async Task Report_Refused_WritesNothing(string command, CommandFeedbackCode expected)
    {
        ArgumentNullException.ThrowIfNull(command);
        Harness h = new();

        CommandOutcome outcome = await h.Report("Ann", command).ConfigureAwait(true);

        outcome.Code.Should().Be(expected);
        h.Logger.Warnings.Should().BeEmpty();
        h.Notices.Should().BeEmpty();
    }

    [Theory]
    [InlineData(200, CommandFeedbackCode.ReportSent)]
    [InlineData(201, CommandFeedbackCode.InvalidArgument)]
    public async Task Report_ReasonLength(int length, CommandFeedbackCode expected)
    {
        Harness h = new();

        CommandOutcome outcome = await h.Report("Ann", "/report bob " + new string('a', length)).ConfigureAwait(true);

        outcome.Code.Should().Be(expected);
    }

    [Fact]
    public async Task Report_ThreeInTenMinutesPerReporter_RefusedOnesDoNotCount()
    {
        Harness h = new();
        _ = await h.Report("Ann", "/report nobody spam").ConfigureAwait(true);
        for (int i = 0; i < ReportQuota.MaxReports; i++)
        {
            (await h.Report("Ann", "/report bob spam").ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.ReportSent);
            h.Time.Advance(TimeSpan.FromMinutes(1));
        }

        CommandOutcome fourth = await h.Report("Ann", "/report bob spam").ConfigureAwait(true);
        fourth.Code.Should().Be(CommandFeedbackCode.ReportLimit);
        fourth.Args.Should().Equal("3", "10");
        h.Logger.Warnings.Should().HaveCount(3);
        (await h.Report("Bob", "/report ann spam").ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.ReportSent, "the limit is per reporter");

        h.Time.Advance(TimeSpan.FromMinutes(7));

        (await h.Report("Ann", "/report bob spam").ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.ReportSent);
        (await h.Report("Ann", "/report bob spam").ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.ReportLimit);
    }

    [Fact]
    public async Task Report_TargetGoneUnderTenMinutes_IsStillReportedWithItsLinesAndAccount()
    {
        Harness h = new();
        await h.Say(Bob, ChatChannel.World, "said and left").ConfigureAwait(true);
        h.Chat.Presence.OnPlayerLeft(Bob);
        h.Time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));

        CommandOutcome outcome = await h.Report("Ann", "/report bob spam").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.ReportSent);
        h.Logger.Warnings.Single().Should().Contain("said and left").And.Contain($"TargetAccount={h.Accounts[Bob]}");
    }

    [Fact]
    public async Task Report_TargetGoneTenMinutes_IsNotFoundAndItsLinesAreDropped()
    {
        Harness h = new();
        await h.Say(Bob, ChatChannel.World, "said and left").ConfigureAwait(true);
        h.Chat.Presence.OnPlayerLeft(Bob);
        h.Time.Advance(TimeSpan.FromMinutes(10));

        await h.Say(Ann, ChatChannel.World, "somebody else talks").ConfigureAwait(true);

        h.Evidence.DepartedCount.Should().Be(0);
        (await h.Report("Ann", "/report bob spam").ConfigureAwait(true)).Code.Should().Be(CommandFeedbackCode.PlayerNotFound);
    }

    [Fact]
    public async Task Report_TargetBackWithinTenMinutes_KeepsTheEarlierLines()
    {
        Harness h = new();
        await h.Say(Bob, ChatChannel.World, "before leaving").ConfigureAwait(true);
        h.Chat.Presence.OnPlayerLeft(Bob);
        h.Time.Advance(TimeSpan.FromMinutes(5));
        h.Chat.Presence.OnPlayerEntered(Bob, s_bobId, "bob", 102UL);
        h.Time.Advance(TimeSpan.FromMinutes(30));

        _ = await h.Report("Ann", "/report bob spam").ConfigureAwait(true);

        h.Logger.Warnings.Single().Should().Contain("before leaving");
    }

    [Fact]
    public async Task Report_TheReason_IsCleanedAsAChatLineForTheLogAndTheModerators()
    {
        Harness h = new();
        h.MakeModerator(Mod);

        _ = await h.Report("Ann", "/report bob fake\u001b[2Jline\u202etext\u2028here").ConfigureAwait(true);

        h.Logger.Warnings.Single().Should().Contain("Reason=fake[2Jlinetext here ");
        h.Notices.Should().ContainSingle().Which.Args.Should().Be("ann|bob|fake[2Jlinetext here");
    }

    [Fact]
    public async Task Report_FromASignedInClientWithNoCharacterInTheWorld_IsRefused()
    {
        Harness h = new();
        h.Chat.Presence.OnPlayerLeft(Ann);

        CommandOutcome outcome = await h.Report("Ann", "/report bob spam").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.TargetUnavailable);
        h.Logger.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void CollectFor_AWhisperThatReachedNobody_IsNeverShown()
    {
        Harness h = new();
        h.Evidence.LineSent(Bob, ChatChannel.Whisper, "to nobody", Guid.Empty);

        h.Evidence.TryGetReportSubject("bob", Guid.Empty, out ReportSubject subject).Should().BeTrue();

        subject.Lines.Should().BeEmpty();
    }

    [Fact]
    public async Task Report_AReasonWithNothingPrintable_IsASyntaxError()
    {
        Harness h = new();

        CommandOutcome outcome = await h.Report("Ann", "/report bob \u200b\u202e\u0007").ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.InvalidSyntax);
        h.Logger.Warnings.Should().BeEmpty();
    }

    [Theory]
    [InlineData("a\r\nb", @"a\u000D\u000Ab")]
    [InlineData("a\u2028b\tc", @"a\u2028b\u0009c")]
    [InlineData("tiếng Việt, nguyên vẹn", "tiếng Việt, nguyên vẹn")]
    public void LogText_Escape(string typed, string written) => LogText.Escape(typed).Should().Be(written);

    [Fact]
    public void CommandAudit_EscapesTheTypedCommand()
    {
        RecordingLogger logger = new();
        CommandCaller caller = new(Ann, Guid.NewGuid(), "ann", RoleCatalog.CreateDefault().ResolveRoleOrDefault(null));

        new CommandAuditLogger(logger).LogResult(caller, "/report bob x\u001by", CommandFeedbackCode.ReportSent);

        logger.Information.Single().Should().Contain(@"x\u001By").And.NotContain("\u001b");
    }

    [Fact]
    public async Task Report_TellsThoseWhoMayMuteOneLine_AndTheTargetNothing()
    {
        Harness h = new();
        h.MakeModerator(Mod);
        h.MakeModerator(Bob);
        h.Notices.Clear();

        _ = await h.Report("Ann", "/report bob being rude").ConfigureAwait(true);

        h.Notices.Should().ContainSingle().Which.Should().Be((Mod, SystemNoticeKind.PlayerReported, "ann|bob|being rude"));
    }

    [Fact]
    public void DefaultRoles_LetAPlayerReport()
    {
        RoleCatalog shipped = RoleCatalogLoader.Load(GameConfigStore.Load(RepositoryPaths.ConfigDirectory).Catalog);

        shipped.ResolveRoleOrDefault(null).HasPermission(CommandPermissions.Report).Should().BeTrue();
        shipped.ResolveRoleOrDefault(null).HasPermission(CommandPermissions.Mute).Should().BeFalse();
        RoleCatalog.CreateDefault().ResolveRoleOrDefault(null).HasPermission(CommandPermissions.Report).Should().BeTrue();
    }

    private sealed class Harness
    {
        private readonly ReportCommands _commands;
        private readonly IConnectionRoleTracker _roles = Substitute.For<IConnectionRoleTracker>();
        private readonly RoleCatalog _catalog = RoleCatalog.CreateDefault();

        public Harness()
        {
            this.Evidence = new ChatEvidenceLog(this.Time) { AccountOfConnection = connection => this.Accounts[connection] };
            this.Chat = new ChatParts(new ChatRules(), this.Sink, null, () => 1UL, this.Time, evidence: this.Evidence);
            this.Router = this.Chat.Router(new Everyone());
            _ = _roles.ResolveConnectionRole(default).ReturnsForAnyArgs(_catalog.ResolveRoleOrDefault(null));
            this.Chat.Presence.OnPlayerEntered(Ann, s_annId, "ann", 101UL);
            this.Chat.Presence.OnPlayerEntered(Bob, s_bobId, "bob", 102UL);
            this.Chat.Presence.OnPlayerEntered(Mod, s_modId, "mod", 103UL);
            _commands = new ReportCommands(this.Evidence, this.Chat.Roster, _roles, this.Chat.Notices, this.Time, this.Logger);
        }

        public Dictionary<ulong, Guid> Accounts { get; } = new() { [Ann] = Guid.NewGuid(), [Bob] = Guid.NewGuid(), [Mod] = Guid.NewGuid() };

        public NoticeSink Sink { get; } = new();

        public List<(ulong To, SystemNoticeKind Kind, string Args)> Notices => this.Sink.Notices;

        public ManualTime Time { get; } = new();

        public RecordingLogger Logger { get; } = new();

        public ChatParts Chat { get; }

        public ChatRouter Router { get; }

        public ChatEvidenceLog Evidence { get; }

        public void MakeModerator(ulong connectionId)
        {
            _catalog.TryGetRole("moderator", out CompiledRole? moderator).Should().BeTrue();
            _ = _roles.ResolveConnectionRole(connectionId).Returns(moderator);
        }

        public ValueTask Say(ulong from, ChatChannel channel, string text, string? to = null) => this.Router.SubmitAsync(from, channel, to, text);

        public Task<CommandOutcome> Report(string name, string raw)
        {
            ulong connection = string.Equals(name, "Ann", StringComparison.Ordinal) ? Ann : Bob;
            // With no character in the world the dispatcher names the caller by the account.
            if (!this.Chat.Roster.TryGetCharacterName(connection, out string characterName))
            {
                characterName = name;
            }

            CommandCaller caller = new(connection, this.Accounts[connection], characterName, _catalog.ResolveRoleOrDefault(null));
            string[] parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return _commands.CreateCommands(new CommandBinder(this.Chat.Roster))[0].ExecuteAsync(new CommandInvocation(caller, "report", parts[1..], raw), CancellationToken.None);
        }
    }

    private sealed class Everyone : INearbyPlayerQuery
    {
        public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> results) => ValueTask.FromResult(true);
    }

    private sealed class NoticeSink : IChatOutboundSink
    {
        public List<(ulong To, SystemNoticeKind Kind, string Args)> Notices { get; } = [];

        public void SendChatMessage(
            ReadOnlySpan<ulong> recipientConnectionIds,
            ChatChannel channel,
            ulong senderNetworkId,
            string senderName,
            string text,
            ulong serverTick,
            bool isOutgoing)
        {
        }

        public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick) =>
            this.Notices.Add((recipientConnectionIds[0], kind, string.Join('|', args)));

        public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
        {
        }

        public void SendBlockedList(ulong connectionId, string[] names)
        {
        }
    }

    private sealed class ManualTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public List<string> Information { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            List<string>? into = logLevel == LogLevel.Warning ? this.Warnings : logLevel == LogLevel.Information ? this.Information : null;
            into?.Add(formatter(state, exception));
        }
    }
}
