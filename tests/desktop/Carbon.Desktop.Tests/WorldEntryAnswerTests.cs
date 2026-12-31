// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Tests.Live;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every try to enter the world ends with an answer (issue 476): when a request of the join is refused.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed partial class WorldEntryAnswerTests
{
    // More than any handler's burst, so the limit is certain to be hit.
    private const int Attempts = 40;

    [Fact]
    public async Task EnterWorld_InventoryRequestRefused_AnswersInsteadOfWaiting()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        LoopbackRelay relay = new("127.0.0.77", host.TcpPort);
        await using ConfiguredAsyncDisposable relaying = relay.ConfigureAwait(true);
        MultiplayerSession client = Client(relay.Port);
        await using ConfiguredAsyncDisposable playing = client.ConfigureAwait(true);
        Guid characterId = await SignUpAsync(client, relay.Port, "refused").ConfigureAwait(true);

        TcpSession tcp = client.Connection.Tcp!;
        for (int i = 0; i < Attempts; i++)
        {
            using PacketScope<ListInventory> lease = PacketFactory<ListInventory>.Acquire();
            await tcp.SendAsync(lease.Value, tcp.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(true);
        }

        (bool entered, string message) = await Eventually.CompletesAsync(client.EnterWorldAsync(characterId), "the world entry is answered").ConfigureAwait(true);

        entered.Should().BeFalse();
        message.Should().BeOneOf(GameText.Get("net.rate_limited"), GameText.Get("auth.no_answer"));
    }

    [Fact]
    public async Task StreamAnswered_Refused_ThrowsTheRefusal()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        ServerConnection connection = new(null, (_, _) => { }, (_, _) => { }, _ => { }, new ManualClock(), CancellationToken.None);
        await using ConfiguredAsyncDisposable scope = connection.ConfigureAwait(true);
        // Not signed in: the server refuses the request for its permission.
        TcpSession tcp = await connection.OpenAsync("127.0.0.1", host.TcpPort, static () => { }, CancellationToken.None)
            .ConfigureAwait(true);
        RequestOptions options = RequestOptions.Default.WithTimeout(10_000).WithEncrypt(tcp.State.EncryptionEnabled);
        Stopwatch clock = Stopwatch.StartNew();

        Func<Task> request = async () =>
        {
            using PacketScope<ListInventory> lease = PacketFactory<ListInventory>.Acquire();
            await foreach (ListInventoryReply item in tcp.StreamAnsweredAsync<ListInventoryReply>(lease.Value, options).ConfigureAwait(false))
            {
                item.Dispose();
            }
        };

        await Eventually.CompletesAsync(request.Should().ThrowAsync<RequestRejectedException>(), "the refused request ends").ConfigureAwait(true);
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5), "the refusal ends the wait, not the silence limit");
    }

    private static MultiplayerSession Client(ushort port) =>
        new(new ServerOptions { ServerHost = "127.0.0.1", ServerTcpPort = port, CharacterName = "hero" }, new PathOptions());

    private static async Task<Guid> SignUpAsync(MultiplayerSession client, ushort port, string name)
    {
        (await client.RegisterAsync("127.0.0.1", port, name, "password123").ConfigureAwait(false)).Succeeded.Should().BeTrue();
        CharacterCreationOutcome created = await client.CreateCharacterAsync(name, new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(false);
        created.Succeeded.Should().BeTrue(created.Status.ToString());
        return (await client.ListCharactersAsync().ConfigureAwait(false))[0].CharacterId;
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(30));
        while (!done())
        {
            await Task.Delay(20, limit.Token).ConfigureAwait(false);
        }
    }

    /// <summary>The live server ticking until disposed.</summary>
    private sealed class LiveHost : IAsyncDisposable
    {
        private readonly LiveServer _server;
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _ticking;

        private LiveHost(LiveServer server)
        {
            _server = server;
            _ticking = this.TickAsync(_stop.Token);
        }

        public ushort TcpPort => _server.TcpPort;

        public static async Task<LiveHost> StartAsync()
        {
            LiveServer server = await LiveServer.StartAsync().ConfigureAwait(false);
            return new LiveHost(server);
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync().ConfigureAwait(false);
            await _ticking.ConfigureAwait(false);
            _stop.Dispose();
            await _server.DisposeAsync().ConfigureAwait(false);
        }

        private async Task TickAsync(CancellationToken stop)
        {
            using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(20));
            try
            {
                while (await timer.WaitForNextTickAsync(stop).ConfigureAwait(false))
                {
                    await _server.StepAsync().ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                // The host is shutting down.
            }
        }
    }
}
