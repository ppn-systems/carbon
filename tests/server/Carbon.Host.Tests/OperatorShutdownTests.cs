// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Host.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Commands;
using Carbon.Application.Permissions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Social;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Security;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Stopping with notice: the countdown, <c>/stop</c>, <c>/status</c>, <c>/backup</c> and the closed doors.</summary>
public sealed class OperatorShutdownTests
{
    private sealed class Countdown
    {
        public Countdown()
        {
            ServerTexts texts = ServerTexts.Load();
            this.Subject = new StopCountdown(
                this.Lines.Add,
                () => this.Stops++,
                this.Doors,
                texts.Lines("server.stop_in"),
                texts.Lines("server.stop_cancelled"),
                this.Time);
        }

        public ManualClock Time { get; } = new();

        public List<string> Lines { get; } = [];

        public ShutdownDoors Doors { get; } = new();

        public int Stops { get; private set; }

        public StopCountdown Subject { get; }

        public void Run(int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                this.Time.Advance(TimeSpan.FromSeconds(1));
                this.Subject.Advance();
            }
        }
    }

    [Fact]
    public void Countdown_AnnouncesEveryMarkInBothLanguages_ClosesInTheLastMinute_AndStopsOnce()
    {
        Countdown c = new();

        c.Subject.Start(900).Should().BeTrue();
        c.Run(839);
        c.Doors.IsClosed.Should().BeFalse("61 s are left");
        c.Run(1);
        c.Doors.IsClosed.Should().BeTrue("60 s are left");
        c.Run(59);
        c.Stops.Should().Be(0);
        c.Run(5);

        c.Stops.Should().Be(1);
        int[] marks = [900, 600, 300, 120, 60, 30, 10, 5];
        List<string> expected = [];
        foreach (int mark in marks)
        {
            expected.Add($"The server stops in {mark} s.");
            expected.Add($"Máy chủ sẽ dừng sau {mark} giây.");
        }

        c.Lines.Should().Equal(expected);
    }

    [Fact]
    public void Countdown_Cancelled_OpensTheDoorsAndNeverStops()
    {
        Countdown c = new();
        c.Subject.Start(30);
        c.Doors.IsClosed.Should().BeTrue();

        c.Subject.Cancel().Should().BeTrue();
        c.Run(60);

        c.Doors.IsClosed.Should().BeFalse();
        c.Stops.Should().Be(0);
        c.Lines.Should().EndWith(["The server stop was cancelled.", "Đã hủy lệnh dừng máy chủ."]);
        c.Subject.Cancel().Should().BeFalse("nothing is running");
    }

    [Fact]
    public void Termination_WaitsOnlyForTheNotice_AndASecondSignalDoesNotWait()
    {
        Countdown none = new();
        none.Subject.TryTerminate(0).Should().BeFalse("no notice is set");

        Countdown c = new();
        c.Subject.Start(600);
        c.Subject.TryTerminate(15).Should().BeTrue();
        c.Subject.TryTerminate(15).Should().BeFalse("the second signal stops at once");
        c.Subject.Cancel().Should().BeFalse("a signal cannot be called off");
        c.Subject.Start(600).Should().BeFalse("nor put off");
        c.Run(15);
        c.Stops.Should().Be(1);

        Countdown sooner = new();
        sooner.Subject.Start(10);
        sooner.Run(5);
        sooner.Subject.TryTerminate(15).Should().BeTrue();
        sooner.Run(5);
        sooner.Stops.Should().Be(1, "a signal never lengthens a stop that is nearer");
    }

    [Theory]
    [InlineData("/stop 9")]
    [InlineData("/stop 3601")]
    [InlineData("/stop soon")]
    [InlineData("/stop -30")]
    public async Task Stop_WithADelayOutsideTheRange_IsRefused(string command)
    {
        Countdown c = new();
        (CommandDispatcher dispatcher, IServerLifecyclePort lifecycle) = Dispatcher(c.Subject);

        CommandOutcome outcome = await dispatcher.ExecuteAsync(Caller("owner"), command);

        outcome.Code.Should().Be(CommandFeedbackCode.InvalidArgument);
        c.Run(3600);
        c.Stops.Should().Be(0);
        lifecycle.DidNotReceive().RequestShutdown();
    }

    [Theory]
    [InlineData(10)]
    [InlineData(3600)]
    public async Task Stop_WithADelay_StopsWhenItRunsOut_AndCancelCallsItOff(int seconds)
    {
        Countdown c = new();
        (CommandDispatcher dispatcher, IServerLifecyclePort lifecycle) = Dispatcher(c.Subject);

        (await dispatcher.ExecuteAsync(Caller("owner"), $"/stop {seconds}")).Code.Should().Be(CommandFeedbackCode.None, "the announcement is the answer");
        c.Run(seconds - 1);
        c.Stops.Should().Be(0);
        c.Run(1);
        c.Stops.Should().Be(1);
        lifecycle.DidNotReceive().RequestShutdown();

        (await dispatcher.ExecuteAsync(Caller("owner"), $"/stop {seconds}")).IsError.Should().BeFalse();
        (await dispatcher.ExecuteAsync(Caller("owner"), "/stop cancel")).IsError.Should().BeFalse();
        c.Run(seconds);
        c.Stops.Should().Be(1);
        (await dispatcher.ExecuteAsync(Caller("owner"), "/stop cancel")).IsError.Should().BeTrue();
    }

    [Fact]
    public async Task Stop_WithoutADelay_StopsAtOnce()
    {
        (CommandDispatcher dispatcher, IServerLifecyclePort lifecycle) = Dispatcher(new Countdown().Subject);

        CommandOutcome outcome = await dispatcher.ExecuteAsync(Caller("owner"), "/stop");
        outcome.Code.Should().Be(CommandFeedbackCode.ServerStopping);
        outcome.AfterAnswer!.Invoke();

        lifecycle.Received(1).RequestShutdown();
    }

    [Theory]
    [InlineData("/status")]
    [InlineData("/backup")]
    public async Task StatusAndBackup_AreForTheOwnerAndTheConsoleOnly(string command)
    {
        (CommandDispatcher dispatcher, _) = Dispatcher(new Countdown().Subject);

        (await dispatcher.ExecuteAsync(Caller("admin"), command)).Code.Should().Be(CommandFeedbackCode.PermissionDenied);
        (await dispatcher.ExecuteAsync(Caller("owner"), command)).IsError.Should().BeFalse();
        CommandOutcome console = await dispatcher.ExecuteAsync(
            CommandCaller.CreateConsole(new RoleCommandAuthorization(RoleCatalog.CreateDefault()).ResolveRole("owner")), command);
        console.Code.Should().Be(CommandFeedbackCode.ModScriptMessage);
        console.Args.Should().Equal(command == "/status" ? "players=1" : "written");
    }

    [Fact]
    public async Task SignIn_WhileTheServerCloses_IsRefused_ByPasswordAndByRememberedToken()
    {
        InMemoryRememberTokenStore tokens = new();
        using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
        using Carbon.Infrastructure.Persistence.PersistenceStores stores = await database.OpenWithSchemaAsync();
        using TestAccounts auth = new(stores.Accounts, stores.Characters, new Pbkdf2PasswordHasher(), rememberTokens: tokens);
        AuthOutcome registered = await auth.Registration.RegisterAsync("closer", "secret-pass-1", WireProtocol.Version, null);
        RememberTokenIssue issued = await auth.SignIn.IssueRememberTokenAsync(registered.AccountId);

        auth.Doors.IsClosed = true;

        (await auth.Registration.RegisterAsync("late", "secret-pass-1", WireProtocol.Version, null)).Status.Should().Be(AuthStatus.ServerClosing);
        (await stores.Accounts.FindByUsernameAsync("LATE")).Should().BeNull("a refused registration creates nothing");
        (await auth.SignIn.LoginAsync("closer", "secret-pass-1", WireProtocol.Version, null)).Status.Should().Be(AuthStatus.ServerClosing);
        (await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version)).Status.Should().Be(AuthStatus.ServerClosing);
        auth.Doors.IsClosed = false;
        (await auth.SignIn.LoginWithRememberTokenAsync(issued.Token, WireProtocol.Version)).Status.Should().Be(AuthStatus.Ok, "the token was kept");
    }

    private static CommandCaller Caller(string role) =>
        new(7UL, Guid.NewGuid(), "Op", new RoleCommandAuthorization(RoleCatalog.CreateDefault()).ResolveRole(role));

    private static (CommandDispatcher, IServerLifecyclePort) Dispatcher(StopCountdown countdown)
    {
        IServerLifecyclePort lifecycle = Substitute.For<IServerLifecyclePort>();
        IServerStatusPort status = Substitute.For<IServerStatusPort>();
        status.DescribeStatus().Returns(["players=1"]);
        IServerBackupPort backup = Substitute.For<IServerBackupPort>();
        backup.BackupAsync(Arg.Any<System.Threading.CancellationToken>()).Returns(Task.FromResult((true, "written")));
        RoleCommandAuthorization authorization = new(RoleCatalog.CreateDefault());
        ICommandWorld commandWorld = Substitute.For<ICommandWorld>();
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = commandWorld,
            Loop = commandWorld,
            Sessions = commandWorld,
            Roster = Substitute.For<IOnlinePlayerRoster>(),
            ChatModeration = Substitute.For<IChatModerationService>(),
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = authorization,
            RoleTracker = new ConnectionRoleTracker(authorization),
            Accounts = Substitute.For<IAccountStore>(),
            RememberTokens = new InMemoryRememberTokenStore(),
            ServerLifecycle = lifecycle,
            StopCountdown = countdown,
            ServerStatus = status,
            ServerBackup = backup,
        });
        return (dispatcher, lifecycle);
    }
}
