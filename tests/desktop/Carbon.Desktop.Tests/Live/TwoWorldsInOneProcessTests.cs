// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Session;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// ADR-221 D8: one process starts a server, a client enters it, the server stops, and the same again with another world.
/// The server is the one <c>Carbon.Host</c> composes, beside the client's own session.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class TwoWorldsInOneProcessTests : IDisposable
{
    private const string Secret = "two-worlds-secret-0123456789abcdef";

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-two-worlds-").FullName;
    private readonly Dictionary<string, string?> _environment = [];

    public void Dispose()
    {
        foreach ((string name, string? value) in _environment)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task Server_StartedAfterAnotherStopped_TakesAClientIntoItsOwnWorld()
    {
        await this.PlayAsync("first").ConfigureAwait(true);
        await this.PlayAsync("second").ConfigureAwait(true);
    }

    private async Task PlayAsync(string world)
    {
        ushort port = LiveServer.FreeTcpPort();
        this.Configure(Path.Combine(_directory, world), port);
        using StandardInput input = new();
        using StandardOutput output = new();
        TextReader consoleInput = Console.In;
        TextWriter consoleOutput = Console.Out;
        Console.SetIn(input);
        Console.SetOut(output);

        Task<int> server = global::Carbon.Host.Program.RunAsync([], static loop => loop);
        try
        {
            await Eventually.UntilAsync(
                () => output.Text.Contains("CARBON_HOST_READY", StringComparison.Ordinal) || server.IsCompleted,
                $"the {world} world is ready").ConfigureAwait(true);
            server.IsCompleted.Should().BeFalse("the server serves; it wrote:\n{0}", output.Text);
            await EnterAsync(port, world).ConfigureAwait(true);
        }
        finally
        {
            // The end of standard input stops a local world.
            input.Close();
            await Eventually.UntilAsync(() => server.IsCompleted, $"the {world} world stops").ConfigureAwait(true);
            Console.SetIn(consoleInput);
            Console.SetOut(consoleOutput);
        }

        server.IsCompletedSuccessfully.Should().BeTrue("the server stops; it wrote:\n{0}", output.Text);
        (await server.ConfigureAwait(true)).Should().Be(0, "it wrote:\n{0}", output.Text);
    }

    private static async Task EnterAsync(ushort port, string name)
    {
        MultiplayerSession session = new(
            new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port, CharacterName = name }, new PathOptions());
        await using (session.ConfigureAwait(true))
        {
            (await session.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded.Should().BeTrue();
            (await session.ListCharactersAsync().ConfigureAwait(true)).Should().BeEmpty("the world is new");
            (await session.CreateCharacterAsync(name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true))
                .Succeeded.Should().BeTrue();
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

    private void Configure(string directory, ushort port)
    {
        _ = Directory.CreateDirectory(directory);
        this.Set("CARBON_SINGLEPLAYER", "1");
        this.Set("CARBON_SINGLEPLAYER_SECRET", Secret);
        this.Set("CARBON_DB_DIR", Path.Combine(directory, "db"));
        this.Set("CARBON_CONFIG_DIR", RepositoryPaths.ConfigDirectory);
        this.Set("CARBON_TCP_PORT", port.ToString(CultureInfo.InvariantCulture));
        this.Set("CARBON_UDP_PORT", LiveServer.FreeUdpPort().ToString(CultureInfo.InvariantCulture));
        this.Set("CARBON_WS_PORT", "0");
        this.Set("CARBON_SINGLEPLAYER_CALL_TO", "127.0.0.1:" + LiveServer.FreeUdpPort().ToString(CultureInfo.InvariantCulture));
    }

    private void Set(string name, string value)
    {
        _ = _environment.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    // Open until closed, as the pipe of a parent is.
    private sealed class StandardInput : TextReader
    {
        private readonly TaskCompletionSource<string?> _end = new();

        public override string? ReadLine() => _end.Task.GetAwaiter().GetResult();

        public override void Close() => _ = _end.TrySetResult(null);
    }

    // What the server writes, read while it writes.
    private sealed class StandardOutput : TextWriter
    {
        private readonly StringBuilder _text = new();

        public override Encoding Encoding => Encoding.UTF8;

        public string Text
        {
            get
            {
                lock (_text)
                {
                    return _text.ToString();
                }
            }
        }

        public override void Write(char value)
        {
            lock (_text)
            {
                _ = _text.Append(value);
            }
        }
    }
}
