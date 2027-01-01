// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Session;
using Carbon.Hosting;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Launch.Settings;
using Carbon.Hosting.Lifecycle;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// ADR-221 D8: one process starts a server, a client enters it, the server stops, and the same again with another world.
/// The server is the one <c>Carbon.Host</c> starts, handed its settings as values, beside the client's own session.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class TwoWorldsInOneProcessTests : IDisposable
{
    private const string Secret = "two-worlds-secret-0123456789abcdef";

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-two-worlds-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Server_StartedAfterAnotherStopped_TakesAClientIntoItsOwnWorld()
    {
        IConnectionHub first = await this.PlayAsync("first", newWorld: true).ConfigureAwait(true);
        IConnectionHub second = await this.PlayAsync("second", newWorld: true).ConfigureAwait(true);

        second.Should().NotBeSameAs(first, "the callbacks of the first server hang on its hub");

        // The stop returned with the world saved and its stores closed: it opens again at once.
        _ = await this.PlayAsync("first", newWorld: false).ConfigureAwait(true);
    }

    private async Task<IConnectionHub> PlayAsync(string world, bool newWorld)
    {
        ushort port = LiveServer.FreeTcpPort();
        CarbonServer server = CarbonServer.Start(this.Setup(world, port), CancellationToken.None);
        IConnectionHub hub;
        try
        {
            await Eventually.CompletesAsync(server.Ready, $"the {world} world is ready").ConfigureAwait(true);
            (await server.Ready.ConfigureAwait(true)).Tcp.Should().Be(port);
            hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>()!;
            hub.Should().NotBeNull();
            await EnterAsync(port, world, newWorld).ConfigureAwait(true);
        }
        finally
        {
            (await server.StopAsync().ConfigureAwait(true)).Should().Be(HostExitCode.Stopped);
        }

        InstanceManager.Instance.GetExistingInstance<IConnectionHub>().Should().BeNull("a stopped server leaves no hub");
        InstanceManager.Instance.GetExistingInstance<IConnectionGuard>().Should()
            .BeNull("a stopped server leaves nothing counted of an address");
        return hub;
    }

    private static async Task EnterAsync(ushort port, string name, bool newWorld)
    {
        MultiplayerSession session = new(
            new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port, CharacterName = name }, new PathOptions());
        await using (session.ConfigureAwait(true))
        {
            (await session.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded.Should().BeTrue();
            if (newWorld)
            {
                (await session.ListCharactersAsync().ConfigureAwait(true)).Should().BeEmpty("the world is new");
                (await session.CreateCharacterAsync(name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true))
                    .Succeeded.Should().BeTrue();
            }

            Guid hero = (await session.ListCharactersAsync().ConfigureAwait(true)).Should().ContainSingle().Subject.CharacterId;
            (bool entered, string message) = await session.EnterWorldAsync(hero).ConfigureAwait(true);
            entered.Should().BeTrue(message);
            await Eventually.UntilAsync(
                () =>
                {
                    session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                    return session.IsReady && session.TryGetChunkWorld() is not null && session.Connection.IsUdpActive;
                },
                $"{name} stands in the world and hears it by UDP").ConfigureAwait(true);
        }
    }

    private ServerSetup Setup(string world, ushort port)
    {
        string directory = Directory.CreateDirectory(Path.Combine(_directory, world)).FullName;
        return new ServerSetup
        {
            Launch = new ServerLaunch
            {
                Database = new DatabaseSettings { Directory = Path.Combine(directory, "db") },
                WorldSeed = 435UL,
                Listeners = new ListenerSettings { TcpPort = port, UdpPort = LiveServer.FreeUdpPort() },
                Content = new ContentSettings
                {
                    ConfigDirectory = RepositoryPaths.ConfigDirectory,
                    ModsDirectory = string.Empty,
                    HotReload = false,
                },
                Entropy = new GameplayEntropySettings { EpochSeconds = 3600 },
                Accounts = new AccountSettings { Owners = string.Empty, MaxRegistrationsPerAddress = 0 },
                Singleplayer = new SingleplayerSettings
                {
                    Secret = Secret,
                    CallTo = "127.0.0.1:" + LiveServer.FreeUdpPort().ToString(CultureInfo.InvariantCulture),
                },
            },
            Folders = new ServerFolders { Settings = directory },
            Loggers = NullLoggerFactory.Instance,
        };
    }
}
