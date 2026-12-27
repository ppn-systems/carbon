// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Achievements;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Achievements;

/// <summary>
/// Client side of achievements and titles (ADR-108): sends intents and keeps what the server pushed. Packets arrive on
/// the network thread; the HUD reads an immutable view.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="catalog">The synced achievements.</param>
internal sealed class AchievementSession(PacketOutbox outbox, SyncedAchievementCatalog catalog) : SessionFeature, IAchievementSession
{
    private const int MaxQueuedBanners = 8;

    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly SyncedAchievementCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly Lock _gate = new();
    private readonly Dictionary<string, string> _titles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _earned = new();
    private AchievementView _view = AchievementView.Empty;

    /// <summary>Gets the latest progress.</summary>
    public AchievementView View => Volatile.Read(ref _view);

    /// <summary>Gets the title id a player shows, or empty.</summary>
    public AchievementCatalog Catalog => _catalog.Current;

    /// <inheritdoc/>
    public string GetTitle(string playerName)
    {
        if (string.IsNullOrEmpty(playerName))
        {
            return string.Empty;
        }

        lock (_gate)
        {
            return _titles.TryGetValue(playerName, out string? title) ? title : string.Empty;
        }
    }

    /// <inheritdoc/>
    public void RefreshAchievements() => this.Send(AchievementAction.Refresh, string.Empty);

    /// <inheritdoc/>
    public void SelectTitle(string titleId) => this.Send(AchievementAction.SelectTitle, titleId ?? string.Empty);

    /// <inheritdoc/>
    public bool TryTakeEarnedAchievement(out string achievementId)
    {
        lock (_gate)
        {
            bool any = _earned.TryDequeue(out string? id);
            achievementId = id ?? string.Empty;
            return any;
        }
    }

    /// <summary>Takes a pushed status (network thread).</summary>
    public void OnStatus(AchievementsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Result == AchievementResult.NotReady)
        {
            return;
        }

        uint[] counters = pkt.Counters is { } values ? [.. values] : [];
        Volatile.Write(ref _view, new AchievementView(counters, (pkt.EarnedIds ?? []).ToFrozenSet(StringComparer.Ordinal), pkt.TitleId ?? string.Empty));
    }

    /// <summary>Takes pushed titles (network thread).</summary>
    public void OnTitles(PlayerTitlesChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.Names ?? [];
        string[] titles = pkt.TitleIds ?? [];
        lock (_gate)
        {
            if (pkt.Replace)
            {
                _titles.Clear();
            }

            for (int i = 0; i < names.Length; i++)
            {
                string title = i < titles.Length ? titles[i] ?? string.Empty : string.Empty;
                if (title.Length == 0)
                {
                    _ = _titles.Remove(names[i] ?? string.Empty);
                }
                else if (!string.IsNullOrEmpty(names[i]))
                {
                    _titles[names[i]] = title;
                }
            }
        }
    }

    /// <summary>Queues a banner for an earned notice (network thread).</summary>
    public void OnNotice(SystemNoticeEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Kind != SystemNoticeKind.AchievementEarned || pkt.Args is not { Length: > 0 } args)
        {
            return;
        }

        lock (_gate)
        {
            if (_earned.Count < MaxQueuedBanners)
            {
                _earned.Enqueue(args[0]);
            }
        }
    }

    /// <summary>Forgets the character (leaving the world).</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _titles.Clear();
            _earned.Clear();
            Volatile.Write(ref _view, AchievementView.Empty);
        }
    }

    private void Send(AchievementAction action, string titleId)
    {
        if (_outbox.Ready is { IsConnected: true } session)
        {
            _ = SendAsync(session, action, titleId);
        }
    }

    private static async Task SendAsync(TcpSession session, AchievementAction action, string titleId)
    {
        try
        {
            using PacketScope<AchievementCommand> lease = PacketFactory<AchievementCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.TitleId = titleId;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is reported by the session's own health check.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<SystemNoticeEvent>(this.OnNotice));
        subscriptions.Add(tcp.On<AchievementsChangedEvent>(this.OnStatus));
        subscriptions.Add(tcp.On<PlayerTitlesChangedEvent>(this.OnTitles));
    }
}
