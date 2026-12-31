// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Networking.Core;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Activities;

/// <summary>
/// Client-side S2C Codex state receiver (ADR-079): merges incoming server-pushed
/// <see cref="CodexChangedEvent"/> and <see cref="CodexProgressedEvent"/> updates.
/// </summary>
internal sealed class CodexSession : SessionFeature, ICodexSession
{
    private readonly Lock _gate = new();

    private uint _biomeMask;
    private readonly Dictionary<ushort, uint> _killsByArchetype = new();
    private readonly HashSet<ushort> _discoveredItems = new();
    private readonly Dictionary<ushort, ushort[]> _dropsByArchetype = new();
    private readonly Dictionary<ushort, uint> _fishRecords = new();
    private CodexView _currentView = CodexView.Empty;

    /// <summary>Gets the latest immutable Codex snapshot.</summary>
    public CodexView View => Volatile.Read(ref _currentView);

    /// <summary>Forgets the character: the server sends another one's codex on entry.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _biomeMask = 0U;
            _killsByArchetype.Clear();
            _discoveredItems.Clear();
            _dropsByArchetype.Clear();
            _fishRecords.Clear();
            Volatile.Write(ref _currentView, CodexView.Empty);
        }
    }

    /// <summary>Applies an incoming <see cref="CodexChangedEvent"/> packet (network thread).</summary>
    public void OnStatus(CodexChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        lock (_gate)
        {
            _biomeMask = pkt.DiscoveredBiomeMask;

            _killsByArchetype.Clear();
            foreach (CodexKillWire kill in pkt.Kills)
            {
                if (kill.ArchetypeId != 0 && kill.Kills > 0U)
                {
                    _killsByArchetype[kill.ArchetypeId] = kill.Kills;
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

            _fishRecords.Clear();
            foreach (CodexFishWire record in pkt.FishRecords)
            {
                _fishRecords[record.ItemId] = record.Grams;
            }

            _dropsByArchetype.Clear();
            if (pkt.Drops.Length > 0)
            {
                Dictionary<ushort, List<ushort>> grouped = new();
                foreach (CodexDropWire drop in pkt.Drops)
                {
                    if (drop.ArchetypeId == 0 || drop.ItemId == 0)
                    {
                        continue;
                    }

                    if (!grouped.TryGetValue(drop.ArchetypeId, out List<ushort>? list))
                    {
                        list = [];
                        grouped[drop.ArchetypeId] = list;
                    }

                    list.Add(drop.ItemId);
                }

                foreach (KeyValuePair<ushort, List<ushort>> kvp in grouped)
                {
                    _dropsByArchetype[kvp.Key] = [.. kvp.Value];
                }
            }

            this.PublishViewLocked();
        }
    }

    /// <summary>Applies a live <see cref="CodexProgressedEvent"/> update (network thread).</summary>
    public void OnProgress(CodexProgressedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        lock (_gate)
        {
            switch (pkt.Kind)
            {
                case CodexProgressKind.MonsterKill:
                    if (pkt.TargetId != 0)
                    {
                        _killsByArchetype[pkt.TargetId] = pkt.NewCount;
                        if (pkt.UnlockedDropItemIds is { Length: > 0 } drops)
                        {
                            _dropsByArchetype[pkt.TargetId] = [.. drops];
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

                case CodexProgressKind.FishRecord:
                    _fishRecords[pkt.TargetId] = pkt.NewCount;
                    break;

                case CodexProgressKind.None:
                default:
                    break;
            }

            this.PublishViewLocked();
        }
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
            killsCopy,
            itemsCopy,
            dropsCopy,
            new Dictionary<ushort, uint>(_fishRecords));
        Volatile.Write(ref _currentView, next);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<CodexChangedEvent>(this.OnStatus));
        subscriptions.Add(tcp.On<CodexProgressedEvent>(this.OnProgress));
    }
}
