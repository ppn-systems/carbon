// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Adventures.Quests;
using Carbon.Contracts.Adventures.Quests.C2S;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Contracts.Entities.Pets.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Social.Commands.C2S;
using Carbon.Contracts.Social.Commands.S2C;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Creatures.Pets;
using Carbon.Infrastructure.Persistence;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Abstractions.Exceptions;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Memory.Objects;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// Runs the real host as a process three times on one database: a character changes its gold, bag, quest, guild and pet
/// over the wire, leaves, and finds everything after restarts.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class HostRestartStateTests
{
    private const string Name = "restartowner";
    private const string GuildName = "Restart Keepers";
    private const string GuildTag = "RSK";
    private const ushort PetSpecies = 101;

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private static readonly RequestOptions s_request =
        RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);

    [LinuxAndMacTheory]
    [OnEachProvider]
    public async Task Host_Restart_KeepsGoldBagPetQuestAndGuild(DatabaseProvider provider)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("carbon-restart-");
        using TestDatabase database = TestDatabase.Create(provider);
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            long gold = 0;
            (ushort Completed, bool Accepted, uint Progress) quest = default;
            List<(ushort Slot, ushort Item, int Count)> bag = [];
            Guid characterId = Guid.Empty;

            await RunHostAsync(database, directory.FullName, async port =>
            {
                TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
                await using (tcp.ConfigureAwait(true))
                {
                    using Pushes pushes = new(tcp);
                    await CreateCharacterAsync(tcp, directory.FullName).ConfigureAwait(true);
                    characterId = await EnterAsync(tcp).ConfigureAwait(true);

                    await CommandAsync(tcp, "/gold 50000").ConfigureAwait(true);
                    await CommandAsync(tcp, "/give wood_log 10").ConfigureAwait(true);

                    // A new character already holds the first quest, to gather wood; turning it in pays and closes it.
                    using QuestCommand turnIn = new() { Action = QuestAction.TurnIn };
                    using MutationResult turnedIn = await tcp.RequestAsync<MutationResult>(turnIn, s_request).ConfigureAwait(true);
                    turnedIn.Status.Should().Be(OpStatus.Ok);
                    await Eventually.UntilAsync(() => pushes.Quest.Completed == 1, "the quest is closed").ConfigureAwait(true);

                    using GuildCommand found = new() { Action = GuildAction.Create, GuildName = GuildName, GuildTag = GuildTag };
                    await tcp.SendAsync(found, encrypt: true).ConfigureAwait(true);
                    await Eventually.UntilAsync(() => pushes.Guild.Name == GuildName, "the guild is founded").ConfigureAwait(true);
                    await Eventually.UntilAsync(() => pushes.Gold is > 0 and < 50000, "founding the guild is paid").ConfigureAwait(true);

                    gold = pushes.Gold;
                    quest = pushes.Quest;
                    bag = await ReadBagAsync(tcp).ConfigureAwait(true);
                    bag.Should().Contain(slot => slot.Count == 10).And.HaveCountGreaterThan(1, "the quest also pays items");
                }
            }).ConfigureAwait(true);

            // Taming needs a wild monster and luck, so the stable is filled in the database while no server runs. The
            // server still reads it, and the choice of the pet that follows is made and saved over the wire.
            using (PersistenceStores stores = database.Open())
            {
                CharacterRecord saved = (await database.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
                PetRoster stable = new();
                stable.TryAdd(PetSpecies).Should().BeTrue();
                stable.TryAdd(PetSpecies).Should().BeTrue();
                await stores.Characters.SaveBatchAsync([saved with { Pets = stable.Serialize() }]).ConfigureAwait(true);
            }

            await RunHostAsync(database, directory.FullName, async port =>
            {
                TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
                await using (tcp.ConfigureAwait(true))
                {
                    using Pushes pushes = new(tcp);
                    await LoginAsync(tcp, directory.FullName).ConfigureAwait(true);
                    _ = await EnterAsync(tcp).ConfigureAwait(true);

                    using PetCommand summon = new() { Action = PetAction.Summon, Slot = 1 };
                    await tcp.SendAsync(summon, encrypt: true).ConfigureAwait(true);
                    await Eventually.UntilAsync(() => pushes.ActiveSlot == 1, "the second pet follows").ConfigureAwait(true);
                }
            }).ConfigureAwait(true);

            await RunHostAsync(database, directory.FullName, async port =>
            {
                TcpSession tcp = await ConnectAsync(port).ConfigureAwait(true);
                await using (tcp.ConfigureAwait(true))
                {
                    using Pushes pushes = new(tcp);
                    await LoginAsync(tcp, directory.FullName).ConfigureAwait(true);
                    (await EnterAsync(tcp).ConfigureAwait(true)).Should().Be(characterId);

                    await Eventually.UntilAsync(
                        () => pushes.Gold == gold && pushes.Quest == quest && pushes.ActiveSlot == 1 && pushes.Guild.Name == GuildName,
                        "gold, quest, pet and guild come back").ConfigureAwait(true);
                    pushes.PetCount.Should().Be(2);
                    pushes.Guild.Tag.Should().Be(GuildTag);
                    (await ReadBagAsync(tcp).ConfigureAwait(true)).Should().BeEquivalentTo(bag);
                }
            }).ConfigureAwait(true);
        }
        finally
        {
            PacketRegistry.Configure(null);
            directory.Delete(recursive: true);
        }
    }

    /// <summary>Starts the host, runs <paramref name="play"/> against it, and stops it with SIGTERM.</summary>
    private static async Task RunHostAsync(TestDatabase database, string directory, Func<ushort, Task> play)
    {
        ConcurrentQueue<string> log = new();
        TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using Process host = new();
        ushort tcpPort = FreeTcpPort();
        Configure(host.StartInfo, database, directory, tcpPort);
        host.OutputDataReceived += (_, e) => Record(e.Data);
        host.ErrorDataReceived += (_, e) => Record(e.Data);
        _ = host.Start();
        try
        {
            host.BeginOutputReadLine();
            host.BeginErrorReadLine();
            await Task.WhenAny(ready.Task, host.WaitForExitAsync()).WaitAsync(s_timeout).ConfigureAwait(true);
            ready.Task.IsCompleted.Should().BeTrue("the host must start; its log:\n{0}", string.Join('\n', log));

            await play(tcpPort).ConfigureAwait(true);

            using Process kill = Process.Start("kill", ["-TERM", host.Id.ToString(CultureInfo.InvariantCulture)]);
            await kill.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
            await host.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
            host.ExitCode.Should().Be(0, "SIGTERM is an orderly stop; the host's log:\n{0}", string.Join('\n', log));
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                await host.WaitForExitAsync().ConfigureAwait(true);
            }
        }

        void Record(string? line)
        {
            if (line is null)
            {
                return;
            }

            log.Enqueue(line);
            if (line.Contains("Carbon.Host ready", StringComparison.Ordinal))
            {
                _ = ready.TrySetResult();
            }
        }
    }

    private static void Configure(ProcessStartInfo start, TestDatabase database, string directory, ushort tcpPort)
    {
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.WorkingDirectory = directory;
        start.UseShellExecute = false;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;

        // Nalix keeps server.ini and its keys under the user profile.
        start.Environment["HOME"] = directory;
        start.Environment["XDG_CONFIG_HOME"] = directory;
        start.Environment["XDG_DATA_HOME"] = directory;
        start.Environment["CARBON_DB_PROVIDER"] = database.Provider == DatabaseProvider.Sqlite ? "sqlite" : "postgres";
        start.Environment["CARBON_DB_CONNECTION"] = database.ConnectionString;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        start.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";

        // Lets the character give itself gold and items with slash commands.
        start.Environment["CARBON_OWNER_ACCOUNTS"] = Name;
    }

    /// <summary>Connects, retrying while the listener starts: the host logs that it is ready just before it listens.</summary>
    private static async Task<TcpSession> ConnectAsync(ushort port)
    {
        using CancellationTokenSource deadline = new(s_timeout);
        while (true)
        {
            TcpSession tcp = new(
                new TransportOptions { Address = "127.0.0.1", Port = port, AllowTofu = true, PersistTofuKey = false, EncryptRequestsByDefault = true },
                null);
            try
            {
                _ = await tcp.ConnectWithResumeAsync("127.0.0.1", port, deadline.Token).ConfigureAwait(true);
                return tcp;
            }
            catch (NetworkException) when (!deadline.IsCancellationRequested)
            {
                await tcp.DisposeAsync().ConfigureAwait(true);
                await Task.Delay(100, deadline.Token).ConfigureAwait(true);
            }
        }
    }

    private static async Task CreateCharacterAsync(TcpSession tcp, string directory)
    {
        // The name is a listed owner, so the server made the account at its first start and no one can register it.
        await LoginAsync(tcp, directory).ConfigureAwait(true);

        CharacterLook look = TestLooks.Human;
        using CreateCharacter create = new()
        {
            CharacterName = Name,
            RaceId = look.RaceId,
            BodyType = look.BodyType,
            AppearanceOptions = look.ToOptionArray(),
        };
        using MutationResult created = await tcp.RequestAsync<MutationResult>(create, s_request).ConfigureAwait(true);
        created.Status.Should().Be(OpStatus.Ok);
    }

    private static async Task LoginAsync(TcpSession tcp, string directory)
    {
        string file = Directory.GetFiles(directory, $"owner-{Name}.txt", SearchOption.AllDirectories).Should().ContainSingle().Which;
        using SignIn login = new()
        {
            Username = Name,
            Password = (await File.ReadAllTextAsync(file).ConfigureAwait(true)).Trim(),
            ClientProtocolVersion = WireProtocol.Version,
        };
        using SignInReply account = await tcp.RequestAsync<SignInReply>(login, s_request).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);
    }

    private static async Task<Guid> EnterAsync(TcpSession tcp)
    {
        Guid characterId = Guid.Empty;
        using ListCharacters list = new();
        await foreach (ListCharactersReply item in tcp.StreamAsync<ListCharactersReply>(list, s_request).ConfigureAwait(true))
        {
            if (!item.IsTerminator && item.CharacterId != Guid.Empty)
            {
                characterId = item.CharacterId;
            }
        }

        using SelectCharacter select = new() { CharacterId = characterId, AppearanceOptions = [] };
        using SelectCharacterReply entered = await tcp.RequestAsync<SelectCharacterReply>(select, s_request).ConfigureAwait(true);
        return characterId;
    }

    private static async Task CommandAsync(TcpSession tcp, string text)
    {
        using RunCommandLine command = new() { Text = text };
        using CommandFeedbackEvent feedback = await tcp.RequestAsync<CommandFeedbackEvent>(command, s_request).ConfigureAwait(true);
        feedback.IsError.Should().BeFalse("{0} must work, and it answered {1}", text, feedback.Code);
    }

    private static async Task<List<(ushort Slot, ushort Item, int Count)>> ReadBagAsync(TcpSession tcp)
    {
        List<(ushort, ushort, int)> bag = [];
        using ListInventory request = new();
        await foreach (ListInventoryReply item in tcp.StreamAsync<ListInventoryReply>(request, s_request).ConfigureAwait(true))
        {
            if (!item.IsTerminator && item.Slot.Stack.ItemId != 0)
            {
                bag.Add((item.Slot.SlotIndex, item.Slot.Stack.ItemId, item.Slot.Stack.Quantity));
            }
        }

        return bag;
    }

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    /// <summary>The last value of each push this test reads. Pushed packets are pooled, so only copies are kept.</summary>
    private sealed class Pushes : IDisposable
    {
        private readonly IDisposable[] _subscriptions;
        private long _gold = -1;
        private int _activeSlot = -1;
        private int _petCount;
        private Tuple<ushort, bool, uint> _quest = Tuple.Create((ushort)0, false, 0U);
        private Tuple<string, string> _guild = Tuple.Create(string.Empty, string.Empty);

        public Pushes(TcpSession tcp)
        {
            _subscriptions =
            [
                tcp.On<WalletChangedEvent>(packet => Volatile.Write(ref _gold, packet.Gold)),
                tcp.On<QuestChangedEvent>(packet => Volatile.Write(ref _quest, Tuple.Create(packet.Completed, packet.Accepted, packet.Progress))),
                tcp.On<GuildChangedEvent>(packet => Volatile.Write(ref _guild, Tuple.Create(packet.Name, packet.Tag))),
                tcp.On<PetsChangedEvent>(packet =>
                {
                    Volatile.Write(ref _petCount, packet.Pets.Length);
                    Volatile.Write(ref _activeSlot, packet.ActiveSlot);
                }),
            ];
        }

        public void Dispose()
        {
            foreach (IDisposable subscription in _subscriptions)
            {
                subscription.Dispose();
            }
        }

        public long Gold => Volatile.Read(ref _gold);

        public int ActiveSlot => Volatile.Read(ref _activeSlot);

        public int PetCount => Volatile.Read(ref _petCount);

        public (ushort Completed, bool Accepted, uint Progress) Quest => Volatile.Read(ref _quest).ToValueTuple();

        public (string Name, string Tag) Guild => (Volatile.Read(ref _guild).Item1, Volatile.Read(ref _guild).Item2);
    }

    private sealed class LinuxAndMacTheoryAttribute : TheoryAttribute
    {
        public LinuxAndMacTheoryAttribute()
        {
            if (OperatingSystem.IsWindows())
            {
                this.Skip = "Windows has no SIGTERM to send to another process.";
            }
        }
    }
}
