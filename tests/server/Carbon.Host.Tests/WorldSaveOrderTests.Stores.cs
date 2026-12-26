// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Economy.Bounties;

namespace Carbon.Host.Tests;

public sealed partial class WorldSaveOrderTests
{
    /// <summary>
    /// Every store a save writes to, as one list of calls. A store named in <see cref="Failing"/> writes down its call and
    /// throws; every write also ends with its token, as a database does.
    /// </summary>
    private sealed class RecordingStores :
        ITowerStore, ITraderStockStore, IRiftStore, ITreasureHuntStore, IWorldRowsStore, ICharacterStore, IChunkDeltaStore,
        IBuildPermissionStore, IBountyStore, ICodexStore, IFarmPlotStore
    {
        private readonly Lock _gate = new();

        public List<string> Calls { get; } = [];

        public HashSet<string> Failing { get; } = [];

        public Dictionary<Guid, string> Names { get; } = [];

        /// <summary>Set to hold the next commit of rows until it completes: <see cref="CommitEntered"/> completes once it waits.</summary>
        public TaskCompletionSource? CommitGate { get; set; }

        public TaskCompletionSource CommitEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set to hold the next granted right until it completes.</summary>
        public TaskCompletionSource? RightGate { get; set; }

        public TaskCompletionSource RightEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set to hold the next written hunt until it completes.</summary>
        public TaskCompletionSource? HuntGate { get; set; }

        public TaskCompletionSource HuntEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>What the commits that were not ended by their token wrote.</summary>
        public List<WorldRowsCommit> Committed { get; } = [];

        public async Task CommitAsync(WorldRowsCommit commit, CancellationToken ct = default)
        {
            if (this.CommitGate is { } gate)
            {
                this.CommitGate = null;
                this.CommitEntered.SetResult();
                await gate.Task.ConfigureAwait(false);
            }

            await this.Record(
                "rows",
                $"rows plots[{Join(commit.Plots.Select(p => $"{p.TileX},{p.TileY}"))}] chunks[{Join(commit.Chunks.Select(Where))}] " +
                $"characters[{this.Join(commit.Characters.Select(c => c.Id))}] boards[{this.Join(commit.Boards.Select(b => b.CharacterId))}]",
                ct).ConfigureAwait(false);
            this.Committed.Add(commit with
            {
                Plots = [.. commit.Plots],
                Chunks = [.. commit.Chunks],
                Characters = [.. commit.Characters],
            });
        }

        public Task SaveHighestFloorAsync(Guid characterId, int floor, CancellationToken ct = default) =>
            this.Record("tower", $"tower {this.Names[characterId]} {floor}", ct);

        public Task SaveBatchAsync(IReadOnlyList<TraderStockRecord> sales, CancellationToken ct = default) =>
            this.Record("trader", $"trader {Join(sales.Select(s => $"{s.TraderKey}"))}", ct);

        public Task SaveAsync(Guid characterId, RiftProgressRecord progress, CancellationToken ct = default) =>
            this.Record("rift", $"rift {this.Names[characterId]}", ct);

        public async Task UpsertAsync(TreasureHuntRecord record, CancellationToken ct = default)
        {
            if (this.HuntGate is { } gate)
            {
                this.HuntGate = null;
                this.HuntEntered.SetResult();
                await gate.Task.ConfigureAwait(false);
            }

            await this.Record("hunt", $"hunt.upsert {this.Names[record.CharacterId]}", ct).ConfigureAwait(false);
        }

        public Task DeleteAsync(Guid characterId, CancellationToken ct = default) =>
            this.Record("hunt", $"hunt.delete {this.Names[characterId]}", ct);

        public Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default) =>
            this.Record("characters", $"characters [{this.Join(characters.Select(c => c.Id))}]", ct);

        public Task SaveBatchAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct = default) =>
            this.Record("chunks", $"chunks [{Join(deltas.Select(Where))}]", ct);

        public async Task GrantAsync(ulong ownerId, ulong guestId, CancellationToken ct = default)
        {
            if (this.RightGate is { } gate)
            {
                this.RightGate = null;
                this.RightEntered.SetResult();
                await gate.Task.ConfigureAwait(false);
            }

            await this.Record("rights", "rights.grant", ct).ConfigureAwait(false);
        }

        public Task RevokeAsync(ulong ownerId, ulong guestId, CancellationToken ct = default) =>
            this.Record("rights", "rights.revoke", ct);

        public Task SaveBoardsAsync(IReadOnlyList<BountyBoardRecord> boards, CancellationToken ct = default) =>
            this.Record("boards", $"boards [{this.Join(boards.Select(b => b.CharacterId))}]", ct);

        public Task UpsertAsync(CharacterCodexRecord record, CancellationToken ct = default) =>
            this.Record("codex", $"codex {this.Names[record.CharacterId]}", ct);

        Task<TowerProgressRecord> ITowerStore.LoadAsync(Guid characterId, CancellationToken ct) =>
            Task.FromResult<TowerProgressRecord>(default);

        public Task<bool> TryClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) => Task.FromResult(false);

        public Task ReleaseClaimAsync(Guid characterId, int week, int milestoneBit, CancellationToken ct = default) => Task.CompletedTask;

        Task<IReadOnlyList<TraderStockRecord>> ITraderStockStore.LoadAllAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TraderStockRecord>>([]);

        Task<RiftProgressRecord> IRiftStore.LoadAsync(Guid characterId, CancellationToken ct) => Task.FromResult<RiftProgressRecord>(default);

        Task<TreasureHuntRecord?> ITreasureHuntStore.LoadAsync(Guid characterId, CancellationToken ct) =>
            Task.FromResult<TreasureHuntRecord?>(null);

        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CharacterRecord>>([]);

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default) => Task.FromResult<CharacterRecord?>(null);

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) => Task.FromResult(false);

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) => Task.FromResult(true);

        Task<IReadOnlyList<ChunkDeltaRecord>> IChunkDeltaStore.LoadAllAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ChunkDeltaRecord>>([]);

        Task<IReadOnlyList<(ulong OwnerId, ulong GuestId)>> IBuildPermissionStore.LoadAllAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(ulong OwnerId, ulong GuestId)>>([]);

        public Task<BountyBoardState?> LoadBoardAsync(Guid characterId, CancellationToken ct = default) =>
            Task.FromResult<BountyBoardState?>(null);

        public Task ForgetBoardsWithoutContractAsync(CancellationToken ct = default) => Task.CompletedTask;

        Task<CharacterCodexRecord?> ICodexStore.LoadAsync(Guid characterId, CancellationToken ct) =>
            Task.FromResult<CharacterCodexRecord?>(null);

        Task<IReadOnlyList<FarmPlotRecord>> IFarmPlotStore.LoadAsync(string worldId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<FarmPlotRecord>>([]);

        private static string Where(ChunkDeltaRecord chunk) => $"{chunk.ChunkX},{chunk.ChunkY}";

        private static string Join(IEnumerable<string> parts) => string.Join(' ', parts.Order(StringComparer.Ordinal));

        private string Join(IEnumerable<Guid> characters) => Join(characters.Select(id => this.Names[id]));

        private Task Record(string store, string call, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            lock (_gate)
            {
                bool fails = this.Failing.Contains(store);
                this.Calls.Add(fails ? call + " failed" : call);
                return fails ? Task.FromException(new IOException(store + " is down")) : Task.CompletedTask;
            }
        }
    }
}
