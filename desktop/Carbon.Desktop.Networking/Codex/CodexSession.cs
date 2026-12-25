// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Codex;

/// <summary>
/// Client-side S2C Codex state receiver (ADR-079): merges incoming server-pushed
/// <see cref="CodexStatusSync"/> and <see cref="CodexProgressSync"/> updates.
/// </summary>
internal sealed class CodexSession : SessionFeature, ICodexSession
{
    private readonly Lock _gate = new();

    private uint _biomeMask;
    private readonly Dictionary<ushort, uint> _killsByArchetype = new();
    private readonly HashSet<ushort> _discoveredItems = new();
    private readonly Dictionary<ushort, ushort[]> _dropsByArchetype = new();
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
            Volatile.Write(ref _currentView, CodexView.Empty);
        }
    }

    /// <summary>Applies an incoming <see cref="CodexStatusSync"/> packet (network thread).</summary>
    public void OnStatus(CodexStatusSync pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);

        lock (_gate)
        {
            _biomeMask = pkt.DiscoveredBiomeMask;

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

    /// <summary>Applies a live <see cref="CodexProgressSync"/> update (network thread).</summary>
    public void OnProgress(CodexProgressSync pkt)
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
            dropsCopy);
        Volatile.Write(ref _currentView, next);
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<CodexStatusSync>(this.OnStatus));
        subscriptions.Add(tcp.On<CodexProgressSync>(this.OnProgress));
    }

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Reset();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Reset();
}
