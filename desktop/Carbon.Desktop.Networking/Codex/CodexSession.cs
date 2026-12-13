// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Codex;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Codex;

/// <summary>
/// Client-side Codex &amp; Cosmetic Wardrobe session (ADR-079): sends <see cref="CodexAction"/> requests
/// and merges incoming <see cref="CodexStatusSync"/> and <see cref="CodexProgressSync"/> updates.
/// </summary>
public sealed class CodexSession : ICodexSession
{
    private readonly Func<TcpSession?> _tcp;
    private readonly SyncedMonsterCatalog _monsters;
    private readonly Action<ushort>? _onTitleUnlocked;
    private readonly Lock _gate = new();

    private uint _biomeMask;
    private ulong _titleMask;
    private ushort _cosmeticHeadId;
    private ushort _cosmeticChestId;
    private ushort _cosmeticLegsId;
    private ushort _cosmeticFeetId;
    private ushort _equippedTitleId;
    private readonly Dictionary<ushort, uint> _killsByArchetype = new();
    private readonly HashSet<ushort> _discoveredItems = new();
    private readonly Dictionary<ushort, ushort[]> _dropsByArchetype = new();
    private CodexView _currentView = CodexView.Empty;

    /// <summary>Initializes a new instance of the <see cref="CodexSession"/> class.</summary>
    public CodexSession(
        Func<TcpSession?> tcp,
        SyncedMonsterCatalog monsters,
        Action<ushort>? onTitleUnlocked = null)
    {
        _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
        _monsters = monsters ?? throw new ArgumentNullException(nameof(monsters));
        _onTitleUnlocked = onTitleUnlocked;
    }

    /// <summary>Gets the latest immutable Codex &amp; Cosmetic Wardrobe snapshot.</summary>
    public CodexView CurrentView => Volatile.Read(ref _currentView);

    /// <inheritdoc/>
    public bool TryQuery() => this.SendAction(CodexActionKind.Query, 0, 0);

    /// <inheritdoc/>
    public bool TryEquipCosmetic(byte slotIndex, ushort targetItemId) =>
        this.SendAction(CodexActionKind.EquipCosmetic, slotIndex, targetItemId);

    /// <inheritdoc/>
    public bool TryEquipTitle(ushort titleId) =>
        this.SendAction(CodexActionKind.EquipTitle, 0, titleId);

    /// <summary>Applies an incoming <see cref="CodexStatusSync"/> packet (network thread).</summary>
    public void OnStatus(CodexStatusSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Status != OpStatus.Ok && pkt.MonsterArchetypeIds.Length == 0 && pkt.DiscoveredBiomeMask == 0U)
        {
            return;
        }

        lock (_gate)
        {
            _biomeMask = pkt.DiscoveredBiomeMask;
            _titleMask = pkt.UnlockedTitleMask;
            _cosmeticHeadId = pkt.CosmeticHeadId;
            _cosmeticChestId = pkt.CosmeticChestId;
            _cosmeticLegsId = pkt.CosmeticLegsId;
            _cosmeticFeetId = pkt.CosmeticFeetId;
            _equippedTitleId = pkt.EquippedTitleId;

            _killsByArchetype.Clear();
            int killLen = Math.Min(pkt.MonsterArchetypeIds.Length, pkt.MonsterKillCounts.Length);
            for (int i = 0; i < killLen; i++)
            {
                if (pkt.MonsterArchetypeIds[i] != 0 && pkt.MonsterKillCounts[i] > 0U)
                {
                    _killsByArchetype[pkt.MonsterArchetypeIds[i]] = pkt.MonsterKillCounts[i];
                }
            }

            _discoveredItems.Clear();
            for (int i = 0; i < pkt.DiscoveredItemIds.Length; i++)
            {
                if (pkt.DiscoveredItemIds[i] != 0)
                {
                    _ = _discoveredItems.Add(pkt.DiscoveredItemIds[i]);
                }
            }

            _dropsByArchetype.Clear();
            int dropLen = Math.Min(pkt.DropOwnerArchetypeIds.Length, pkt.DropItemIds.Length);
            if (dropLen > 0)
            {
                Dictionary<ushort, List<ushort>> grouped = new();
                for (int i = 0; i < dropLen; i++)
                {
                    ushort owner = pkt.DropOwnerArchetypeIds[i];
                    ushort item = pkt.DropItemIds[i];
                    if (owner == 0 || item == 0)
                    {
                        continue;
                    }

                    if (!grouped.TryGetValue(owner, out List<ushort>? list))
                    {
                        list = [];
                        grouped[owner] = list;
                    }

                    list.Add(item);
                }

                foreach (KeyValuePair<ushort, List<ushort>> kvp in grouped)
                {
                    _dropsByArchetype[kvp.Key] = [.. kvp.Value];
                }
            }

            this.PublishViewLocked();
        }
    }

    /// <summary>Applies a scalar-only <see cref="CodexProgressSync"/> live update (network thread).</summary>
    public void OnProgress(CodexProgressSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        bool queryDrops = false;

        lock (_gate)
        {
            _titleMask = pkt.UnlockedTitleMask;
            switch (pkt.Kind)
            {
                case CodexProgressKind.MonsterKill:
                    if (pkt.TargetId != 0)
                    {
                        _killsByArchetype[pkt.TargetId] = pkt.NewCount;
                        if (pkt.NewCount == 10U || (pkt.NewCount == 1U && this.IsBossArchetype(pkt.TargetId)))
                        {
                            queryDrops = true;
                        }
                    }

                    break;

                case CodexProgressKind.BiomeDiscovered:
                    if (pkt.TargetId < 32)
                    {
                        _biomeMask |= 1u << pkt.TargetId;
                    }

                    break;

                case CodexProgressKind.ItemDiscovered:
                    if (pkt.TargetId != 0)
                    {
                        _ = _discoveredItems.Add(pkt.TargetId);
                    }

                    break;

                case CodexProgressKind.None:
                default:
                    break;
            }

            this.PublishViewLocked();
        }

        if (pkt.NewlyUnlockedTitleId != 0)
        {
            _onTitleUnlocked?.Invoke(pkt.NewlyUnlockedTitleId);
        }

        if (queryDrops)
        {
            _ = this.TryQuery();
        }
    }

    private bool IsBossArchetype(ushort archetypeId)
    {
        ReadOnlySpan<MonsterDefinition> defs = _monsters.Current.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            if (defs[i].ArchetypeId == archetypeId && defs[i].IsBoss)
            {
                return true;
            }
        }

        return false;
    }

    private void PublishViewLocked()
    {
        Dictionary<ushort, uint> killsCopy = [];
        foreach (KeyValuePair<ushort, uint> kvp in _killsByArchetype)
        {
            killsCopy[kvp.Key] = kvp.Value;
        }

        HashSet<ushort> itemsCopy = [.. _discoveredItems];
        Dictionary<ushort, ushort[]> dropsCopy = [];
        foreach (KeyValuePair<ushort, ushort[]> kvp in _dropsByArchetype)
        {
            dropsCopy[kvp.Key] = kvp.Value;
        }

        CodexView next = new(
            _biomeMask,
            _titleMask,
            _cosmeticHeadId,
            _cosmeticChestId,
            _cosmeticLegsId,
            _cosmeticFeetId,
            _equippedTitleId,
            killsCopy,
            itemsCopy,
            dropsCopy);
        Volatile.Write(ref _currentView, next);
    }

    private bool SendAction(CodexActionKind action, byte slotIndex, ushort targetId)
    {
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendActionAsync(session, action, slotIndex, targetId);
        return true;
    }

    private static async Task SendActionAsync(TcpSession session, CodexActionKind action, byte slotIndex, ushort targetId)
    {
        try
        {
            using PacketScope<CodexAction> lease = PacketFactory<CodexAction>.Acquire();
            CodexAction pkt = lease.Value;
            pkt.Action = action;
            pkt.SlotIndex = slotIndex;
            pkt.TargetId = targetId;
            await session.SendAsync(pkt, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _ = ex;
        }
    }
}
