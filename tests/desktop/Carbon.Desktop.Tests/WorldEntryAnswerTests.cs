// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core;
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
/// Every try to enter the world ends with an answer (issue 476): when a request of the join is refused, when the server
/// is slower than the client waits, and when the client is gone before the server is done.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed partial class WorldEntryAnswerTests
{
    // Far past the longest wait of the client, so reaching it means the wait has no end.
    private static readonly TimeSpan s_noEnd = TimeSpan.FromSeconds(30);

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

    [Fact]
    public async Task EnterWorld_ServerSlowerThanTheClientWaits_SaysSoAndTheNextTryIsSafe()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = Client(host.TcpPort);
        await using ConfiguredAsyncDisposable playing = client.ConfigureAwait(true);
        Guid characterId = await SignUpAsync(client, host.TcpPort, "patient").ConfigureAwait(true);
        host.Characters.Hold();

        (bool entered, string message) = await Eventually.CompletesAsync(client.EnterWorldAsync(characterId), "the world entry is answered").ConfigureAwait(true);

        entered.Should().BeFalse();
        message.Should().Be(GameText.Get("auth.no_answer"));

        // The server lets the first try in now, so the second meets a character that is already in the world.
        host.Characters.Release();
        Guid accountId = host.Characters.LastAccountId;
        await UntilAsync(() => host.World.IsAccountOnline(accountId)).ConfigureAwait(true);

        (bool again, string why) = await Eventually.CompletesAsync(client.EnterWorldAsync(characterId), "the world entry is answered").ConfigureAwait(true);

        again.Should().BeTrue(why);
        host.World.IsAccountOnline(accountId).Should().BeTrue();
    }

    [Fact]
    public async Task EnterWorld_TheStoreThrows_IsAnsweredAndNotLeftToTheClientsLimit()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = Client(host.TcpPort);
        await using ConfiguredAsyncDisposable playing = client.ConfigureAwait(true);
        Guid characterId = await SignUpAsync(client, host.TcpPort, "broken").ConfigureAwait(true);
        host.Characters.Break();

        (bool entered, string message) = await Eventually.CompletesAsync(client.EnterWorldAsync(characterId), "the world entry is answered").ConfigureAwait(true);

        entered.Should().BeFalse();
        message.Should().NotBe(GameText.Get("auth.no_answer"), "the server itself says that entering failed");
    }

    [Fact]
    public async Task EnterWorld_ClientGoneWhileItsCharacterIsRead_LeavesNobodyInTheWorld()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = Client(host.TcpPort);
        Guid characterId = await SignUpAsync(client, host.TcpPort, "leaver").ConfigureAwait(true);
        host.Characters.Hold();
        Task<(bool, string)> joining = client.EnterWorldAsync(characterId);
        await Eventually.CompletesAsync(host.Characters.Held, "the server holds the request").ConfigureAwait(true);

        await client.DisposeAsync().ConfigureAwait(true);
        await UntilAsync(() => host.ConnectionCount == 0).ConfigureAwait(true);
        host.Characters.Release();

        // Nothing tells that the handler is done; a player it admits is there at once.
        await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(true);
        host.World.IsAccountOnline(host.Characters.LastAccountId).Should().BeFalse();
        _ = joining.ContinueWith(static task => task.Exception, TaskScheduler.Default);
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
        using CancellationTokenSource limit = new(s_noEnd);
        while (!done())
        {
            await Task.Delay(20, limit.Token).ConfigureAwait(false);
        }
    }

    // Reads of one character can be held back, as a slow database would.
    private sealed class HoldableCharacterStore(ICharacterStore inner) : ICharacterStore
    {
        private TaskCompletionSource _release = Completed();
        private TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Held => _held.Task;

        public Guid LastAccountId { get; private set; }

        public void Hold()
        {
            _held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void Release() => _release.TrySetResult();

        private bool _broken;

        /// <summary>Makes every later read of a character throw.</summary>
        public void Break() => _broken = true;

        public async Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default)
        {
            if (_broken)
            {
                throw new InvalidOperationException("The store is broken.");
            }

            CharacterRecord? record = await inner.FindByIdAsync(characterId, ct).ConfigureAwait(false);
            if (record is not null)
            {
                this.LastAccountId = record.AccountId;
            }

            Task release = _release.Task;
            if (!release.IsCompleted)
            {
                _ = _held.TrySetResult();
                // Not cancellable: a read that is under way finishes, whatever the handler's own limit says.
                await release.ConfigureAwait(false);
            }

            return record;
        }

        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
            inner.ListByAccountAsync(accountId, ct);

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) => inner.ExistsByNameAsync(name, ct);

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) => inner.TryCreateAsync(character, ct);

        public Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default) =>
            inner.SaveBatchAsync(characters, ct);

        private static TaskCompletionSource Completed()
        {
            TaskCompletionSource source = new();
            source.SetResult();
            return source;
        }
    }

    /// <summary>The live server with a character store the test can stall or break, ticking until disposed.</summary>
    private sealed class LiveHost : IAsyncDisposable
    {
        private readonly LiveServer _server;
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _ticking;

        private LiveHost(LiveServer server, HoldableCharacterStore characters)
        {
            _server = server;
            this.Characters = characters;
            _ticking = this.TickAsync(_stop.Token);
        }

        public ushort TcpPort => _server.TcpPort;

        public WorldDirectory World => _server.Worlds;

        public HoldableCharacterStore Characters { get; }

        public int ConnectionCount => _server.ConnectionCount;

        public static async Task<LiveHost> StartAsync()
        {
            HoldableCharacterStore? characters = null;
            LiveServer server = await LiveServer.StartAsync(inner => characters = new HoldableCharacterStore(inner)).ConfigureAwait(false);
            return new LiveHost(server, characters!);
        }

        public async ValueTask DisposeAsync()
        {
            this.Characters.Release();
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
