// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Progression.Quests;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// One scripted run through every way a quest counts, is paid, skipped and found again (prompt 288). After each step it
/// writes the packets a client gets, in their order, the quest fields, bag and gold of the saved row and the bag and
/// wallet of the live character. The text was recorded on the code before the quests were cut into parts.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class QuestRecordingTests
{
    private const ulong Conn = QuestWorldFixture.Conn;

    [Fact]
    public async Task EveryWayAQuestMoves_StaysAsItWasRecorded()
    {
        StringBuilder record = new();
        await ChainAsync(record).ConfigureAwait(true);
        await ReorderedAsync(record).ConfigureAwait(true);
        await RiftAsync(record).ConfigureAwait(true);

        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "quests.txt");
        string expected = File.Exists(path) ? (await File.ReadAllTextAsync(path).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        string now = record.ToString();
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), "carbon-recording-quests.txt");
            await File.WriteAllTextAsync(written, now).ConfigureAwait(true);
            Assert.Fail($"the behaviour recorded in Recordings/quests.txt stays; what happens now is in {written}");
        }
    }

    private static async Task ChainAsync(StringBuilder record)
    {
        Recorder r = new(record);
        QuestWorldFixture f = r.Start(new QuestWorldFixture(sink: r.Sink, characters: r.Store));
        await r.StepAsync("enter new").ConfigureAwait(true);

        // Items held: the first quest, counted from the bag.
        f.Give("wood_log", 8);
        await r.DoAsync("gather", f.World.TryMoveInventorySlot(Conn, 3, 20, 0)).ConfigureAwait(true);
        f.FillBag("stone_chunk");
        await r.DoAsync("turn in with a full bag", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        f.ClearBag();
        long room = f.Hero.Wallet.GoldCap - f.Hero.Wallet.Gold;
        f.Hero.Wallet.TryCredit(CurrencyKind.Gold, room, CurrencyReason.Quest, 0UL);
        await r.DoAsync("turn in with a full wallet", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        f.Hero.Wallet.TrySpend(CurrencyKind.Gold, room, CurrencyReason.Quest, 0UL);
        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        await r.DoAsync("turn in again", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        await r.DoAsync("skip what cannot be skipped", f.World.TrySkipQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("hide", f.World.TryTrackQuest(Conn, tracked: false)).ConfigureAwait(true);
        await r.DoAsync("show", f.World.TryTrackQuest(Conn, tracked: true)).ConfigureAwait(true);

        // Deeds.
        r.At("first_hunt", accepted: false);
        await r.DoAsync("accept a kill quest", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("accept it twice", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in too early", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        for (int i = 0; i < f.Current.Count; i++)
        {
            f.Kill(101);
            await r.StepAsync("kill").ConfigureAwait(true);
        }

        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);

        // What already counts when the quest is taken.
        f.Give("wood_log", 4);
        f.Build(StructureKind.Campfire, -2, 0);
        await r.StepAsync("build before the quest").ConfigureAwait(true);
        r.At("first_fire", accepted: false);
        await r.DoAsync("accept with the structure there", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);

        f.WalkInto(BiomeKind.AncientForest);
        await r.StepAsync("walk before the quest").ConfigureAwait(true);
        r.At("deep_forest", accepted: false);
        await r.DoAsync("accept with the biome known", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);

        // The level.
        f.Hero.Power = 200_000UL;
        r.At("stronger", accepted: false);
        await r.DoAsync("accept at the level", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);

        // The stored best.
        f.World.StoredBests = new FixedBests(7);
        r.At("tower_five", accepted: false);
        OpStatus stored = f.World.TryAcceptQuest(Conn);
        await f.World.QuestBestRead.ConfigureAwait(true);
        await r.DoAsync("accept with a stored best", stored).ConfigureAwait(true);
        await r.DoAsync("turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);

        // Talk.
        r.At("meet_elder", accepted: false);
        await r.DoAsync("accept a talk quest", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in alone", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        ulong smith = f.SpawnNpc(204);
        await r.DoAsync("turn in beside the smith", f.World.TryTurnInQuest(Conn, smith)).ConfigureAwait(true);
        ulong elder = f.SpawnNpc(215);
        f.ClearBag();
        await r.DoAsync("turn in beside the elder", f.World.TryTurnInQuest(Conn, elder)).ConfigureAwait(true);

        // Skip.
        r.At("together_rift_one", accepted: true);
        await r.DoAsync("skip", f.World.TrySkipQuest(Conn)).ConfigureAwait(true);

        // Creative mode.
        r.At("first_hunt", accepted: true);
        f.World.CreativeModes.SetCreativeLocked(f.Hero, creative: true);
        await r.StepAsync("creative mode").ConfigureAwait(true);
        f.Kill(101);
        await r.StepAsync("creative kill").ConfigureAwait(true);
        await r.DoAsync("creative turn in", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
        await r.DoAsync("creative skip", f.World.TrySkipQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("creative track", f.World.TryTrackQuest(Conn, tracked: false)).ConfigureAwait(true);
        r.At("first_hunt", accepted: false);
        await r.DoAsync("creative accept", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);

        // The end of the chain.
        f.World.CreativeModes.SetCreativeLocked(f.Hero, creative: false);
        f.Hero.Quest = f.Hero.Quest with { Completed = QuestCatalog.Embedded.Count, QuestId = null };
        await r.DoAsync("accept after the last", f.World.TryAcceptQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("skip after the last", f.World.TrySkipQuest(Conn)).ConfigureAwait(true);
        await r.DoAsync("turn in after the last", f.World.TryTurnInQuest(Conn, 0UL)).ConfigureAwait(true);
    }

    private static async Task ReorderedAsync(StringBuilder record)
    {
        const string kill = "\"chapter\":1,\"kind\":\"Kill\",\"target\":\"wild_slime\",\"count\":5";
        QuestCatalog chain = QuestCatalog.LoadFromJson(
            $$"""{"version":1,"quests":[{"id":"b",{{kill}}},{"id":"a",{{kill}}},{"id":"c",{{kill}}}]}""");
        foreach (CharacterQuest saved in new CharacterQuest[]
        {
            new(0, true, 3L, false, "a"),
            new(1, true, 4L, true, "gone"),
            new(9, false, 0L, false),
            new(0, true, 2L, false, "b"),
        })
        {
            Recorder r = new(record);
            r.Start(new QuestWorldFixture(sink: r.Sink, characters: r.Store, quests: chain, quest: saved));
            await r.StepAsync(string.Create(CultureInfo.InvariantCulture, $"re-entry of {saved.Completed} {saved.QuestId}")).ConfigureAwait(true);
        }
    }

    private static async Task RiftAsync(StringBuilder record)
    {
        using RiftWorldFixture f = new();
        RiftWorldFixture.Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party).ConfigureAwait(true);
        f.State(party[0]).Quest = QuestWorldFixture.QuestAt("first_night");
        f.State(party[1]).Quest = QuestWorldFixture.QuestAt("together_rift_five");
        int seen = f.Sink.QuestStatuses.Count;
        WorldProbe.OnPlayerDeed(f.WorldOf(party[0]), f.State(party[0]), PlayerDeed.Sleep, 0U, 1);
        f.Step(1);
        f.Win();
        f.Step(1);
        foreach ((ulong connection, CharacterQuest quest) in f.Sink.QuestStatuses.Skip(seen))
        {
            _ = record.Append(CultureInfo.InvariantCulture, $"rift SendQuestChangedEvent {(connection == party[0].Connection ? "An" : "Binh")} ").Append(Fields(quest)).Append('\n');
        }
    }

    private static string Fields(in CharacterQuest q) =>
        string.Create(CultureInfo.InvariantCulture, $"done={q.Completed} id={q.QuestId ?? "-"} accepted={q.Accepted} progress={q.Progress} hidden={q.Hidden}");

    private sealed class FixedBests(int best) : IStoredBests
    {
        public Task<int> ReadBestAsync(QuestGoalKind kind, Guid characterId) => Task.FromResult(best);
    }

    private sealed class Recorder
    {
        private static readonly string[] s_kept =
            ["SendQuestChangedEvent ", "SendSystemNoticeEvent ", "SendInventorySlotChangedEvent ", "SendWalletChangedEvent ", "SendCodexProgress ", "SendActionRefused "];

        private readonly StringBuilder _record;
        private QuestWorldFixture _fixture = null!;
        private CharacterRecord? _saved;
        private int _read;

        public Recorder(StringBuilder record)
        {
            _record = record;
            this.Store = Substitute.For<ICharacterStore>();
            _ = this.Store.SaveBatchAsync(Arg.Any<IReadOnlyList<CharacterRecord>>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                _saved = call.Arg<IReadOnlyList<CharacterRecord>>()[^1];
                return Task.CompletedTask;
            });
        }

        public TranscriptSink Sink { get; } = new();

        public ICharacterStore Store { get; }

        public QuestWorldFixture Start(QuestWorldFixture fixture) => _fixture = fixture;

        public void At(string questId, bool accepted)
        {
            _fixture.Hero.Quest = QuestWorldFixture.QuestAt(questId, accepted);
            _ = _record.Append("# now at ").Append(questId).Append('\n');
        }

        public Task DoAsync(string label, OpStatus status) => this.StepAsync($"{label}: {status}");

        public async Task StepAsync(string label)
        {
            _fixture.Step(1);
            _saved = null;
            await _fixture.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);

            _ = _record.Append("== ").Append(label).Append('\n');
            string text = this.Sink.Text;
            string last = string.Empty;
            foreach (string line in text[_read..].Split('\n'))
            {
                // The stats and the codex snapshot carry far more than a quest moves: that they were sent is enough.
                string? kept = line.StartsWith("SendPlayerStatsChangedEvent ", StringComparison.Ordinal) ? "SendPlayerStatsChangedEvent"
                    : line.StartsWith("SendCodexStatus ", StringComparison.Ordinal) ? "SendCodexStatus"
                    : Array.Exists(s_kept, k => line.StartsWith(k, StringComparison.Ordinal)) ? line
                    : null;
                if (kept is not null && !(kept == last && kept == "SendPlayerStatsChangedEvent"))
                {
                    _ = _record.Append(kept).Append('\n');
                    last = kept;
                }
            }

            _read = text.Length;
            if (_saved is { } saved)
            {
                _ = _record.Append(CultureInfo.InvariantCulture, $"saved {Fields(saved.Quest)} gold={saved.Gold} bag=")
                    .Append(Bag(Read(saved.InventoryBlob))).Append('\n');
            }

            PlayerState hero = _fixture.Hero;
            _ = _record.Append(CultureInfo.InvariantCulture, $"live {Fields(hero.Quest)} gold={hero.Wallet.Gold} power={hero.Power} bag=")
                .Append(Bag(hero.Inventory)).Append('\n');
        }

        private static InventoryContainer Read(byte[] blob)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            _ = InventoryBinaryCodec.TryDeserializeInto(blob, bag);
            return bag;
        }

        private static string Bag(InventoryContainer bag) => string.Join(
            ' ',
            Enumerable.Range(0, bag.Capacity)
                .Where(i => bag.GetSlot(i).ItemId != 0U)
                .Select(i => string.Create(CultureInfo.InvariantCulture, $"{i}:{bag.GetSlot(i).ItemId}x{bag.GetSlot(i).Quantity}")));
    }
}
