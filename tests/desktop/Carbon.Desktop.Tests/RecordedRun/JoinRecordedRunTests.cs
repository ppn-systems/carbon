// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters.C2S;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Testing;
using FluentAssertions;
using Nalix.Codec.Pooling;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// Every way into a world and out of it, against a server that says each push before and after its answer, and what is
/// kept after each step, held against a recording (prompt 326). A change of the recording is a change of what is
/// forgotten, told or sent.
/// </summary>
[Collection("GameText")]
public sealed class JoinRecordedRunTests : IAsyncDisposable
{
    private static readonly Guid s_first = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid s_second = new("22222222-2222-2222-2222-222222222222");

    private readonly StringBuilder _text = new();
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-join-run-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly JoinRunFeatures _features;
    private ScriptedWorldServer _server = null!;
    private JoinRunState _state = null!;

    public JoinRecordedRunTests()
    {
        _session = new MultiplayerSession(new ServerOptions { CharacterName = "fallback" }, new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache }, new ManualClock());
        _features = new JoinRunFeatures(_session);
    }

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (_server is not null)
        {
            await _server.DisposeAsync().ConfigureAwait(false);
        }

        _features.Dispose();

        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task TheRecordedJoins_ForgetWhatTheyForgot()
    {
        _server = await ScriptedWorldServer.StartAsync().ConfigureAwait(true);
        _features.SignIn(_server.Client, SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        ((System.Collections.Concurrent.ConcurrentDictionary<Guid, string>)JoinRunFeatures.Field(_session.Parts.Core.Roster, "_characterNames"))
            [s_first] = "first";
        _state = new JoinRunState(_session, _features);

        await this.EnterAsync("an entry", s_first).ConfigureAwait(true);
        await this.FailedEntriesAsync().ConfigureAwait(true);
        await this.EnterAsync("a second hero on the same link", s_second).ConfigureAwait(true);
        await this.JourneysAsync().ConfigureAwait(true);
        await this.LostLinksAsync().ConfigureAwait(true);
        await this.SignOutAsync().ConfigureAwait(true);

        string recording = Path.Combine(
            RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "JoinRecording.txt");
        string seen = _text.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-join-run.actual.txt");
            await File.WriteAllTextAsync(actual, seen).ConfigureAwait(true);
            string[] then = recorded.Split('\n');
            string[] now = seen.Split('\n');
            int line = 0;
            while (line < then.Length && line < now.Length && then[line] == now[line])
            {
                line++;
            }

            seen.Should().Be(recorded, $"line {line + 1} is the first that differs; what was seen is in {actual}");
        }
    }

    private async Task EnterAsync(string step, Guid characterId)
    {
        _state.Fill();
        _state.Write(_text, step + ": filled");
        Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(characterId);
        SelectCharacter select = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(true);
        _state.Write(_text, $"{step}: asked, look {select.HasLook}");
        JoinRunPushes.Before(_features);
        _state.Write(_text, step + ": told before the answer");
        await _server.AnswerAsync<SelectCharacterReply>(select, static enter => World(enter, "skyhaven", "skyhaven")).ConfigureAwait(true);
        ListInventory bag = await _server.ExpectAsync<ListInventory>().ConfigureAwait(true);
        _state.Write(_text, step + ": answered");
        JoinRunPushes.After(_features);
        _state.Write(_text, step + ": told after the answer");
        await this.SendBagAsync(bag, 3).ConfigureAwait(true);
        (bool succeeded, string message) = await Eventually.CompletesAsync(entering, "the world entry ends").ConfigureAwait(true);
        _state.Write(_text, $"{step}: done {succeeded} \"{message}\" as {_session.ActiveCharacterName}");
        this.Frame();
        _state.Write(_text, step + ": a frame later");
        await this.SentAsync().ConfigureAwait(true);
    }

    private async Task FailedEntriesAsync()
    {
        await this.RefusedAsync("refused", OpStatus.NotFound).ConfigureAwait(true);
        await this.RefusedAsync("busy", OpStatus.Conflict).ConfigureAwait(true);

        _state.Fill();
        Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(s_second);
        _ = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(true);
        (bool succeeded, string message) = await Eventually.CompletesAsync(entering, "the world entry ends").ConfigureAwait(true);
        _state.Write(_text, $"never answered: {succeeded} \"{message}\"");
        await this.SentAsync().ConfigureAwait(true);
    }

    private async Task RefusedAsync(string step, OpStatus status)
    {
        _state.Fill();
        Task<(bool Succeeded, string Message)> entering = _session.EnterWorldAsync(s_second, new Contracts.Identity.Characters.CharacterLook(1, 0, [0, 0, 0, 0]));
        SelectCharacter select = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(true);
        _state.Write(_text, $"{step}: asked, look {select.HasLook}");
        await _server.AnswerAsync<SelectCharacterReply>(select, enter => enter.Status = status).ConfigureAwait(true);
        (bool succeeded, string message) = await Eventually.CompletesAsync(entering, "the world entry ends").ConfigureAwait(true);
        _state.Write(_text, $"{step}: {succeeded} \"{message}\"");
        await this.SentAsync().ConfigureAwait(true);
    }

    private async Task JourneysAsync()
    {
        await this.JourneyAsync("a journey out", "cave_1", WorldKind.Dungeon, "cavern").ConfigureAwait(true);
        await this.JourneyAsync("a journey home", "skyhaven", WorldKind.TownHub, "skyhaven").ConfigureAwait(true);
        await this.JourneyAsync("a journey into the tower", "tower", WorldKind.Dungeon, "tower").ConfigureAwait(true);
        await this.JourneyAsync("a journey out of the tower", "skyhaven", WorldKind.TownHub, "skyhaven").ConfigureAwait(true);
    }

    private async Task JourneyAsync(string step, string world, WorldKind kind, string generator)
    {
        _state.Fill();
        using (WorldZoneTransferredEvent transfer = new()
        {
            PlayerNetworkId = 10UL,
            WorldId = world,
            WorldKind = kind,
            GeneratorKind = generator,
            WorldSeed = 1337UL,
            Frequency = 0.02f,
            PositionX = 64f,
            PositionY = 64f,
            ServerTick = 900UL,
        })
        {
            _features.Take(transfer);
        }

        _state.Write(_text, step + ": at the packet");
        this.Frame();
        _state.Write(_text, step + ": in the frame");
        await this.SentAsync().ConfigureAwait(true);
    }

    private async Task LostLinksAsync()
    {
        await this.ReturnAsync("a return into the same world", "skyhaven", "skyhaven").ConfigureAwait(true);
        await this.ReturnAsync("a return into another world", "cave_1", "cavern").ConfigureAwait(true);
    }

    private async Task ReturnAsync(string step, string world, string generator)
    {
        _state.Fill();
        _features.LoseTheConnection();
        _state.Write(_text, step + ": the link is lost");
        _state.Fill();
        Task<bool> returning = _features.RejoinAsync(_server.Client);
        SelectCharacter select = await _server.ExpectAsync<SelectCharacter>().ConfigureAwait(true);
        _state.Write(_text, $"{step}: asked, look {select.HasLook}");
        JoinRunPushes.Before(_features);
        _state.Write(_text, step + ": told before the answer");
        await _server.AnswerAsync<SelectCharacterReply>(select, enter => World(enter, world, generator)).ConfigureAwait(true);
        ListInventory bag = await _server.ExpectAsync<ListInventory>().ConfigureAwait(true);
        bool returned = await Eventually.CompletesAsync(returning, "the return to the title ends").ConfigureAwait(true);
        _state.Write(_text, $"{step}: answered {returned}");
        JoinRunPushes.After(_features);
        _state.Write(_text, step + ": told after the answer");
        await this.SendBagAsync(bag, 4).ConfigureAwait(true);
        await Eventually.UntilAsync(() => _session.GetInventorySlot(0).Quantity == 4, "the bag is filled again").ConfigureAwait(true);
        this.Frame();
        _state.Write(_text, step + ": a frame later");
        await this.SentAsync().ConfigureAwait(true);
    }

    private async Task SignOutAsync()
    {
        _state.Fill();
        await Eventually.CompletesAsync(_session.LogoutAsync(), "the logout ends").ConfigureAwait(true);
        _state.Write(_text, $"a sign-out: as '{_session.ActiveCharacterName}'");
        await this.SentAsync().ConfigureAwait(true);
        _features.SignInAgain();
        await this.EnterAsync("another hero", s_second).ConfigureAwait(true);
    }

    private void Frame() => _session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

    private async Task SendBagAsync(ListInventory request, int count)
    {
        await _server.AnswerAsync<ListInventoryReply>(request, line =>
        {
            line.Slot = new ItemSlotWire { SlotIndex = 0, Stack = new ItemStackWire { ItemId = 1, Quantity = count } };
        }).ConfigureAwait(true);
        await _server.AnswerAsync<ListInventoryReply>(request, static line =>
        {
            line.IsEndOfStream = true;
            line.IsTerminator = true;
        }).ConfigureAwait(true);
    }

    // A last packet of our own, so that everything sent before it has arrived.
    private async Task SentAsync()
    {
        using (PacketScope<SelectTitle> lease = PacketFactory<SelectTitle>.Acquire())
        {
            lease.Value.TitleId = "sentinel";
            await _server.Client.SendAsync(lease.Value, false, CancellationToken.None).ConfigureAwait(true);
        }

        while ((await _server.ExpectAsync<SelectTitle>().ConfigureAwait(true)).TitleId != "sentinel")
        {
        }

        string sent = _server.TakeReceived();
        sent = sent.EndsWith("SelectTitle", StringComparison.Ordinal) ? sent[..^"SelectTitle".Length].TrimEnd() : sent;
        _ = _text.Append("sent ").Append(sent).Append('\n');
    }

    private static void World(SelectCharacterReply enter, string world, string generator)
    {
        enter.Status = OpStatus.Ok;
        enter.PlayerNetworkId = JoinRunPushes.Own;
        enter.WorldSeed = 1337UL;
        enter.TileSize = 32f;
        enter.Frequency = 0.02f;
        enter.PositionX = 16f;
        enter.PositionY = 16f;
        enter.ServerTick = 300UL;
        enter.TickRate = 30;
        enter.Power = 800UL;
        enter.CurrentHealth = 90f;
        enter.MaxHealth = 120f;
        enter.WorldId = world;
        enter.WorldKind = world == "skyhaven" ? WorldKind.TownHub : WorldKind.Dungeon;
        enter.GeneratorKind = generator;
    }
}
