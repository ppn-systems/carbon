// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Host.Tests;

public sealed partial class WorldSaveOrderTests
{
    /// <summary>
    /// Hooks into an in-memory <see cref="CarbonDatabase"/> to record write order, inject failures, and gate commits.
    /// </summary>
    private sealed class RecordingStores : IDisposable
    {
        private readonly Lock _gate = new();

        public RecordingStores()
        {
            this.Database = CarbonDatabase.CreateInMemory();
            this.Database.BeforeWriteHook = (table, op) =>
            {
                (string storeKey, string callName) = Map(table, op);
                lock (_gate)
                {
                    bool fails = this.Failing.Contains(storeKey);
                    this.Calls.Add(fails ? callName + " failed" : callName);
                    if (fails)
                    {
                        throw new IOException(storeKey + " is down");
                    }
                }
            };
            this.Database.AsyncWriteGate = async (table, _, ct) =>
            {
                if (table == "world_rows" && this.CommitGate is { } commitGate)
                {
                    this.CommitGate = null;
                    this.CommitEntered.TrySetResult();
                    await commitGate.Task.WaitAsync(ct).ConfigureAwait(false);
                }
                else if (table == "build_permissions" && this.RightGate is { } rightGate)
                {
                    this.RightGate = null;
                    this.RightEntered.TrySetResult();
                    await rightGate.Task.WaitAsync(ct).ConfigureAwait(false);
                }
                else if (table == "treasure_hunts" && this.HuntGate is { } huntGate)
                {
                    this.HuntGate = null;
                    this.HuntEntered.TrySetResult();
                    await huntGate.Task.WaitAsync(ct).ConfigureAwait(false);
                }
            };
            this.Database.AfterWriteHook = (table, _) =>
            {
                if (table == "world_rows")
                {
                    this.RowsCommittedCount++;
                }
            };
        }

        public CarbonDatabase Database { get; }

        public List<string> Calls { get; } = [];

        public HashSet<string> Failing { get; } = [];

        public Dictionary<Guid, string> Names { get; } = [];

        public int RowsCommittedCount { get; set; }

        /// <summary>Set to hold the next commit of rows until it completes: <see cref="CommitEntered"/> completes once it waits.</summary>
        public TaskCompletionSource? CommitGate { get; set; }

        public TaskCompletionSource CommitEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set to hold the next granted right until it completes.</summary>
        public TaskCompletionSource? RightGate { get; set; }

        public TaskCompletionSource RightEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Set to hold the next written hunt until it completes.</summary>
        public TaskCompletionSource? HuntGate { get; set; }

        public TaskCompletionSource HuntEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Dispose() => this.Database.Dispose();

        private static (string StoreKey, string CallName) Map(string table, string op) => table switch
        {
            "tower_progress" => ("tower", "tower"),
            "trader_stock" => ("trader", "trader"),
            "rift_progress" => ("rift", "rift"),
            "treasure_hunts" when op == "UPSERT" => ("hunt", "hunt.upsert"),
            "treasure_hunts" => ("hunt", "hunt.delete"),
            "world_rows" => ("rows", "rows"),
            "characters" => ("characters", "characters"),
            "world_chunk_deltas" => ("chunks", "chunks"),
            "build_permissions" when op == "GRANT" => ("rights", "rights.grant"),
            "build_permissions" => ("rights", "rights.revoke"),
            "bounty_boards" => ("boards", "boards"),
            "character_codex" => ("codex", "codex"),
            _ => (table, $"{table}:{op}"),
        };
    }
}
