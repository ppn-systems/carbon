// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;
using Carbon.Simulation.Clock;
using System;
using System.Buffers.Text;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Nalix.Codec.Security.Primitives;
using Nalix.Environment.Random;
using Carbon.Application.World;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy;
using Carbon.Graphics.Batching.Camera;
using Carbon.Host;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;
using Nalix.Hosting;
using Xunit;
using Carbon.Desktop.Ui.Menu;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Configuration.Ini;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Host.Tests;

namespace Carbon.Desktop.Tests;

/// <summary>Start, login, register and server screens (ADR-037): what they offer, and what "Remember me" stores.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class LoginFlowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"carbon-login-{Guid.NewGuid():N}");

    private string AccountFile => Path.Combine(_dir, "account.ini");

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void StartMenu_ListsTitleScreenHierarchy()
    {
        StartMenuModel model = new();

        model.Actions.Should().Equal([
            StartMenuAction.Singleplayer,
            StartMenuAction.Multiplayer,
            StartMenuAction.Language,
            StartMenuAction.Options,
            StartMenuAction.Quit,
            StartMenuAction.Profile]);
    }

    [Fact]
    public void FileRememberedAccountStore_LoadForServer_FindsSavedAccountForMatchingEndpoint()
    {
        FileRememberedAccountStore store = new(this.AccountFile);
        RememberedAccount saved = SampleAccount("ranger_7");
        store.Save(saved);

        FileRememberedAccountStore reloaded = new(this.AccountFile);
        reloaded.LoadForServer(saved.ServerHost, saved.ServerPort)!.Username.Should().Be("ranger_7");
    }

    [Fact]
    public void FileRememberedAccountStore_ClearLastServer_DeletesTheStoredFile()
    {
        FileRememberedAccountStore store = new(this.AccountFile);
        RememberedAccount saved = SampleAccount("ranger_7");
        store.Save(saved);

        store.Clear(saved.ServerHost, saved.ServerPort);

        File.Exists(this.AccountFile).Should().BeFalse("clearing the last remembered account deletes account.ini");
        new FileRememberedAccountStore(this.AccountFile).Load().Should().BeNull("a restart stays signed out");
    }

    [Fact]
    public void FileRememberedAccountStore_SaveThenLoad_RoundTripsAndIsOwnerOnly()
    {
        FileRememberedAccountStore store = new(this.AccountFile);
        RememberedAccount saved = SampleAccount("ranger_7");

        store.Save(saved);
        RememberedAccount? loaded = store.Load();

        loaded.Should().NotBeNull();
        loaded!.Username.Should().Be(saved.Username);
        loaded.ServerHost.Should().Be(saved.ServerHost);
        loaded.ServerPort.Should().Be(saved.ServerPort);
        (loaded.Token == saved.Token).Should().BeTrue("the token survives the file through Bytes32.ToString and Parse");
        File.ReadAllText(this.AccountFile).Should().Contain(saved.Token.ToString(), "account.ini keeps the token as Bytes32 text");
        loaded.ExpiresAtUtc.Should().Be(saved.ExpiresAtUtc);
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(this.AccountFile).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite, "only the player may read the token");
        }
    }

    [Fact]
    public void Bytes32_ToStringThenParse_RoundTripsEveryByte()
    {
        Bytes32 token = new(Csprng.GetBytes(Bytes32.Size));

        Bytes32 parsed = Bytes32.Parse(token.ToString());

        (parsed == token).Should().BeTrue("account.ini relies on this text form");
        BitwiseOperations.FixedTimeEquals(parsed.AsSpan(), token.AsSpan()).Should().BeTrue();
    }

    [Fact]
    public void FileRememberedAccountStore_WithCorruptFile_LoadsAsSignedOut()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(this.AccountFile, "[account]\nusername = x\ntoken = !!!\n");

        new FileRememberedAccountStore(this.AccountFile).Load().Should().BeNull("a damaged file must not crash the start screen");
    }

    [Fact]
    public void JoinTabRing_CyclesControlsInLoginRegisterAndChangeName()
    {
        Walk(ServerJoinMode.Login, 7).Should().Equal(
        [
            ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.RememberMe, ServerJoinFocus.Submit,
            ServerJoinFocus.Back, ServerJoinFocus.ChangeName, ServerJoinFocus.Password,
        ]);
        JoinTabRing.Next(ServerJoinMode.Login, hasOtherAccount: false, ServerJoinFocus.Password, reverse: true)
            .Should().Be(ServerJoinFocus.ChangeName, "Shift+Tab walks backwards");

        Walk(ServerJoinMode.Register, 8).Should().Equal(
        [
            ServerJoinFocus.Password, ServerJoinFocus.ShowPassword, ServerJoinFocus.Confirm, ServerJoinFocus.RememberMe,
            ServerJoinFocus.Submit, ServerJoinFocus.Back, ServerJoinFocus.ChangeName, ServerJoinFocus.Password,
        ]);
    }

    private static ServerJoinFocus[] Walk(ServerJoinMode step, int stops)
    {
        ServerJoinForm form = new();
        form.ResetForMode(step);
        ServerJoinFocus[] seen = new ServerJoinFocus[stops];
        for (int i = 0; i < seen.Length; i++)
        {
            seen[i] = form.Focus;
            form.Focus = JoinTabRing.Next(step, hasOtherAccount: false, form.Focus, reverse: false);
        }

        return seen;
    }

    [Fact]
    public void ServerJoinFormValidate_WhenRegisterConfirmDiffers_BlocksSubmission()
    {
        ServerJoinForm form = new();
        form.ResetForMode(ServerJoinMode.Register);

        form.Validate(Entry("secret-pass", "secret-pasS")).Should()
            .Be("login.error.password_mismatch", "a mistyped confirmation must not reach the server");
        form.Validate(Entry("secret-pass", "secret-pass")).Should().BeNull("matching passwords may be sent");
    }

    [Theory]
    [InlineData(true, "short", "login.error.password_length")]
    [InlineData(false, "", "auth.credentials_required")]
    public void ServerJoinFormValidate_MirrorsServerRules(bool register, string password, string expectedKey)
    {
        ServerJoinForm form = new();
        form.ResetForMode(register ? ServerJoinMode.Register : ServerJoinMode.Login);

        form.Validate(Entry(password, password)).Should().Be(expectedKey);
    }

    [Fact]
    public void ServerJoinFormValidate_WithNonEmptyLoginPassword_DelegatesToServer()
    {
        ServerJoinForm form = new();
        form.ResetForMode(ServerJoinMode.Login);
        form.Validate(Entry("x", string.Empty)).Should().BeNull("the server, not the client, judges a login password");
    }

    private static ServerJoinEntry Entry(string password, string confirm) => new("ranger7", password, confirm, RememberMe: true);

    [Fact]
    public void ServerDirectory_ListsFriendlyNamesAndAddsAnUnlistedStartEndpointAsCustom()
    {
        IniDocument doc = IniDocument.Parse("[server.home]\nname = Home Realm\nhost = 127.0.0.1\nport = 57207\n");

        ServerDirectory listed = ServerDirectory.FromIni(doc, "127.0.0.1", 57207);
        ServerDirectory withDev = ServerDirectory.FromIni(doc, "10.0.0.5", 6000);

        listed.Servers.Should().ContainSingle().Which.Name.Should().Be("Home Realm");
        withDev.Servers.Should().HaveCount(2);
        withDev.Servers[1].IsCustom.Should().BeTrue("a developer endpoint is offered as a custom server, not by its address");
        withDev.Find("10.0.0.5", 6000).Should().Be(withDev.Servers[1]);
    }

    [Theory]
    [InlineData("play.example.com", "play.example.com", 57207)]
    [InlineData("10.0.0.5:6000", "10.0.0.5", 6000)]
    public void ServerAddressTryParse_AcceptsNameOrNameAndPort(string raw, string host, int port)
    {
        ServerAddress.TryParse(raw, out ServerAddress address).Should().BeTrue();
        address.Host.Should().Be(host);
        address.Port.Should().Be((ushort)port);
    }

    [Fact]
    public void ShippedServerList_LoadsAndNamesEveryServer()
    {
        string path = Path.Combine(FindRepoRoot(), "resources", "client", ServerDirectory.FileName);

        ServerDirectory servers = ServerDirectory.FromIni(IniDocument.Load(path), "127.0.0.1", 57207);

        servers.Servers.Should().NotBeEmpty();
        servers.Servers.Should().OnlyContain(s => !s.IsCustom && s.Name.Length > 0, "the shipped list names its servers, so the default endpoint needs no custom entry");
    }

    [Fact]
    public async Task RememberMe_OverLiveServer_StoresNoPasswordSignsInWithTokenAndLogOutRevokesIt()
    {
        const string username = "remember_e2e";
        const string password = "Pa55word-Never-On-Disk";
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-e2e-remember-{Guid.NewGuid():N}.db");
        ushort tcpPort = AllocateFreeTcpPort();
        ushort udpPort = AllocateFreeUdpPort();
        try
        {
            using SqliteConnectionFactory dbFactory = new($"Data Source={dbPath}");
            await new DatabaseSchema(dbFactory).EnsureAsync().ConfigureAwait(true);
            SqlCharacterStore characters = new(new SqliteDatabase(dbFactory));
            using TestAccounts authService = new(
                new SqlAccountStore(new SqliteDatabase(dbFactory)),
                characters,
                new Pbkdf2PasswordHasher(),
                rememberTokens: new SqlRememberTokenStore(new SqliteDatabase(dbFactory)));
            SessionTransportRegistry transportRegistry = new();
            WorldSinks outboundSink = global::Carbon.Host.Program.CreateWorldSinks(new StreamSender(transportRegistry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
            HostRuntimeOptions file = new() { WorldSeed = 1337UL, TileSize = 32f, Frequency = 0.0008f };
            ListenerSettings listeners = new() { WebSocketPort = 0, TcpPort = tcpPort, UdpPort = udpPort };
            WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(outboundSink, d => d with
            {
                WorldSeed = file.WorldSeed,
                TileSize = file.TileSize,
                Frequency = file.Frequency,
                TickRate = FixedTickClock.WorldTickRate,
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(dbFactory)),
                CharacterStore = characters,
                Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!),
            });
            AuthoritativeWorld world = worlds.DefaultWorld;
            await world.InitializeFromStoreAsync().ConfigureAwait(true);
            NetworkApplication app = Startup.Build(listeners, authService.Services, worlds, transportRegistry, NullLogger.Instance);
            await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

            DesktopOptions options = new() { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, AccountFile = this.AccountFile };
            MultiplayerSession first = new(options);
            MultiplayerSession second = new(options);
            try
            {
                using MenuFlow flow = new MenuFlowBuilder
                {
                    Session = first,
                    Options = options,
                    Camera = new Camera2D(1280f, 720f),
                    Accounts = new FileRememberedAccountStore(this.AccountFile),
                    Servers = ServerDirectory.FromIni(null, "127.0.0.1", tcpPort),
                }.Build();
                (await first.RegisterAsync("127.0.0.1", tcpPort, username, password).ConfigureAwait(true)).Succeeded.Should().BeTrue();

                // Login screen with "Remember me" ticked.
                (await flow.SignIns.RememberAsync(username, flow.Target.SelectedServer).ConfigureAwait(true)).Should().BeTrue();

                byte[] fileBytes = await File.ReadAllBytesAsync(this.AccountFile).ConfigureAwait(true);
                string fileText = Encoding.UTF8.GetString(fileBytes);
                fileBytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(password)).Should().Be(-1, "Remember me must never write the password");
                fileText.Should().NotContainEquivalentOf(Convert.ToBase64String(Encoding.UTF8.GetBytes(password)).TrimEnd('='), "not even encoded");
                fileText.Should().NotContainEquivalentOf(Base64Url.EncodeToString(Encoding.UTF8.GetBytes(password)), "not even encoded");
                fileText.Should().NotContainEquivalentOf(Convert.ToHexString(Encoding.UTF8.GetBytes(password)), "not even as hex, the token's text form");
                fileText.Should().Contain(username);

                // Restart: the start screen's Continue signs in on another session with the stored token alone.
                RememberedAccount remembered = new FileRememberedAccountStore(this.AccountFile).Load()!;
                AuthenticationOutcome continued = await second.LoginWithTokenAsync(remembered.ServerHost, remembered.ServerPort, remembered.Token).ConfigureAwait(true);
                continued.Succeeded.Should().BeTrue("the server validates the remembered token");
                second.IsAuthenticated.Should().BeTrue();
                (await second.ListCharactersAsync().ConfigureAwait(true)).Should().BeEmpty("the token signs in the right, freshly registered account");

                // Log out: local copy deleted and the token revoked on the server.
                using MenuFlow signOutFlow = new MenuFlowBuilder
                {
                    Session = second,
                    Options = options,
                    Camera = new Camera2D(1280f, 720f),
                    Accounts = new FileRememberedAccountStore(this.AccountFile),
                    Servers = ServerDirectory.FromIni(null, "127.0.0.1", tcpPort),
                }.Build();
                await signOutFlow.SignIns.SignOutAsync(signOutFlow.ReturnToTitleAsync).ConfigureAwait(true);
                File.Exists(this.AccountFile).Should().BeFalse();
                AuthenticationOutcome replay = await first.LoginWithTokenAsync("127.0.0.1", tcpPort, remembered.Token).ConfigureAwait(true);
                replay.Succeeded.Should().BeFalse("a logged-out token is revoked server-side and cannot be replayed");
                replay.CredentialsRejected.Should().BeTrue();
            }
            finally
            {
                await first.DisposeAsync().ConfigureAwait(true);
                await second.DisposeAsync().ConfigureAwait(true);
                await app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
                await app.DisposeAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    private static RememberedAccount SampleAccount(string username) =>
        new(username, "127.0.0.1", 57207, new Bytes32(Csprng.GetBytes(Bytes32.Size)), new DateTimeOffset(2026, 12, 27, 0, 0, 0, TimeSpan.Zero));

    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    private static ushort AllocateFreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort AllocateFreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    [Fact]
    public void VisiblePasswordError_EmptyFieldShowsOnlyAfterSend()
    {
        ServerJoinForm form = new();
        form.ResetForMode(ServerJoinMode.Login);
        form.VisiblePasswordError(string.Empty).Should().BeNull("before a send the field shows nothing");
        form.MarkSubmitAttempted();
        form.VisiblePasswordError(string.Empty).Should().Be("login.error.password_required", "the empty password field now says so itself");
    }
}

