// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Application.Identity;
using Carbon.Application.Permissions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.Passwords.C2S;
using Carbon.Contracts.Identity.Passwords.S2C;
using Carbon.Contracts.Identity.Profiles.C2S;
using Carbon.Contracts.Identity.Profiles.S2C;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Identity.Tokens.C2S;
using Carbon.Contracts.Identity.Tokens.S2C;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using Nalix.Abstractions.Security;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// What each of the eleven identity opcodes sends back and does to the session, in order: replies, the group of signed-in
/// connections and what the world is told.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class IdentityOpcodeReplyTests
{
    private const string Name = "hero";
    private const string Password = "correct-horse";
    private const ulong Connection = 42UL;

    [Fact]
    public Task Register_AnswersTheAccountThenTheManifests() => RunAsync(async session =>
    {
        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        session.Took().Should().Equal("group+ authenticated", "AuthResult Ok account", "ConfigManifest", "ModAssetManifest");
        session.Level.Should().Be(PermissionLevel.USER);

        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        session.Took().Should().Equal("AuthResult AccountExists none");
        session.SignedIn.Should().BeTrue("a refused registration leaves the old sign-in");
    });

    [Fact]
    public Task Register_Refused_AnswersAloneAndKeepsTheSession() => RunAsync(async session =>
    {
        await session.RegisterAsync(Name, "x").ConfigureAwait(true);

        session.Took().Should().Equal("AuthResult InvalidInput none");
        session.Level.Should().Be(PermissionLevel.NONE);
    });

    [Fact]
    public Task Login_AnswersTheAccountThenTheManifests_AndLeavesTheOldWorldFirst() => RunAsync(async session =>
    {
        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        _ = session.Took();

        await session.LoginAsync(Name, Password).ConfigureAwait(true);
        session.Took().Should().Equal("leave-world", "group+ authenticated", "AuthResult Ok account", "ConfigManifest", "ModAssetManifest");

        await session.LoginAsync(Name, "wrong-password").ConfigureAwait(true);
        session.Took().Should().Equal("AuthResult InvalidCredentials none");
        session.SignedIn.Should().BeTrue("a failed sign-in leaves the old one");
    });

    [Fact]
    public Task Logout_LeavesEverythingThenAnswers() => RunAsync(async session =>
    {
        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        _ = session.Took();

        await session.LogoutAsync().ConfigureAwait(true);

        session.Took().Should().Equal("unpair", "leave-world", "group- authenticated", "MutationResult Ok 0x0106");
        session.SignedIn.Should().BeFalse();
        session.Level.Should().Be(PermissionLevel.NONE);
    });

    [Fact]
    public Task Characters_CreateListAndSelect_AnswerAsTheyDid() => RunAsync(async session =>
    {
        await session.ListAsync().ConfigureAwait(true);
        session.Took().Should().Equal("CharacterSummary end ''");
        await session.CreateAsync("hero").ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Forbidden 0x0104");
        await session.SelectAsync(Guid.NewGuid()).ConfigureAwait(true);
        session.Took().Should().Equal("CharacterEnterWorld Forbidden");

        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        _ = session.Took();
        await session.CreateAsync("!").ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Invalid 0x0104");
        await session.CreateAsync("hero", raceId: 999).ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Invalid 0x0104");
        await session.CreateAsync("hero").ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Ok 0x0104");
        await session.CreateAsync("second").ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Forbidden 0x0104");

        await session.ListAsync().ConfigureAwait(true);
        session.Took().Should().Equal("CharacterSummary 'hero'", "CharacterSummary end ''");

        await session.SelectAsync(Guid.NewGuid()).ConfigureAwait(true);
        session.Took().Should().Equal("CharacterEnterWorld NotFound");
        await session.SelectAsync(session.CharacterId).ConfigureAwait(true);
        session.Took().Should().Equal("enter-world", "superseded 7", "CharacterEnterWorld Ok", "visibility", "CommandTreeSync");
    });

    [Fact]
    public Task RememberTokens_IssueSignInAndRevoke_AnswerAsTheyDid() => RunAsync(async session =>
    {
        await session.IssueAsync().ConfigureAwait(true);
        session.Took().Should().Equal("RememberTokenResult Forbidden no-token");

        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        _ = session.Took();
        await session.IssueAsync().ConfigureAwait(true);
        session.Took().Should().Equal("RememberTokenResult Ok token");

        await session.TokenSignInAsync(session.Token).ConfigureAwait(true);
        session.Took().Should().Equal("leave-world", "group+ authenticated", "AuthResult Ok account", "ConfigManifest", "ModAssetManifest");

        await session.RevokeAsync(session.Token).ConfigureAwait(true);
        session.Took().Should().Equal("MutationResult Ok 0x0109");
        await session.TokenSignInAsync(session.Token).ConfigureAwait(true);
        session.Took().Should().Equal("AuthResult InvalidCredentials none");
    });

    [Fact]
    public Task ProfileStatusAndPasswordChange_AnswerAsTheyDid() => RunAsync(async session =>
    {
        await session.ProfileAsync(Name).ConfigureAwait(true);
        session.Took().Should().Equal("ProfileStatusReply Available seed=7");
        await session.ChangeAsync(Password, "another-horse").ConfigureAwait(true);
        session.Took().Should().Equal("PasswordChangeResult WrongPassword");

        await session.RegisterAsync(Name, Password).ConfigureAwait(true);
        _ = session.Took();
        await session.ProfileAsync(Name).ConfigureAwait(true);
        session.Took().Should().Equal("ProfileStatusReply Registered seed=7");
        await session.ChangeAsync("wrong-password", "another-horse").ConfigureAwait(true);
        session.Took().Should().Equal("PasswordChangeResult WrongPassword");
        await session.ChangeAsync(Password, "another-horse").ConfigureAwait(true);
        session.Took().Should().Equal("PasswordChangeResult Ok");
    });

    [Fact]
    public Task Singleplayer_FromAnotherMachine_IsRefusedByEveryWayIn() => RunAsync(
        async session =>
        {
            await session.RegisterAsync(Name, Password).ConfigureAwait(true);
            session.Took().Should().Equal("AuthResult InvalidCredentials none");
            await session.LoginAsync(Name, Password).ConfigureAwait(true);
            session.Took().Should().Equal("AuthResult InvalidCredentials none");
            await session.TokenSignInAsync(default).ConfigureAwait(true);
            session.Took().Should().Equal("AuthResult InvalidCredentials none");
            await session.ProfileAsync(Name).ConfigureAwait(true);
            session.Took().Should().Equal("ProfileStatusReply Locked seed=7");
            await session.IssueAsync().ConfigureAwait(true);
            session.Took().Should().Equal("RememberTokenResult Forbidden no-token");
        },
        loopbackOnly: true);

    private static async Task RunAsync(Func<Session, Task> test, bool loopbackOnly = false)
    {
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            using TestDatabase database = TestDatabase.Create(DatabaseProvider.Sqlite);
            using Carbon.Infrastructure.Persistence.PersistenceStores stores = await database.OpenWithSchemaAsync().ConfigureAwait(true);
            using Session session = new(stores, loopbackOnly);
            await test(session).ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
        }
    }

    private sealed class Session : IDisposable
    {
        private readonly List<string> _journal = [];
        private readonly IConnection _connection = Substitute.For<IConnection>();
        private readonly IPacketSender _sender = Substitute.For<IPacketSender>();
        private readonly TestAccounts _accounts;

        public Session(Carbon.Infrastructure.Persistence.PersistenceStores stores, bool loopbackOnly)
        {
            Pbkdf2PasswordHasher hasher = new();
            _accounts = new TestAccounts(stores.Accounts, stores.Characters, hasher, rememberTokens: stores.RememberTokens);
            PasswordChangeService passwords = _accounts.PasswordChange(Substitute.For<IConnectionDisconnectPort>());

            INetworkEndpoint endpoint = Substitute.For<INetworkEndpoint>();
            endpoint.Address.Returns("203.0.113.5");
            _connection.NetworkEndpoint.Returns(endpoint);

#pragma warning disable CA2012 // NSubstitute setup returns a fresh ValueTask inside the lambda per invocation
            _ = _sender.ReplyAsync(Arg.Any<IPacket>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                this.Record(call.ArgAt<IPacket>(0));
                return ValueTask.CompletedTask;
            });
#pragma warning restore CA2012

            ISessionTransportRegistry transports = Substitute.For<ISessionTransportRegistry>();
            _ = transports.ResolveLogicalConnectionId(_connection).Returns(Connection);
            transports.When(t => t.DisconnectPairedDatagram(Connection)).Do(_ => _journal.Add("unpair"));

            IConnectionGroupRegistry groups = Substitute.For<IConnectionGroupRegistry>();
            _ = groups.AddToGroupAsync(Arg.Any<string>(), _connection, Arg.Any<CancellationToken>()).Returns(call =>
            {
                _journal.Add($"group+ {call.ArgAt<string>(0)}");
                return Task.CompletedTask;
            });
            _ = groups.RemoveFromGroupAsync(Arg.Any<string>(), _connection, Arg.Any<CancellationToken>()).Returns(call =>
            {
                _journal.Add($"group- {call.ArgAt<string>(0)}");
                return Task.CompletedTask;
            });

            this.Handlers = new TestIdentityHandlers(
                _accounts.Services,
                this.World(),
                transports,
                GameConfigStore.CreateEmpty(),
                () => groups,
                loopbackOnly,
                new ConnectionRoleTracker(new RoleCommandAuthorization(RoleCatalog.CreateDefault())),
                Commands(),
                this.Visibility(),
                passwords,
                older => _journal.Add($"superseded {older}"));
        }

        public TestIdentityHandlers Handlers { get; }

        public Guid CharacterId { get; private set; }

        public Bytes32 Token { get; private set; }

        public PermissionLevel Level => _connection.Level;

        public bool SignedIn => !string.IsNullOrEmpty(_connection.UserId);

        public List<string> Took()
        {
            List<string> taken = [.. _journal];
            _journal.Clear();
            return taken;
        }

        public IPacketContext<T> Context<T>(T packet)
            where T : IPacket
        {
            IPacketContext<T> context = Substitute.For<IPacketContext<T>>();
            context.Packet.Returns(packet);
            context.Connection.Returns(_connection);
            context.Sender.Returns(_sender);
            context.CancellationToken.Returns(CancellationToken.None);
            return context;
        }

        public async Task RegisterAsync(string username, string password)
        {
            using AuthRegister packet = new() { Username = username, Password = password, ClientProtocolVersion = WireProtocol.Version };
            await this.Handlers.SignIn.HandleRegisterAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task LoginAsync(string username, string password)
        {
            using AuthLogin packet = new() { Username = username, Password = password, ClientProtocolVersion = WireProtocol.Version };
            await this.Handlers.SignIn.HandleLoginAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task LogoutAsync()
        {
            using AuthLogout packet = new();
            await this.Handlers.SignIn.HandleLogoutAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task TokenSignInAsync(Bytes32 token)
        {
            using TokenSignInRequest packet = new() { Token = token, ClientProtocolVersion = WireProtocol.Version };
            await this.Handlers.SignIn.HandleTokenSignInAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task IssueAsync()
        {
            using RememberTokenRequest packet = new();
            await this.Handlers.RememberTokens.HandleRememberTokenRequestAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task RevokeAsync(Bytes32 token)
        {
            using RememberTokenRevoke packet = new() { Token = token };
            await this.Handlers.RememberTokens.HandleRememberTokenRevokeAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task ListAsync()
        {
            using CharacterListRequest packet = new();
            await this.Handlers.Characters.HandleCharacterListAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task CreateAsync(string name, ushort raceId = 1)
        {
            using CharacterCreate packet = new() { CharacterName = name, RaceId = raceId, AppearanceOptions = [0, 0, 0, 0] };
            await this.Handlers.Characters.HandleCharacterCreateAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task SelectAsync(Guid character)
        {
            using CharacterSelect packet = new() { CharacterId = character };
            await this.Handlers.Characters.HandleCharacterSelectAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task ProfileAsync(string name)
        {
            using ProfileStatusRequest packet = new() { ProfileName = name, ClientProtocolVersion = WireProtocol.Version };
            await this.Handlers.ProfileStatus.HandleProfileStatusAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public async Task ChangeAsync(string current, string next)
        {
            using PasswordChangeRequest packet = new() { CurrentPassword = current, NewPassword = next };
            await this.Handlers.Passwords.HandlePasswordChangeAsync(this.Context(packet)).ConfigureAwait(true);
        }

        public void Dispose()
        {
            _connection.Dispose();
            _accounts.Dispose();
        }

        private static ICommandDispatcher Commands()
        {
            ICommandDispatcher commands = Substitute.For<ICommandDispatcher>();
            _ = commands.BuildCommandTree(default!).ReturnsForAnyArgs(["help"]);
            return commands;
        }

        private IWorldVisibilityService Visibility()
        {
            IWorldVisibilityService visibility = Substitute.For<IWorldVisibilityService>();
            visibility.When(v => v.RefreshPlayerVisibility(Connection)).Do(_ => _journal.Add("visibility"));
            return visibility;
        }

        private IWorldSessionGateway World()
        {
            IWorldSessionGateway world = Substitute.For<IWorldSessionGateway>();
            _ = world.WorldSeed.Returns(7UL);
            _ = world.DefaultSpawnWorldPosition.Returns(new Vector2(1f, 2f));
            _ = world.LeaveWorld(Connection).Returns(_ =>
            {
                _journal.Add("leave-world");
                return true;
            });
            _ = world.TryEnterWorld(default, default!, default, default).ReturnsForAnyArgs(_ =>
            {
                _journal.Add("enter-world");
                return new EnterWorldOutcome(OpStatus.Ok, 9, 7, 0, 0, 0, 0, 0, 0, 0) { EndedConnections = [7UL] };
            });
            return world;
        }

        private void Record(IPacket packet)
        {
            switch (packet)
            {
                case AuthResult auth:
                    _journal.Add($"AuthResult {auth.Status} {(auth.AccountId == Guid.Empty ? "none" : "account")}");
                    break;
                case CharacterSummary summary:
                    if (!summary.IsEndOfStream)
                    {
                        this.CharacterId = summary.CharacterId;
                    }

                    _journal.Add($"CharacterSummary {(summary.IsEndOfStream ? "end " : string.Empty)}'{summary.Name}'");
                    break;
                case MutationResult mutation:
                    _journal.Add($"MutationResult {mutation.Status} 0x{mutation.RequestOpCode:X4}");
                    break;
                case CharacterEnterWorld enter:
                    _journal.Add($"CharacterEnterWorld {enter.Status}");
                    break;
                case RememberTokenResult remember:
                    if (!remember.Token.IsZero)
                    {
                        this.Token = remember.Token;
                    }

                    _journal.Add($"RememberTokenResult {remember.Status} {(remember.Token.IsZero ? "no-token" : "token")}");
                    break;
                case ProfileStatusReply profile:
                    _journal.Add($"ProfileStatusReply {profile.Availability} seed={profile.WorldSeed}");
                    break;
                case PasswordChangeResult password:
                    _journal.Add($"PasswordChangeResult {password.Code}");
                    break;
                default:
                    _journal.Add(packet.GetType().Name);
                    break;
            }
        }
    }
}
