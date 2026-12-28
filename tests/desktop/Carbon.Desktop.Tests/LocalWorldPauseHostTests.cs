// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Desktop.Tests.Live;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The real host process of a local world, paused for longer than it keeps a silent datagram link (ADR-199).</summary>
[Collection(LiveHostGroup.Name)]
public sealed partial class LocalWorldPauseHostTests : IDisposable
{
    private const string Secret = "pause-test-secret-0123456789";
    private const int IdleTimeoutMilliseconds = 1000;

    private readonly string _directory = Directory.CreateTempSubdirectory("carbon-pause-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Pause_LongerThanTheDatagramIdleTime_TheHeroStillWalksAndTheWorldSavesIt()
    {
        ushort port = LiveServer.FreeTcpPort();
        await this.ShortenTheDatagramIdleTimeAsync(port).ConfigureAwait(true);
        LocalWorld world = new(new PathOptions());
        await using (world.ConfigureAwait(true))
        {
            using Process host = this.Start(port, "--singleplayer");
            _ = world.Adopt(host, _directory);
            MultiplayerSession client = new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port }, new PathOptions());
            await using (client.ConfigureAwait(true))
            {
                Guid hero = await EnterAsNewHeroAsync(client, port).ConfigureAwait(true);
                await UntilAsync(client, () => client.IsUdpActive, "movement has its datagram link").ConfigureAwait(true);
                Vector2 start = client.LocalPlayerInterpolatedPosition;

                world.TrySetPaused(true).Should().BeTrue();
                client.HoldWorld(true);
                // Real time: the server's own timer is what drops a link that carried nothing.
                await RunAsync(client, Vector2.Zero, TimeSpan.FromMilliseconds(IdleTimeoutMilliseconds * 4)).ConfigureAwait(true);
                world.TrySetPaused(false).Should().BeTrue();
                client.HoldWorld(false);

                await UntilAsync(client, () => client.IsUdpActive, "the link is still there").ConfigureAwait(true);
                await RunAsync(client, Vector2.UnitX, TimeSpan.FromSeconds(1.5)).ConfigureAwait(true);
                await RunAsync(client, Vector2.Zero, TimeSpan.FromSeconds(0.5)).ConfigureAwait(true);
                Vector2 walked = client.LocalPlayerInterpolatedPosition;

                // Leaving a paused world is answered and saved as leaving a running one is.
                world.TrySetPaused(true).Should().BeTrue();
                client.HoldWorld(true);
                await client.LogoutAsync().ConfigureAwait(true);
                client.HoldWorld(false);
                world.TrySetPaused(false).Should().BeTrue();

                (await client.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded.Should().BeTrue();
                (bool back, _) = await client.EnterWorldAsync(hero).ConfigureAwait(true);
                back.Should().BeTrue();
                await RunAsync(client, Vector2.Zero, TimeSpan.FromSeconds(0.5)).ConfigureAwait(true);

                Vector2.Distance(walked, start).Should().BeGreaterThan(32f, "the walk after the pause is a real one");
                Vector2.Distance(client.LocalPlayerInterpolatedPosition, walked).Should().BeLessThan(16f, "the server walked it too");
            }
        }
    }

    private static async Task<Guid> EnterAsNewHeroAsync(MultiplayerSession client, ushort port)
    {
        bool signedIn = false;
        async Task TryToSignInAsync() =>
            signedIn = (await client.LoginAsync("127.0.0.1", port, "local", Secret).ConfigureAwait(true)).Succeeded;
        await Eventually.UntilAsync(() => signedIn, "the local host listens", TryToSignInAsync, pauseMilliseconds: 200).ConfigureAwait(true);
        _ = await client.CreateCharacterAsync("hero", new Carbon.Contracts.Identity.Characters.CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
        Guid hero = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;
        (bool entered, _) = await client.EnterWorldAsync(hero).ConfigureAwait(true);
        entered.Should().BeTrue();
        return hero;
    }

    // Frames of the client at about the game's rate, for as long as it takes.
    private static async Task RunAsync(MultiplayerSession client, Vector2 direction, TimeSpan time)
    {
        long started = Stopwatch.GetTimestamp();
        while (Stopwatch.GetElapsedTime(started) < time)
        {
            client.Update(1.0 / 30.0, direction, sprint: false);
            await Task.Delay(33).ConfigureAwait(true);
        }
    }

    private static async Task UntilAsync(MultiplayerSession client, Func<bool> until, string what) =>
        await Eventually.UntilAsync(until, what, () => client.Update(1.0 / 30.0, Vector2.Zero, sprint: false)).ConfigureAwait(true);

    // The first boot writes server.ini; the test then makes the idle time short instead of waiting a minute out.
    private async Task ShortenTheDatagramIdleTimeAsync(ushort port)
    {
        using Process boot = this.Start(port, "--verify-boot");
        await Eventually.CompletesAsync(boot.WaitForExitAsync(), "the host boots once").ConfigureAwait(true);
        string file = Directory.GetFiles(_directory, "server.ini", SearchOption.AllDirectories)[0];
        string text = await File.ReadAllTextAsync(file).ConfigureAwait(true);
        string changed = IdleTimeoutLine().Replace(text, "IdleTimeoutMs = " + IdleTimeoutMilliseconds.ToString(CultureInfo.InvariantCulture));
        changed.Should().NotBe(text);
        await File.WriteAllTextAsync(file, changed).ConfigureAwait(true);
    }

    [GeneratedRegex(@"(?m)^IdleTimeoutMs\s*=.*$")]
    private static partial Regex IdleTimeoutLine();

    private Process Start(ushort port, string mode)
    {
        ProcessStartInfo start = new()
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            WorkingDirectory = _directory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.ArgumentList.Add(mode);

        // Nalix keeps server.ini and its keys under the user profile.
        start.Environment["HOME"] = _directory;
        start.Environment["XDG_CONFIG_HOME"] = _directory;
        start.Environment["XDG_DATA_HOME"] = _directory;
        start.Environment["CARBON_SINGLEPLAYER"] = "1";
        start.Environment["CARBON_SINGLEPLAYER_SECRET"] = Secret;
        start.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        start.Environment["CARBON_DB_CONNECTION"] = "Data Source=" + Path.Combine(_directory, "world.db");
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = port.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = LiveServer.FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";

        Process host = Process.Start(start)!;
        host.OutputDataReceived += static (_, _) => { };
        host.ErrorDataReceived += static (_, _) => { };
        host.BeginOutputReadLine();
        host.BeginErrorReadLine();
        return host;
    }
}
