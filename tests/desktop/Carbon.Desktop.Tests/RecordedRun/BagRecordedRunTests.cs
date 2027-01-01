// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Session;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>
/// One scripted stream of what the server says of the hero's bag, pushes and whole lists, with frames between, and what
/// the session shows after each step, held against a recording (prompt 315). A change of the recording is a change of
/// what the player sees.
/// </summary>
[Collection("GameText")]
public sealed class BagRecordedRunTests : IAsyncDisposable
{
    private readonly StringBuilder _text = new();
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-bag-run-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _session;
    private readonly BagRunFeatures _features;

    public BagRecordedRunTests()
    {
        _session = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache });
        _features = new BagRunFeatures(_session);
    }

    public async ValueTask DisposeAsync()
    {
        await _session.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public async Task TheRecordedBag_ShowsWhatItShowed()
    {
        this.EnterTheWorld("skyhaven");
        await this.ScriptAsync().ConfigureAwait(true);

        string recording = Path.Combine(
            RepositoryPaths.Root, "tests", "desktop", "Carbon.Desktop.Tests", "RecordedRun", "BagRecording.txt");
        string seen = _text.ToString();
        string recorded = File.Exists(recording) ? (await File.ReadAllTextAsync(recording).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (seen != recorded)
        {
            string actual = Path.Combine(Path.GetTempPath(), "carbon-bag-run.actual.txt");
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

    private async Task ScriptAsync()
    {
        this.Push(0, "copper_ore", 2);
        this.Push(100, "copper_ore", 1);
        this.Seen("pushes before the first list, one out of range");

        ScriptedBagServer server = await ScriptedBagServer.StartAsync().ConfigureAwait(true);
        await using (server.ConfigureAwait(true))
        {
            await this.FirstListAsync(server).ConfigureAwait(true);
            this.AfterTheList();
            await this.HalfAListAsync(server).ConfigureAwait(true);
            await this.NextListAsync(server).ConfigureAwait(true);
        }

        await this.EndingsAsync().ConfigureAwait(true);
    }

    private async Task FirstListAsync(ScriptedBagServer server)
    {
        Task reading = _features.FetchAsync(server.Client, CancellationToken.None);
        await server.ReadRequestAsync().ConfigureAwait(true);
        this.Seen("the list is asked for");
        await server.SendAsync(0, this.Id("copper_ore"), 4).ConfigureAwait(true);
        await server.SendAsync(1, this.Id("raw_meat"), 3, freshness: 600f).ConfigureAwait(true);
        this.Push(1, "raw_meat", 5, freshness: 700f);
        this.Push(3, "wood_sword", 1, durability: 40f, level: 2);
        this.Push(100, "copper_ore", 9);
        this.Seen("pushes during the list: a slot it also names, one it does not, one out of range");
        await server.SendAsync(2, this.Id("raw_meat"), 2, freshness: 300f).ConfigureAwait(true);
        await server.SendAsync(100, this.Id("copper_ore"), 1).ConfigureAwait(true);
        await server.SendAsync(3, this.Id("copper_ore"), 8).ConfigureAwait(true);
        await server.SendAsync(4, this.Id("rotten_food"), 1, upgrade: 3).ConfigureAwait(true);
        await server.EndAsync().ConfigureAwait(true);
        await reading.ConfigureAwait(true);
        this.Seen("the list is complete");
    }

    private void AfterTheList()
    {
        this.Frames(3, 0.5f);
        this.Seen("two stacks age");
        this.Push(0, "copper_ore", 9);
        this.Frames(1, 0.1f);
        this.Seen("a gain that has not settled");
        this.Frames(3, 0.1f);
        this.Seen("the gain");
        this.Push(0, "copper_ore", 6);
        this.Push(6, "copper_ore", 3);
        this.Frames(4, 0.1f);
        this.Seen("a split is no news");
        this.Push(2, "rotten_food", 2);
        this.Frames(4, 0.1f);
        this.Seen("a stack spoils");
        this.Push(6, null, 0);
        this.Frames(4, 0.1f);
        this.Seen("a slot is told to be empty");
        this.Alert(DurabilityAlertKind.AboutToBreak, "wood_sword", 2);
        this.Seen("an item is about to break");
        this.Push(3, null, 0);
        this.Alert(DurabilityAlertKind.Broke, "wood_sword", 2);
        this.Frames(4, 0.1f);
        this.Seen("an item breaks");
    }

    private async Task HalfAListAsync(ScriptedBagServer server)
    {
        using CancellationTokenSource lost = new();
        Task reading = _features.FetchAsync(server.Client, lost.Token);
        await server.ReadRequestAsync().ConfigureAwait(true);
        await server.SendAsync(0, this.Id("copper_ore"), 40).ConfigureAwait(true);
        this.Push(7, "copper_ore", 2);
        this.Frames(4, 0.1f);
        this.Seen("half a list, a push and frames");
        await lost.CancelAsync().ConfigureAwait(true);
        await ((Func<Task>)(() => reading)).Should().ThrowAsync<OperationCanceledException>().ConfigureAwait(true);
        this.Frames(4, 0.1f);
        this.Seen("the list stopped half way");
    }

    private async Task NextListAsync(ScriptedBagServer server)
    {
        Task reading = _features.FetchAsync(server.Client, CancellationToken.None);
        await server.ReadRequestAsync().ConfigureAwait(true);
        await server.SendAsync(0, this.Id("copper_ore"), 40).ConfigureAwait(true);
        await server.SendAsync(1, this.Id("raw_meat"), 5, freshness: 500f).ConfigureAwait(true);
        await server.EndAsync().ConfigureAwait(true);
        await reading.ConfigureAwait(true);
        this.Frames(4, 0.1f);
        this.Seen("the next list: what it brought is no news");
        this.Push(8, "copper_ore", 1);
        this.Frames(4, 0.1f);
        this.Seen("a gain after it");
    }

    private async Task EndingsAsync()
    {
        this.Push(9, "copper_ore", 1);
        _features.LoseTheConnection();
        this.Frames(4, 0.1f);
        this.Seen("a lost link keeps the bag, and what waited is told");
        this.EnterTheWorld("cave_1");
        this.Frames(4, 0.1f);
        this.Seen("a journey keeps the bag");
        await _session.LogoutAsync().ConfigureAwait(true);
        this.Seen("another hero sees none of it");
        this.EnterTheWorld("skyhaven");
        this.Push(0, "copper_ore", 1);
        this.Frames(4, 0.1f);
        this.Seen("a push of the next hero before their list is no news");
    }

    private void EnterTheWorld(string world)
    {
        _session.Feature<GameConfigSession>().Apply(Catalog());
        _session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: world,
            worldKind: WorldKind.TownHub,
            generatorKind: "skyhaven",
            worldSeed: 50501UL,
            frequency: 0.02f,
            position: Vector2.Zero));
    }

    private static ConfigCatalog Catalog()
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["structures", "status_effects", "items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1U, utf8));
        }

        return new ConfigCatalog(1U, [.. entries]);
    }

    private ushort Id(string code) => (ushort)_session.Items.Rules.ItemCatalog.ResolveId(code);

    private void Push(ushort slot, string? code, int count, float durability = 0f, byte level = 0, float freshness = 0f)
    {
        using InventorySlotChangedEvent packet = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = slot,
                Stack = new ItemStackWire { ItemId = code is null ? (ushort)0 : this.Id(code), Quantity = count, Durability = durability, UpgradeLevel = level },
                FreshnessSeconds = freshness,
            },
        };
        _features.Take(packet);
    }

    private void Alert(DurabilityAlertKind kind, string code, byte level)
    {
        using ItemDurabilityAlertEvent packet = new() { Kind = kind, ItemId = this.Id(code), UpgradeLevel = level };
        _features.Take(packet);
    }

    private void Frames(int count, float seconds)
    {
        for (int i = 0; i < count; i++)
        {
            _session.Update(seconds, Vector2.Zero, sprint: false);
        }
    }

    private void Seen(string step)
    {
        _ = _text.Append("== ").Append(step).Append('\n');
        _ = _text.Append(_session.IsInventoryLoaded ? "arrived\n" : "not arrived\n");
        ItemSlot[] copy = new ItemSlot[_session.Inventory.Capacity];
        _session.CopyInventorySlots(copy);
        for (int i = 0; i < _session.Inventory.Capacity; i++)
        {
            this.Slot("slot", i, _session.Inventory.GetSlot(i));
            this.Slot("shown", i, _session.GetInventorySlot(i));
            this.Slot("copy", i, copy[i]);
        }

        List<HudNotice> notices = [];
        _session.Events.DrainHudNotifications(notices);
        foreach (HudNotice notice in notices)
        {
            _ = _text.Append("notice ").Append(notice.Tone).Append(' ').Append(notice.Text).Append('\n');
        }

        List<CombatFeedbackEvent> numbers = [];
        _session.Events.DrainCombatEvents(numbers);
        foreach (CombatFeedbackEvent number in numbers)
        {
            _ = _text.Append(CultureInfo.InvariantCulture, $"number {number.Label} {number.Amount} at {number.WorldPosition.X} {number.WorldPosition.Y}")
                .Append(number.IsCritical ? " critical" : string.Empty).Append(number.IsHeal ? " heal" : string.Empty).Append('\n');
        }

        List<ItemBreakEvent> breaks = [];
        _session.Events.DrainItemBreakEvents(breaks);
        foreach (ItemBreakEvent broke in breaks)
        {
            _ = _text.Append(CultureInfo.InvariantCulture, $"broke {broke.ItemId} +{broke.UpgradeLevel}\n");
        }
    }

    private void Slot(string name, int index, in ItemSlot slot)
    {
        if (slot != ItemSlot.Empty)
        {
            _ = _text.Append(CultureInfo.InvariantCulture,
                $"{name} {index}: {slot.ItemId} x{slot.Quantity} wear {slot.Durability} +{slot.UpgradeLevel} fresh {slot.FreshnessSeconds:0.##}\n");
        }
    }
}
