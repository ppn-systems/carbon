// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Persistence;
using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Social;

namespace Carbon.Application.Chat;

/// <summary>
/// Server chat (ADR-058). Keeps the roster of online players (fed by <see cref="IPlayerPresenceObserver"/>), cleans,
/// rate-limits and masks each line, and routes it: World to every player online, Whisper to one player by name, Nearby
/// to the players the world tick finds within <see cref="ChatRules.NearbyRadius"/> (<see cref="INearbyPlayerQuery"/>),
/// Guild to the sender's online guild members (<see cref="GuildChannel"/>, ADR-060). Block lists filter every recipient list. It also serves <see cref="ISystemNoticeService"/>, the
/// system-line API of other features. Runs on network threads and never takes the world lock; the roster is concurrent
/// and each member's state is locked on its own gate.
/// </summary>
public sealed class ChatService : IChatService, ISystemNoticeService, IPlayerPresenceObserver, IChatBlockList, IOnlinePlayerRoster, IChatModerationService, IChatEvidence
{
    private const int MaxPendingOffers = 4096;

    /// <summary>How long the lines of a player who left stay in memory.</summary>
    private static readonly TimeSpan s_departedRetention = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan s_departedSweep = TimeSpan.FromMinutes(1);

    private readonly ChatRules _rules;
    private readonly ChatProfanityMask _mask;
    private readonly IChatOutboundSink _sink;
    private readonly INearbyPlayerQuery _nearby;
    private readonly IChatModerationStore? _store;
    private readonly IDiamondFeeCollector? _fees;
    private readonly Func<ulong> _currentTick;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<ulong, ChatMember> _byConnection = new();
    private readonly ConcurrentDictionary<string, ChatMember> _byName = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<uint, PendingOffer> _offers = new();
    private readonly ConcurrentDictionary<string, DepartedMember> _departed = new(StringComparer.OrdinalIgnoreCase);
    private long _nextSweepTicks;
    private int _nextOfferId;

    /// <summary>Initializes a new instance of the <see cref="ChatService"/> class.</summary>
    /// <param name="rules">Chat rules.</param>
    /// <param name="sink">Outbound chat sink.</param>
    /// <param name="nearby">Nearby player lookup (the world).</param>
    /// <param name="store">Saved block lists and mutes, or <see langword="null"/> to keep them in memory only.</param>
    /// <param name="currentTick">Current world tick, stamped on every line.</param>
    /// <param name="time">Clock (tests pass a fake).</param>
    /// <param name="logger">Store failures.</param>
    /// <param name="fees">Charges the World line's diamond fee (the world); <see langword="null"/> makes World free.</param>
    public ChatService(
        ChatRules rules,
        IChatOutboundSink sink,
        INearbyPlayerQuery nearby,
        IChatModerationStore? store,
        Func<ulong> currentTick,
        TimeProvider? time = null,
        ILogger? logger = null,
        IDiamondFeeCollector? fees = null)
    {
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _nearby = nearby ?? throw new ArgumentNullException(nameof(nearby));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _store = store;
        _fees = fees;
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger.Instance;
        _mask = new ChatProfanityMask(rules.MaskedWords);
    }

    /// <summary>Gets the diamonds one World line costs (0 when there is no fee collector).</summary>
    public int WorldFee => _fees is null ? 0 : _rules.WorldFeeDiamonds;

    /// <summary>Gets or sets the Guild channel's recipients (guilds, ADR-060); without one a Guild line answers <see cref="SystemNoticeKind.GuildUnavailable"/>.</summary>
    public IGuildChannel? GuildChannel { get; set; }

    /// <summary>Gets or sets the Party channel's recipients (ADR-101); without one a Party line is refused.</summary>
    public IPartyService? Parties { get; set; }

    /// <summary>Gets or sets how a connection's account is found, for the reports kept after the player leaves.</summary>
    public Func<ulong, Guid>? AccountOfConnection { get; set; }

    /// <summary>Gets the number of players who left and whose lines are still kept.</summary>
    internal int DepartedCount => _departed.Count;

    /// <summary>Gets the number of players in the chat roster.</summary>
    internal int OnlineCount => _byConnection.Count;

    /// <inheritdoc/>
    public void CollectOnlinePlayers(List<OnlinePlayerEntry> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (KeyValuePair<ulong, ChatMember> kvp in _byConnection)
        {
            ChatMember member = kvp.Value;
            output.Add(new OnlinePlayerEntry(member.ConnectionId, member.CharacterId, member.Name));
        }
    }

    /// <inheritdoc/>
    public bool TryFindOnlinePlayer(string name, out OnlinePlayerEntry player)
    {
        string cleaned = ShortName(name);
        if (cleaned.Length > 0 && _byName.TryGetValue(cleaned, out ChatMember? member))
        {
            player = new OnlinePlayerEntry(member.ConnectionId, member.CharacterId, member.Name);
            return true;
        }

        player = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetReportSubject(string name, Guid reporterCharacterId, out ReportSubject subject)
    {
        this.SweepDeparted(force: true);
        string cleaned = ShortName(name);
        if (cleaned.Length > 0 && _byName.TryGetValue(cleaned, out ChatMember? member))
        {
            lock (member.Gate)
            {
                subject = new ReportSubject(
                    member.ConnectionId, member.CharacterId, member.AccountId, member.Name, member.Lines.CollectFor(reporterCharacterId));
            }

            return true;
        }

        if (cleaned.Length > 0 && _departed.TryGetValue(cleaned, out DepartedMember? gone))
        {
            ChatMember left = gone.Member;
            lock (left.Gate)
            {
                subject = new ReportSubject(0UL, left.CharacterId, left.AccountId, left.Name, left.Lines.CollectFor(reporterCharacterId));
            }

            return true;
        }

        subject = default;
        return false;
    }

    /// <inheritdoc/>
    public bool TryGetCharacterName(ulong connectionId, out string characterName)
    {
        if (_byConnection.TryGetValue(connectionId, out ChatMember? member))
        {
            characterName = member.Name;
            return true;
        }

        characterName = string.Empty;
        return false;
    }

    /// <inheritdoc/>
    public async Task<bool> MutePlayerAsync(string characterName, TimeSpan duration, CancellationToken ct = default)
    {
        string cleaned = ShortName(characterName);
        if (cleaned.Length == 0 || !_byName.TryGetValue(cleaned, out ChatMember? member))
        {
            return false;
        }

        DateTimeOffset until = _time.GetUtcNow() + (duration <= TimeSpan.Zero ? TimeSpan.FromMinutes(10) : duration);
        lock (member.Gate)
        {
            member.Rate.Restore(until, member.Rate.MuteLevel);
        }

        await this.SaveModerationAsync(member).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> UnmutePlayerAsync(string characterName, CancellationToken ct = default)
    {
        string cleaned = ShortName(characterName);
        if (cleaned.Length == 0 || !_byName.TryGetValue(cleaned, out ChatMember? member))
        {
            return false;
        }

        lock (member.Gate)
        {
            member.Rate.Restore(DateTimeOffset.MinValue, 0);
        }

        await this.SaveModerationAsync(member).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public void BroadcastAnnouncement(string senderName, string message)
    {
        string cleanSender = ShortName(senderName);
        if (cleanSender.Length == 0)
        {
            cleanSender = "SERVER";
        }

        string cleanText = (message ?? string.Empty).Trim();
        if (cleanText.Length == 0)
        {
            return;
        }

        if (cleanText.Length > ChatLimits.MaxTextLength)
        {
            cleanText = cleanText[..ChatLimits.MaxTextLength];
        }

        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(16, _byConnection.Count + 4));
        int count = 0;
        try
        {
            foreach (KeyValuePair<ulong, ChatMember> kv in _byConnection)
            {
                if (count == recipients.Length)
                {
                    ulong[] grown = ArrayPool<ulong>.Shared.Rent(recipients.Length * 2);
                    recipients.AsSpan(0, count).CopyTo(grown);
                    ArrayPool<ulong>.Shared.Return(recipients);
                    recipients = grown;
                }

                recipients[count++] = kv.Key;
            }

            if (count > 0)
            {
                _sink.SendChatMessage(recipients.AsSpan(0, count), ChatChannel.World, 0UL, $"[{cleanSender}]", cleanText, _currentTick(), isOutgoing: false);
            }
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }

    /// <inheritdoc/>
    public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
    {
        ArgumentException.ThrowIfNullOrEmpty(characterName);
        if (_byConnection.TryGetValue(connectionId, out ChatMember? existing) && existing.CharacterId == characterId)
        {
            existing.NetworkId = networkId;
            return;
        }

        this.OnPlayerLeft(connectionId);
        this.SweepDeparted(force: true);
        ChatMember member = new(connectionId, characterId, characterName, networkId)
        {
            AccountId = this.AccountOfConnection?.Invoke(connectionId) ?? Guid.Empty,
        };
        if (_departed.TryRemove(characterName, out DepartedMember? gone) && gone.Member.CharacterId == characterId)
        {
            member.Lines = gone.Member.Lines; // back within ten minutes: the lines were never dropped
        }

        _byConnection[connectionId] = member;
        _byName[characterName] = member;
        _sink.SendChatSettings(connectionId, (ushort)this.WorldFee);
        _ = this.LoadModerationAsync(member);
    }

    /// <inheritdoc/>
    public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
    {
        // Chat roster does not display character levels.
    }

    /// <inheritdoc/>
    public void OnPlayerLeft(ulong connectionId)
    {
        if (_byConnection.TryRemove(connectionId, out ChatMember? member))
        {
            _ = _byName.TryRemove(new KeyValuePair<string, ChatMember>(member.Name, member));
            _departed[member.Name] = new DepartedMember(member, _time.GetUtcNow());
        }

        this.SweepDeparted(force: true);
    }

    /// <inheritdoc/>
    public async ValueTask SubmitAsync(ulong connectionId, ChatChannel channel, string? targetName, string? text)
    {
        if (!_byConnection.TryGetValue(connectionId, out ChatMember? sender))
        {
            return;
        }

        if (channel is not (ChatChannel.World or ChatChannel.Nearby or ChatChannel.Whisper or ChatChannel.Guild or ChatChannel.Party) ||
            !ChatTextSanitizer.TryClean(text, _rules.MaxTextLength, out string clean))
        {
            this.NotifyMember(sender, SystemNoticeKind.MessageRejected);
            return;
        }

        List<ulong>? guildRecipients = null;
        if (channel == ChatChannel.Guild)
        {
            // ADR-060: the Guild channel reaches the sender's online guild members; a player in no guild is told so.
            guildRecipients = new List<ulong>(16);
            if (this.GuildChannel?.TryCollectGuildRecipients(sender.ConnectionId, guildRecipients) != true)
            {
                this.NotifyMember(sender, SystemNoticeKind.GuildUnavailable);
                return;
            }
        }

        if (channel == ChatChannel.Party)
        {
            guildRecipients = new List<ulong>(8);
            if (this.Parties?.TryCollectPartyRecipients(sender.ConnectionId, guildRecipients) != true)
            {
                this.NotifyMember(sender, SystemNoticeKind.PartyRefused, string.Empty);
                return;
            }
        }

        ChatMember? target = null;
        if (channel == ChatChannel.Whisper)
        {
            if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name) ||
                !_byName.TryGetValue(name, out target))
            {
                this.NotifyMember(sender, SystemNoticeKind.PlayerNotFound, ShortName(targetName));
                return;
            }

            if (target == sender)
            {
                this.NotifyMember(sender, SystemNoticeKind.MessageRejected);
                return;
            }
        }

        if (!this.TryPassRateLimit(sender, channel))
        {
            return;
        }

        this.SweepDeparted(force: false);
        string line = _mask.Apply(clean);
        ulong tick = _currentTick();
        if (channel == ChatChannel.World)
        {
            // ADR-058 D11: the fee is charged last, after every check that can refuse the line, and only then is it sent.
            int fee = this.WorldFee;
            if (fee > 0 && !await _fees!.TryChargeDiamondsAsync(sender.ConnectionId, fee).ConfigureAwait(false))
            {
                this.NotifyMember(sender, SystemNoticeKind.InsufficientDiamonds, fee.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }

            this.Keep(sender, channel, clean, Guid.Empty);
            this.SendToAll(sender, line, tick);
        }
        else if (channel == ChatChannel.Whisper)
        {
            bool delivered = !target!.IsBlocking(sender.Name);
            this.Keep(sender, channel, clean, delivered ? target.CharacterId : Guid.Empty);
            if (delivered)
            {
                _sink.SendChatMessage([target.ConnectionId], ChatChannel.Whisper, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
            }

            _sink.SendChatMessage([sender.ConnectionId], ChatChannel.Whisper, target.NetworkId, target.Name, line, tick, isOutgoing: true);
        }
        else if (channel is ChatChannel.Guild or ChatChannel.Party)
        {
            this.Keep(sender, channel, clean, Guid.Empty);
            this.SendToGroup(channel, sender, guildRecipients!, line, tick);
        }
        else
        {
            await this.SendNearbyAsync(sender, clean, line, tick).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public bool IsBlocking(ulong connectionId, string name) =>
        _byConnection.TryGetValue(connectionId, out ChatMember? member) && member.IsBlocking(name);

    /// <inheritdoc/>
    public ValueTask SetBlockedAsync(ulong connectionId, string? targetName, bool block)
    {
        if (!_byConnection.TryGetValue(connectionId, out ChatMember? member))
        {
            return ValueTask.CompletedTask;
        }

        if (!ChatTextSanitizer.TryCleanName(targetName, ChatLimits.MaxNameLength, out string name))
        {
            this.NotifyMember(member, SystemNoticeKind.PlayerNotFound, ShortName(targetName));
            return ValueTask.CompletedTask;
        }

        if (string.Equals(name, member.Name, StringComparison.OrdinalIgnoreCase))
        {
            this.NotifyMember(member, SystemNoticeKind.MessageRejected);
            return ValueTask.CompletedTask;
        }

        bool changed;
        lock (member.Gate)
        {
            if (block)
            {
                // Only players who exist can be blocked: an online name, or one already on the list.
                if (!_byName.TryGetValue(name, out ChatMember? online))
                {
                    changed = false;
                }
                else
                {
                    name = online.Name;
                    changed = member.Blocked.Add(name);
                }
            }
            else
            {
                changed = member.Blocked.Remove(name);
            }
        }

        if (block && !changed && !member.IsBlocking(name))
        {
            this.NotifyMember(member, SystemNoticeKind.PlayerNotFound, name);
            return ValueTask.CompletedTask;
        }

        this.NotifyMember(member, block ? SystemNoticeKind.Blocked : SystemNoticeKind.Unblocked, name);
        if (!changed)
        {
            return ValueTask.CompletedTask;
        }

        this.SendBlockedSnapshot(member);
        return new ValueTask(this.SaveModerationAsync(member));
    }

    /// <inheritdoc/>
    public void Answer(ulong connectionId, uint noticeId, bool accept)
    {
        if (_offers.TryGetValue(noticeId, out PendingOffer? offer) && offer.ConnectionId == connectionId &&
            _offers.TryRemove(noticeId, out _) && _time.GetUtcNow() <= offer.ExpiresAt)
        {
            try
            {
                offer.OnAnswer(accept);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                LogOfferFailure(_logger, offer.Kind, ex);
            }

            return;
        }

        this.Notify(connectionId, SystemNoticeKind.OfferExpired);
    }

    /// <inheritdoc/>
    public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        if (_byConnection.TryGetValue(connectionId, out ChatMember? member))
        {
            this.NotifyMember(member, kind, args);
        }
    }

    /// <inheritdoc/>
    public void Announce(string text)
    {
        if (!ChatTextSanitizer.TryClean(text, ChatLimits.MaxNoticeArgLength, out string clean))
        {
            return;
        }

        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(1, _byConnection.Count));
        try
        {
            int count = 0;
            foreach (KeyValuePair<ulong, ChatMember> kvp in _byConnection)
            {
                if (count == recipients.Length)
                {
                    break;
                }

                recipients[count++] = kvp.Key;
            }

            if (count > 0)
            {
                _sink.SendSystemNotice(recipients.AsSpan(0, count), SystemNoticeKind.Announcement, [clean], 0U, _currentTick());
            }
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }

    /// <inheritdoc/>
    public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
    {
        ArgumentNullException.ThrowIfNull(onAnswer);
        if (!_byConnection.TryGetValue(connectionId, out ChatMember? member))
        {
            return 0U;
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (_offers.Count >= MaxPendingOffers)
        {
            this.PruneExpiredOffers(now);
        }

        uint id;
        do
        {
            id = unchecked((uint)Interlocked.Increment(ref _nextOfferId));
        }
        while (id == 0U || !_offers.TryAdd(id, new PendingOffer(connectionId, kind, now + lifetime, onAnswer)));

        _sink.SendSystemNotice([member.ConnectionId], kind, ClampArgs(args), id, _currentTick());
        return id;
    }

    private bool TryPassRateLimit(ChatMember sender, ChatChannel channel)
    {
        DateTimeOffset now = _time.GetUtcNow();
        ChatRateDecision decision;
        bool muteStarted;
        TimeSpan left;
        lock (sender.Gate)
        {
            decision = sender.Rate.Check(channel, now, _rules, out muteStarted);
            left = sender.Rate.MutedUntil - now;
        }

        if (muteStarted)
        {
            _ = this.SaveModerationAsync(sender);
        }

        if (decision == ChatRateDecision.Allowed)
        {
            return true;
        }

        if (decision == ChatRateDecision.Muted)
        {
            int seconds = (int)Math.Ceiling(Math.Max(1d, left.TotalSeconds));
            this.NotifyMember(sender, SystemNoticeKind.Muted, seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            this.NotifyMember(sender, SystemNoticeKind.RateLimited);
        }

        return false;
    }

    private void SendToAll(ChatMember sender, string line, ulong tick)
    {
        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(1, _byConnection.Count));
        try
        {
            int count = 0;
            foreach (KeyValuePair<ulong, ChatMember> kvp in _byConnection)
            {
                if (count == recipients.Length)
                {
                    break;
                }

                if (kvp.Value == sender || !kvp.Value.IsBlocking(sender.Name))
                {
                    recipients[count++] = kvp.Key;
                }
            }

            _sink.SendChatMessage(recipients.AsSpan(0, count), ChatChannel.World, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }

    private void SendToGroup(ChatChannel channel, ChatMember sender, List<ulong> recipients, string line, ulong tick)
    {
        if (!recipients.Contains(sender.ConnectionId))
        {
            recipients.Add(sender.ConnectionId);
        }

        for (int i = recipients.Count - 1; i >= 0; i--)
        {
            if (recipients[i] != sender.ConnectionId &&
                (!_byConnection.TryGetValue(recipients[i], out ChatMember? recipient) || recipient.IsBlocking(sender.Name)))
            {
                recipients.RemoveAt(i);
            }
        }

        _sink.SendChatMessage(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(recipients), channel, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
    }

    private async ValueTask SendNearbyAsync(ChatMember sender, string typed, string line, ulong tick)
    {
        List<ulong> nearby = new(16);
        if (!await _nearby.CollectNearbyPlayersAsync(sender.ConnectionId, _rules.NearbyRadius, nearby).ConfigureAwait(false))
        {
            return;
        }

        if (!nearby.Contains(sender.ConnectionId))
        {
            nearby.Add(sender.ConnectionId);
        }

        for (int i = nearby.Count - 1; i >= 0; i--)
        {
            if (nearby[i] != sender.ConnectionId &&
                (!_byConnection.TryGetValue(nearby[i], out ChatMember? recipient) || recipient.IsBlocking(sender.Name)))
            {
                nearby.RemoveAt(i);
            }
        }

        this.Keep(sender, ChatChannel.Nearby, typed, Guid.Empty);
        _sink.SendChatMessage(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(nearby), ChatChannel.Nearby, sender.NetworkId, sender.Name, line, tick, isOutgoing: false);
    }

    private void Keep(ChatMember sender, ChatChannel channel, string text, Guid whisperTo)
    {
        ReportedChatLine line = new(_time.GetUtcNow(), channel, text);
        lock (sender.Gate)
        {
            sender.Lines.Add(in line, whisperTo);
        }
    }

    // Runs on network threads when players come, go, talk or are reported; never on the tick.
    private void SweepDeparted(bool force)
    {
        if (_departed.IsEmpty)
        {
            return;
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (!force && now.UtcTicks < Interlocked.Read(ref _nextSweepTicks))
        {
            return;
        }

        _ = Interlocked.Exchange(ref _nextSweepTicks, (now + s_departedSweep).UtcTicks);
        foreach (KeyValuePair<string, DepartedMember> kvp in _departed)
        {
            if (now - kvp.Value.LeftAtUtc >= s_departedRetention)
            {
                _ = _departed.TryRemove(kvp);
            }
        }
    }

    private void NotifyMember(ChatMember member, SystemNoticeKind kind, params string[] args) =>
        _sink.SendSystemNotice([member.ConnectionId], kind, ClampArgs(args), 0U, _currentTick());

    private void PruneExpiredOffers(DateTimeOffset now)
    {
        foreach (KeyValuePair<uint, PendingOffer> kvp in _offers)
        {
            if (kvp.Value.ExpiresAt < now)
            {
                _ = _offers.TryRemove(kvp.Key, out _);
            }
        }
    }

    private async Task LoadModerationAsync(ChatMember member)
    {
        if (_store is null)
        {
            member.IsModerationLoaded = true;
            if (_byConnection.TryGetValue(member.ConnectionId, out ChatMember? curNoStore) && curNoStore == member)
            {
                this.SendBlockedSnapshot(member);
            }

            return;
        }

        try
        {
            ChatModerationRecord? record = await _store.LoadAsync(member.CharacterId).ConfigureAwait(false);
            lock (member.Gate)
            {
                if (record is not null)
                {
                    for (int i = 0; i < record.BlockedNames.Count; i++)
                    {
                        _ = member.Blocked.Add(record.BlockedNames[i]);
                    }

                    if (record.MutedUntilUtc > member.Rate.MutedUntil)
                    {
                        member.Rate.Restore(record.MutedUntilUtc, Math.Max(record.MuteLevel, member.Rate.MuteLevel));
                    }
                }

                member.IsModerationLoaded = true;
            }

            if (_byConnection.TryGetValue(member.ConnectionId, out ChatMember? current) && current == member)
            {
                this.SendBlockedSnapshot(member);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.StoreFailed(ex, "Chat moderation", member.CharacterId);
        }
    }

    private void SendBlockedSnapshot(ChatMember member)
    {
        string[] names;
        lock (member.Gate)
        {
            names = [.. member.Blocked];
        }

        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
        _sink.SendBlockedList(member.ConnectionId, names);
    }

    private async Task SaveModerationAsync(ChatMember member)
    {
        if (_store is null)
        {
            return;
        }

        ChatModerationRecord record;
        lock (member.Gate)
        {
            record = new ChatModerationRecord(member.CharacterId, [.. member.Blocked], member.Rate.MutedUntil, member.Rate.MuteLevel);
        }

        try
        {
            await _store.SaveAsync(record).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.StoreFailed(ex, "Chat moderation", member.CharacterId);
        }
    }

    private static string[] ClampArgs(string[]? args)
    {
        if (args is null || args.Length == 0)
        {
            return [];
        }

        int count = Math.Min(args.Length, ChatLimits.MaxNoticeArgs);
        string[] clamped = new string[count];
        for (int i = 0; i < count; i++)
        {
            string a = args[i] ?? string.Empty;
            clamped[i] = a.Length > ChatLimits.MaxNoticeArgLength ? a[..ChatLimits.MaxNoticeArgLength] : a;
        }

        return clamped;
    }

    private static string ShortName(string? name) => SocialState.ShortName(name);

    private static void LogOfferFailure(ILogger logger, SystemNoticeKind kind, Exception ex)
    {
        if (logger.IsEnabled(LogLevel.Warning))
        {
            logger.LogWarning(ex, "System notice answer handler failed ({Kind}).", kind);
        }
    }

    private sealed record DepartedMember(ChatMember Member, DateTimeOffset LeftAtUtc);

    private sealed record PendingOffer(ulong ConnectionId, SystemNoticeKind Kind, DateTimeOffset ExpiresAt, Action<bool> OnAnswer);
}
