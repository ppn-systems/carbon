// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Identity.Security;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;
using Carbon.Combat.Duels;
using Carbon.Combat.War;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Creatures.Components;
using Carbon.Host.Composition.Commands;
using Carbon.Host.Configuration;
using Carbon.Host.Security;
using Carbon.Host.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Operator commands against duels, wars, sign-in and reload (prompt 104).</summary>
public sealed class OperatorCommandTests
{
    [Theory]
    [InlineData("/tp Ann0 1000001 0", "1000001")]
    [InlineData("/tp Ann0 0 -2147483648", "-2.1474836E+09")]
    [InlineData("/tp Ann0 ~2000000 ~", null)]
    [InlineData("/tp Ann0 ~ ~-2000000", null)]
    [InlineData("/summon {0} 2147483648 0", "2.1474836E+09")]
    [InlineData("/summon {0} 0 -3000000", "-3000000")]
    public async Task TileBeyondTheLimit_IsRefused_AndNothingChanges(string command, string? named)
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ulong player = (await op.Fixture.GuildAsync("Ann", 1).ConfigureAwait(true))[0];
        Vector2 before = op.Fixture.Position(player);
        int monsters = op.Fixture.Town.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots.Length;
        command = string.Format(CultureInfo.InvariantCulture, command, "wild_slime");

        // Relative tiles need a caller who stands somewhere.
        CommandOutcome outcome = await op.RunAsync(command, command.Contains('~', StringComparison.Ordinal) || command.StartsWith("/summon", StringComparison.Ordinal) ? player : null).ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.InvalidArgument);
        if (named is not null)
        {
            outcome.Args[0].Should().Be(named);
        }
        else
        {
            Math.Abs(float.Parse(outcome.Args[0], CultureInfo.InvariantCulture)).Should().BeGreaterThan(1_000_000f);
        }

        op.Fixture.Position(player).Should().Be(before);
        op.Fixture.Town.Simulation.Entities.GetPool<MonsterComponent>().EntitySlots.Length.Should().Be(monsters);
    }

    [Fact]
    public async Task TileAtTheLimit_IsAccepted_AndTheWorldKeepsTicking()
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ulong player = (await op.Fixture.GuildAsync("Ann", 1).ConfigureAwait(true))[0];

        CommandOutcome outcome = await op.RunAsync("/tp Ann0 1000000 -1000000").ConfigureAwait(true);
        await Eventually.CompletesAsync(Task.Run(() => op.Step(3)), "the tick ends").ConfigureAwait(true);

        outcome.IsError.Should().BeFalse();
        op.Fixture.Position(player).X.Should().BeGreaterThan(31_000_000f);
    }

    [Theory]
    [InlineData(7e10f)]
    [InlineData(-7e10f)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NaN)]
    public async Task APositionNoCommandWouldSet_DoesNotStopTheTick(float coordinate)
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ulong player = (await op.Fixture.GuildAsync("Ann", 1).ConfigureAwait(true))[0];
        op.Fixture.Place(player, new Vector2(coordinate, coordinate));

        Func<Task> tick = () => Eventually.CompletesAsync(Task.Run(() => op.Step(3)), "the tick ends");

        await tick.Should().NotThrowAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task Kick_KeepsTheAccountOut_ByPasswordAndToken_ForSixtySeconds()
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ManualClock clock = new(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        using TestAccounts auth = new(op.Fixture.Database.Accounts, op.Fixture.Characters, new Pbkdf2PasswordHasher(), clock, rememberTokens: op.Fixture.Database.RememberTokens);
        AuthOutcome account = await auth.Registration.RegisterAsync("kicked", "password123", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);
        RememberTokenIssue remembered = await auth.RememberTokens.IssueAsync(account.AccountId).ConfigureAwait(true);
        ulong player = (await op.Fixture.GuildAsync("Ann", 1).ConfigureAwait(true))[0];
        op.UseSignIns(auth.Kicked);
        op.Roles.RegisterSession(player, account.AccountId, "kicked", "player");

        CommandOutcome kick = await op.RunAsync("/kick Ann0", role: "moderator").ConfigureAwait(true);

        kick.Code.Should().Be(CommandFeedbackCode.PlayerKicked);
        async Task<(AuthStatus Password, AuthStatus Token)> SignInAsync() => (
            (await auth.SignIn.LoginAsync("kicked", "password123", WireProtocol.Version, "10.0.0.1").ConfigureAwait(true)).Status,
            (await auth.SignIn.LoginWithRememberTokenAsync(remembered.Token, WireProtocol.Version).ConfigureAwait(true)).Status);
        (await SignInAsync().ConfigureAwait(true)).Should().Be((AuthStatus.Locked, AuthStatus.Locked));
        (await auth.SignIn.LoginAsync("kicked", "wrong-password", WireProtocol.Version, "10.0.0.1").ConfigureAwait(true)).Status
            .Should().Be(AuthStatus.InvalidCredentials, "a stranger learns nothing from the mark");
        clock.Now += KickedAccounts.Duration - TimeSpan.FromSeconds(1);
        (await SignInAsync().ConfigureAwait(true)).Should().Be((AuthStatus.Locked, AuthStatus.Locked));
        clock.Now += TimeSpan.FromSeconds(1);
        (await SignInAsync().ConfigureAwait(true)).Should().Be((AuthStatus.Ok, AuthStatus.Ok));
    }

    [Theory]
    [InlineData("{ broken", false, "roles.json")]
    [InlineData("", false, "roles.json")]
    [InlineData(null, true, "progression")]
    public async Task Reload_ThatCannotTakeBoth_TakesNeither_AndNamesWhatWasRefused(string? roles, bool breakConfig, string refused)
    {
        using ReloadFiles files = new();
        files.WriteRoles(roles ?? ReloadFiles.ModeratorsMayBan);
        files.EditProgression(breakConfig ? "\"critChance\": 3," : "\"critChance\": 0.4,");
        RoleCommandAuthorization before = files.Authorization;
        IRoleCatalog catalog = before.CurrentCatalog;
        uint manifest = files.Config.ManifestVersion;

        CommandOutcome outcome = await files.ReloadAsync().ConfigureAwait(true);

        outcome.IsError.Should().BeTrue();
        outcome.Code.Should().Be(CommandFeedbackCode.InvalidArgument);
        outcome.Args[0].Should().Contain(refused);
        before.CurrentCatalog.Should().BeSameAs(catalog);
        files.Config.ManifestVersion.Should().Be(manifest);
    }

    [Fact]
    public async Task Reload_WithBothSound_TakesBoth()
    {
        using ReloadFiles files = new();
        files.WriteRoles(ReloadFiles.ModeratorsMayBan);
        files.EditProgression("\"critChance\": 0.4,");
        uint manifest = files.Config.ManifestVersion;

        CommandOutcome outcome = await files.ReloadAsync().ConfigureAwait(true);

        outcome.Code.Should().Be(CommandFeedbackCode.ConfigReloaded);
        files.Config.ManifestVersion.Should().BeGreaterThan(manifest);
        files.Authorization.ResolveRole("moderator").HasPermission("command.ban").Should().BeTrue();
    }

    [Theory]
    [InlineData("/tp Ann0 ~1 ~")]
    [InlineData("/tp Ann0 Cam0")]
    [InlineData("/spawn Ann0")]
    [InlineData("/zone skyhaven Ann0")]
    public async Task MovingADuellist_CancelsTheDuelWithNoWinner(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        (ulong ann, ulong bob) = await op.DuelAsync().ConfigureAwait(true);
        ulong gm = command.Contains('~', StringComparison.Ordinal) ? ann : (await op.Fixture.GuildAsync("Cam", 1).ConfigureAwait(true))[0];

        CommandOutcome outcome = await op.RunAsync(command, command.Contains('~', StringComparison.Ordinal) ? gm : null).ConfigureAwait(true);
        op.Step(2);

        outcome.IsError.Should().BeFalse();
        op.LastDuelResult(ann).Should().Be(DuelResult.Cancelled);
        op.LastDuelResult(bob).Should().Be(DuelResult.Cancelled);
        op.Fixture.Player(ann).Bout.Should().BeNull();
        op.Fixture.Player(bob).Bout.Should().BeNull();
    }

    [Theory]
    [InlineData("/tp Ann0 9000000 0")]
    [InlineData("/zone nowhere Ann0")]
    [InlineData("/zone overworld Ann0")]
    [InlineData("/effect Ann0 no_such_effect")]
    public async Task ACommandRefusedForItsArguments_LeavesTheDuelAlone(string command)
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        (ulong ann, _) = await op.DuelAsync().ConfigureAwait(true);

        CommandOutcome outcome = await op.RunAsync(command).ConfigureAwait(true);
        op.Step(2);

        outcome.IsError.Should().BeTrue();
        op.Fixture.Player(ann).Bout.Should().NotBeNull();
    }

    [Theory]
    [InlineData("/heal Ann0")]
    [InlineData("/feed Ann0")]
    [InlineData("/effect Ann0 slowed")]
    [InlineData("/effect Ann0 clear")]
    [InlineData("/god Ann0 on")]
    [InlineData("/gamemode creative Ann0")]
    [InlineData("/effect Ann0 no_such_effect")]
    public async Task ACommandOnAWarFighter_IsRefused_AndChangesNothing(string command)
    {
        ArgumentNullException.ThrowIfNull(command);
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ulong[] ann = await op.Fixture.GuildAsync("Ann", 3).ConfigureAwait(true);
        ulong[] bob = await op.Fixture.GuildAsync("Bob", 3).ConfigureAwait(true);
        await op.Fixture.StartWarAsync(ann, bob).ConfigureAwait(true);
        op.Enter(ann[0], "Ann0");
        op.Fixture.SetHealth(ann[0], 7f);

        CommandOutcome outcome = await op.RunAsync(command).ConfigureAwait(true);
        op.Step(2);

        outcome.IsError.Should().BeTrue();
        if (!command.EndsWith("no_such_effect", StringComparison.Ordinal))
        {
            outcome.Code.Should().Be(CommandFeedbackCode.TargetUnavailable);
        }

        op.Fixture.OnField(ann[0]).Should().BeTrue();
        PlayerState state = op.Fixture.Player(ann[0]);
        state.Bout.Should().BeOfType<WarFighter>().Which.Leaving.Should().BeFalse();
        state.IsGodMode.Should().BeFalse();
        state.IsCreative.Should().BeFalse();
        op.Fixture.Health(ann[0]).Current.Should().BeLessThan(op.Fixture.Health(ann[0]).Max);
    }

    [Fact]
    public async Task FromTheConsole_TimeWeatherMoonAndEvent_ActOnTheOverworld()
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        AuthoritativeWorld overworld = op.Fixture.World("overworld");
        WorldAdminEnvironment town = WorldAdminEnvironment.Of(op.Fixture.Town);

        (await op.RunAsync("/time set midnight").ConfigureAwait(true)).IsError.Should().BeFalse();
        (await op.RunAsync("/time freeze on").ConfigureAwait(true)).IsError.Should().BeFalse();
        (await op.RunAsync("/weather thunder").ConfigureAwait(true)).IsError.Should().BeFalse();
        CommandOutcome moon = await op.RunAsync("/moon 4").ConfigureAwait(true);
        moon.IsError.Should().BeFalse();
        (await op.RunAsync("/moon query").ConfigureAwait(true)).Args.Skip(1).Should().Equal(moon.Args[0], CommandFeedbackTokens.Manual);
        (await op.RunAsync("/event bloodmoon").ConfigureAwait(true)).IsError.Should().BeFalse();
        op.Step(2);

        overworld.Features.AdminReads.GetEnvironmentSnapshot().Weather.Should().Be(WeatherKind.Thunder);
        overworld.Features.AdminReads.GetEnvironmentSnapshot().IsTimeFrozen.Should().BeTrue();
        WorldAdminEnvironment.Of(op.Fixture.Town).Should().Be(town);
        (await op.RunAsync("/time query").ConfigureAwait(true)).Args[2].Should().Be("frozen");
    }

    [Theory]
    [InlineData("/god Ann0 on")]
    [InlineData("/gamemode creative Ann0")]
    [InlineData("/god Bob0 on")]
    [InlineData("/gamemode creative Bob0")]
    public async Task NobodyInCreativeOrGodMode_EntersADuel(string mode)
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        (ulong ann, ulong bob) = await op.PairAsync().ConfigureAwait(true);

        // Turned on between the invitation and the answer, and there when a new invitation is made.
        (await op.DuelCommandAsync(ann, DuelAction.Invite, bob).ConfigureAwait(true)).Should().Be(DuelResult.None);
        (await op.RunAsync(mode).ConfigureAwait(true)).IsError.Should().BeFalse();
        (await op.DuelCommandAsync(bob, DuelAction.Accept, ann).ConfigureAwait(true)).Should().Be(DuelResult.Busy);
        (await op.DuelCommandAsync(ann, DuelAction.Invite, bob).ConfigureAwait(true)).Should().Be(DuelResult.Busy);
        (await op.DuelCommandAsync(bob, DuelAction.Invite, ann).ConfigureAwait(true)).Should().Be(DuelResult.Busy);
    }

    [Theory]
    [InlineData("/god Ann0 on")]
    [InlineData("/gamemode creative Ann0")]
    public async Task ADuellistWhoGetsCreativeOrGodMode_LeavesWithNoWinner(string mode)
    {
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        (ulong ann, ulong bob) = await op.DuelAsync().ConfigureAwait(true);

        (await op.RunAsync(mode).ConfigureAwait(true)).IsError.Should().BeFalse();
        op.Step(2);

        op.LastDuelResult(ann).Should().Be(DuelResult.Cancelled);
        op.LastDuelResult(bob).Should().Be(DuelResult.Cancelled);
    }

    [Theory]
    [InlineData("/god Ann1 on")]
    [InlineData("/gamemode creative Ann1")]
    public async Task NobodyInCreativeOrGodMode_SignsUpForAWar_OrIsTakenToOne(string mode)
    {
        ArgumentNullException.ThrowIfNull(mode);
        using Operator op = await Operator.CreateAsync().ConfigureAwait(true);
        ulong[] ann = await op.Fixture.GuildAsync("Ann", 5).ConfigureAwait(true);
        ulong[] bob = await op.Fixture.GuildAsync("Bob", 3).ConfigureAwait(true);
        (await op.Fixture.CommandAsync(ann[0], GuildWarAction.Challenge, "Bob").ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        (await op.Fixture.CommandAsync(bob[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        foreach (ulong connection in ann.Concat(bob))
        {
            (await op.Fixture.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        // Signed up first, the mode after: not taken. Then a new sign-up in that mode is refused.
        op.Enter(ann[1], "Ann1");
        (await op.RunAsync(mode).ConfigureAwait(true)).IsError.Should().BeFalse();
        (await op.Fixture.CommandAsync(ann[1], GuildWarAction.Leave).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        (await op.Fixture.CommandAsync(ann[1], GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.Busy);
        (await op.RunAsync(mode.Replace("Ann1", "Ann3", StringComparison.Ordinal), prepare: () => op.Enter(ann[3], "Ann3")).ConfigureAwait(true)).IsError.Should().BeFalse();
        op.Fixture.StepSeconds(GuildWarRules.SignUpSeconds);
        op.Fixture.StepSeconds(GuildWarRules.DeploySeconds + 1);

        op.Fixture.OnField(ann[3]).Should().BeFalse();
        op.Fixture.OnField(ann[0]).Should().BeTrue();
    }

    private readonly record struct WorldAdminEnvironment(WeatherKind Weather, bool Frozen)
    {
        public static WorldAdminEnvironment Of(AuthoritativeWorld world) =>
            new(world.Features.AdminReads.GetEnvironmentSnapshot().Weather, world.Features.AdminReads.GetEnvironmentSnapshot().IsTimeFrozen);
    }

    /// <summary>The console, or a player with a role, running commands against the shipped worlds.</summary>
    private sealed class Operator : IDisposable
    {
        private readonly ManualClock _clock = new(new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.Zero));
        private readonly RoleCommandAuthorization _authorization = new(RoleCatalog.CreateDefault());
        private readonly ChatParts _chat;
        private CommandDispatcher _dispatcher;
        private readonly RecordingOutboundSink _sink;

        private Operator(GuildWarFixture fixture, RecordingOutboundSink sink)
        {
            _sink = sink;
            this.Fixture = fixture;
            this.Roles = new ConnectionRoleTracker(_authorization);
            _chat = new ChatParts(new ChatRules(), Substitute.For<IChatOutboundSink>(), null);
            _dispatcher = this.Build(null);
        }

        public GuildWarFixture Fixture { get; }

        public ConnectionRoleTracker Roles { get; }

        public static async Task<Operator> CreateAsync()
        {
            RecordingOutboundSink sink = new();
            return new Operator(await GuildWarFixture.CreateAsync(sink: sink).ConfigureAwait(true), sink);
        }

        public void UseSignIns(KickedAccounts kicked) => _dispatcher = this.Build(kicked);

        /// <summary>Puts a fixture player on the roster commands find names in.</summary>
        public void Enter(ulong connection, string name)
        {
            PlayerState state = this.Fixture.Player(connection);
            _chat.Presence.OnPlayerEntered(connection, state.SourceCharacter.Id, name, state.Session.PlayerNetworkId);
            if (!this.Roles.TryGetCaller(connection, name, out _))
            {
                this.Roles.RegisterSession(connection, state.SourceCharacter.AccountId, name, "player");
            }
        }

        public async Task<CommandOutcome> RunAsync(string command, ulong? asPlayer = null, string role = "owner", Action? prepare = null)
        {
            prepare?.Invoke();
            foreach (AuthoritativeWorld world in this.Fixture.Directory.Worlds)
            {
                foreach (PlayerState state in world.Players.Values.ToArray())
                {
                    this.Enter(state.Session.ConnectionId, state.SourceCharacter.Name);
                }
            }

            _clock.Now += TimeSpan.FromSeconds(5);
            CompiledRole compiled = _authorization.ResolveRole(role);
            CommandCaller caller = asPlayer is { } connection
                ? new CommandCaller(connection, Guid.NewGuid(), "Operator", compiled)
                : role == "owner"
                    ? CommandCaller.CreateConsole(compiled)
                    : new CommandCaller(9_999UL, Guid.NewGuid(), "Moderator", compiled);
            Task<CommandOutcome> pending = _dispatcher.ExecuteAsync(caller, command);
            await Eventually.UntilAsync(
                () => pending.IsCompleted,
                "the command is answered",
                () => Eventually.CompletesAsync(Task.Run(() => this.Step(1)), "the tick ends").GetAwaiter().GetResult(),
                pauseMilliseconds: 5).ConfigureAwait(true);

            return await Eventually.CompletesAsync(pending, "the operator command is answered").ConfigureAwait(true);
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                foreach (AuthoritativeWorld world in this.Fixture.Directory.Worlds)
                {
                    world.StepFixedTick();
                }
            }
        }

        /// <summary>Two players side by side in the overworld, where duels are allowed.</summary>
        public async Task<(ulong First, ulong Second)> PairAsync()
        {
            ulong first = (await this.Fixture.GuildAsync("Ann", 1).ConfigureAwait(true))[0];
            ulong second = (await this.Fixture.GuildAsync("Bob", 1).ConfigureAwait(true))[0];
            (await this.RunAsync("/zone overworld Ann0").ConfigureAwait(true)).IsError.Should().BeFalse();
            (await this.RunAsync("/zone overworld Bob0").ConfigureAwait(true)).IsError.Should().BeFalse();
            this.Fixture.Place(second, this.Fixture.Position(first) + new Vector2(32f, 0f));
            this.Step(2);
            return (first, second);
        }

        public async Task<(ulong First, ulong Second)> DuelAsync()
        {
            (ulong first, ulong second) = await this.PairAsync().ConfigureAwait(true);
            (await this.DuelCommandAsync(first, DuelAction.Invite, second).ConfigureAwait(true)).Should().Be(DuelResult.None);
            (await this.DuelCommandAsync(second, DuelAction.Accept, first).ConfigureAwait(true)).Should().Be(DuelResult.None);
            return (first, second);
        }

        public async Task<DuelResult> DuelCommandAsync(ulong from, DuelAction action, ulong other)
        {
            Task<WorldMutationOutcome> pending = this.Fixture.Directory.DuelsOf(from)
                .SubmitDuelCommandAsync(from, action, this.Fixture.Player(other).Session.PlayerNetworkId).AsTask();
            this.Step(1);
            return (DuelResult)(await pending.ConfigureAwait(true)).Revision;
        }

        public DuelResult LastDuelResult(ulong connection) =>
            _sink.DuelStatuses.Last(s => s.ConnectionId == connection).Status.Result;

        public void Dispose() => this.Fixture.Dispose();

        private CommandDispatcher Build(KickedAccounts? kicked) => BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = this.Fixture.Directory.Operator,
            Loop = this.Fixture.Directory,
            Sessions = this.Fixture.Directory,
            ZoneTransfer = this.Fixture.Directory.Operator,
            Roster = _chat.Roster,
            ChatModeration = _chat.Moderator,
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = _authorization,
            RoleTracker = this.Roles,
            Accounts = TestWorld.EphemeralDatabase.Accounts,
            RememberTokens = TestWorld.EphemeralDatabase.RememberTokens,
            Time = _clock,
            Kicked = kicked,
        });
    }

    /// <summary>A copy of the shipped config with the host's reload port over it.</summary>
    private sealed class ReloadFiles : IDisposable
    {
        public const string ModeratorsMayBan =
            """
            { "schemaVersion": 1, "defaultRole": "player", "singleplayerCheatsRole": "owner", "roles": {
              "player": { "priority": 0, "permissions": [] },
              "moderator": { "priority": 10, "permissions": ["command.ban"] },
              "owner": { "priority": 100, "permissions": ["*"] } } }
            """;

        private readonly string _directory = Directory.CreateTempSubdirectory("carbon-reload-").FullName;

        public ReloadFiles()
        {
            foreach (string file in Directory.GetFiles(RepositoryPaths.ConfigDirectory, "*.json"))
            {
                File.Copy(file, Path.Combine(_directory, Path.GetFileName(file)));
            }

            this.Config = GameConfigStore.Load(_directory);
            RoleCatalogLoader.BindHotReload(this.Config, this.Authorization, new ConnectionRoleTracker(this.Authorization));
            this.Config.AddReloadStep((changes, catalog) =>
            {
                _ = ServerGameConfig.Load(catalog);
                return static () => { };
            });
        }

        public GameConfigStore Config { get; }

        public RoleCommandAuthorization Authorization { get; } = new(RoleCatalog.CreateDefault());

        public void WriteRoles(string json) => File.WriteAllText(Path.Combine(_directory, "roles.json"), json);

        public void EditProgression(string critChance)
        {
            string path = Path.Combine(_directory, "progression.json");
            string json = File.ReadAllText(path);
            json.Should().Contain("\"critChance\": 0.5,");
            File.WriteAllText(path, json.Replace("\"critChance\": 0.5,", critChance, StringComparison.Ordinal));
        }

        public Task<CommandOutcome> ReloadAsync()
        {
            using System.Threading.CancellationTokenSource shutdown = new();
            HostCommandComposition.ServerLifecyclePort port = new(new ConfigReloader(this.Config, NullLogger.Instance), shutdown);
            ConnectionRoleTracker tracker = new(this.Authorization);
            ICommandWorld commandWorld = Substitute.For<ICommandWorld>();
            CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
            {
                World = commandWorld,
                Loop = commandWorld,
                Sessions = commandWorld,
                Roster = Substitute.For<IOnlinePlayerRoster>(),
                ChatModeration = Substitute.For<IChatModerationService>(),
                OutboundSink = Substitute.For<ICommandOutboundSink>(),
                Authorization = this.Authorization,
                RoleTracker = tracker,
                Accounts = TestWorld.EphemeralDatabase.Accounts,
                RememberTokens = TestWorld.EphemeralDatabase.RememberTokens,
                ServerLifecycle = port,
            });
            return dispatcher.ExecuteAsync(CommandCaller.CreateConsole(this.Authorization.ResolveRole("owner")), "/reload");
        }

        public void Dispose() => Directory.Delete(_directory, recursive: true);
    }
}
