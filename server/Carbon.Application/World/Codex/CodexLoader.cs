// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Codex;
using Carbon.Application.Data.Stores.Progression;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Codex;

/// <summary>
/// Reads the codex of each player who entered, adds what they found meanwhile, and asks again for one whose read failed
/// (ADR-079).
/// </summary>
internal sealed class CodexLoader(
    Lock gate,
    PlayerRegistry players,
    CodexStore? store,
    CodexTransferCache cache,
    CodexDiscoveries discoveries,
    CodexSender sender,
    ILogger? logger) : ICodexHydration
{
    private readonly List<Task> _pendingHydrations = [];

    // Players whose codex is being read, under gate.
    private readonly HashSet<PlayerState> _loading = [];

    /// <summary>Starts async hydration for <paramref name="player"/> after <c>TryEnterWorld</c> releases the world lock.</summary>
    public void StartHydration(PlayerState player)
    {
        ArgumentNullException.ThrowIfNull(player);

        Task hydration = this.HydratePlayerAsync(player);
        lock (_pendingHydrations)
        {
            // Finished loads are let go, or the list keeps one task for every join since the start.
            _ = _pendingHydrations.RemoveAll(static task => task.IsCompleted);
            if (!hydration.IsCompleted)
            {
                _pendingHydrations.Add(hydration);
            }
        }
    }

    /// <summary>Waits for all in-flight codex hydration tasks (for deterministic tests).</summary>
    internal async Task WaitForPendingHydrationsAsync()
    {
        Task[] snapshot;
        lock (_pendingHydrations)
        {
            if (_pendingHydrations.Count == 0)
            {
                return;
            }

            snapshot = [.. _pendingHydrations];
            _pendingHydrations.Clear();
        }

        await Task.WhenAll(snapshot).ConfigureAwait(false);
    }

    /// <summary>
    /// Repeats every load that failed, awaited so the last flush of a shutdown still adds this visit.
    /// </summary>
    public async Task RetryLoadsAsync(CancellationToken ct)
    {
        List<PlayerState> unread = [];
        lock (gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in players.Everyone)
            {
                if (!kvp.Value.Codex.IsHydrated && !_loading.Contains(kvp.Value))
                {
                    unread.Add(kvp.Value);
                }
            }
        }

        foreach (PlayerState player in unread)
        {
            ct.ThrowIfCancellationRequested();

            // A store that does not answer is asked once per flush, not once per player.
            if (!await this.HydratePlayerAsync(player, ct).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private async Task<bool> HydratePlayerAsync(PlayerState player, CancellationToken ct = default)
    {
        lock (gate)
        {
            _ = _loading.Add(player);
        }

        try
        {
            int version = cache.Unsaved.Version(player.SourceCharacter.Id);
            CharacterCodexRecord? loaded = null;
            if (cache.TryGet(player.SourceCharacter.Id, out CharacterCodexRecord? cached))
            {
                loaded = cached;
            }
            else if (store is not null)
            {
                loaded = await store.LoadAsync(player.SourceCharacter.Id, ct).ConfigureAwait(false);
                if (loaded is not null)
                {
                    cache.StoreSaved(loaded);
                }
            }

            WorldCodexOutcome syncSnapshot;

            lock (gate)
            {
                if (!players.TryGetByConnection(player.Session.ConnectionId, out PlayerState? current) ||
                    !ReferenceEquals(current, player))
                {
                    return true;
                }

                if (player.Codex.IsHydrated || !cache.Unsaved.TryTake(player.SourceCharacter.Id, version, out CharacterCodexRecord? earlier))
                {
                    return true;
                }

                this.JoinLocked(player, loaded, earlier);
                syncSnapshot = sender.BuildSnapshotLocked(player);
            }

            sender.Send(player.Session.ConnectionId, in syncSnapshot);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogWarning(ex, "Failed to hydrate codex for character {CharacterId}", player.SourceCharacter.Id);
            return false;
        }
        finally
        {
            lock (gate)
            {
                _ = _loading.Remove(player);
            }
        }

        return true;
    }

    // Puts the read codex under what this visit found, and announces what is new in it.
    private void JoinLocked(PlayerState player, CharacterCodexRecord? loaded, CharacterCodexRecord? earlier)
    {
        if (loaded is null)
        {
            if (earlier is not null)
            {
                CodexBinaryCodec.Add(earlier, player.Codex);
                player.Codex.IsDirty = true;
            }

            player.Codex.IsHydrated = true;
            discoveries.ReportEntryDiscoveriesLocked(player, 0U, null);
            return;
        }

        // What was found and killed while the codex was being read is added to it.
        CharacterCodexRecord visit = CodexBinaryCodec.Serialize(player.SourceCharacter.Id, player.Codex);
        bool hadDirty = player.Codex.IsDirty;
        CodexBinaryCodec.DeserializeInto(loaded, player.Codex);
        if (earlier is not null)
        {
            CodexBinaryCodec.Add(earlier, player.Codex);
        }

        CodexBinaryCodec.Add(visit, player.Codex);
        discoveries.SeedInventoryItemsLocked(player);
        player.Codex.IsDirty = hadDirty || earlier is not null || player.Codex.DiscoveredBiomeMask != loaded.DiscoveredBiomeMask;
        discoveries.ReportEntryDiscoveriesLocked(player, loaded.DiscoveredBiomeMask, loaded);
    }
}
