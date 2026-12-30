// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Contracts.Social.Parties.S2C;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Parties;

/// <summary>
/// Parties (ADR-101): sends intents and keeps the roster and vitals for the HUD and the maps. Packets arrive on the
/// network thread; readers get an immutable snapshot.
/// </summary>
/// <param name="outbox">Where it sends from.</param>
/// <param name="clock">Times how long a ping shows.</param>
internal sealed class PartySession(PacketOutbox outbox, TimeProvider? clock = null) : SessionFeature, IPartySession
{
    private static readonly TimeSpan s_pingShown = TimeSpan.FromSeconds(SocialLimits.PartyPingShownSeconds);

    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private PartyPingView[] _pings = [];
    private uint _pingSerial;
    private PartyView? _current;

    /// <inheritdoc/>
    public PartyView? Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    public IReadOnlyList<PartyPingView> Pings
    {
        get
        {
            PartyPingView[] pings = Volatile.Read(ref _pings);
            for (int i = 0; i < pings.Length; i++)
            {
                if (this.IsExpired(pings[i]))
                {
                    // A ping that arrived meanwhile wins: the next read prunes its list.
                    PartyPingView[] live = this.Live(pings, null);
                    _ = Interlocked.CompareExchange(ref _pings, live, pings);
                    return live;
                }
            }

            return pings;
        }
    }

    /// <inheritdoc/>
    public uint PingSerial => Volatile.Read(ref _pingSerial);

    /// <inheritdoc/>
    public bool TryPing(int tileX, int tileY, PartyPingKind kind)
    {
        if (this.Current is null || _outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendPingAsync(session, tileX, tileY, kind);
        return true;
    }

    /// <summary>Takes a member's ping (network thread); it replaces the sender's last one.</summary>
    public void OnPing(PartyPingedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (pkt.Kind is < PartyPingKind.Go or > PartyPingKind.Loot || string.IsNullOrEmpty(pkt.SenderName))
        {
            return;
        }

        PartyPingView ping = new(pkt.SenderName, pkt.TileX, pkt.TileY, pkt.Kind, _clock.GetTimestamp());
        PartyPingView[] before = Volatile.Read(ref _pings);
        Volatile.Write(ref _pings, [.. this.Live(before, ping.SenderName), ping]);
        _ = Interlocked.Increment(ref _pingSerial);
    }

    /// <summary>Drops the pings: they belong to the world just left.</summary>
    public void ClearPings() => Volatile.Write(ref _pings, []);

    /// <inheritdoc/>
    public bool TryInvite(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<InviteToParty>(session, p => p.TargetName = targetName);
        return true;
    }

    /// <inheritdoc/>
    public bool TryLeave()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<LeaveParty>(session, static _ => { });
        return true;
    }

    /// <inheritdoc/>
    public bool TryKick(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<KickPartyMember>(session, p => p.TargetName = targetName);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPromote(string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<PromotePartyMember>(session, p => p.TargetName = targetName);
        return true;
    }

    /// <inheritdoc/>
    public bool TryDisband()
    {
        if (_outbox.Ready is not { IsConnected: true } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<DisbandParty>(session, static _ => { });
        return true;
    }

    /// <summary>Takes a new roster (network thread). Vitals follow.</summary>
    public void OnStatus(PartyChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        PartyMemberWire[]? rows = pkt.Members;
        if (rows is null || rows.Length is 0 or > SocialLimits.MaxPartyMembers ||
            pkt.SelfIndex >= rows.Length || pkt.LeaderIndex >= rows.Length)
        {
            Volatile.Write(ref _current, null);
            this.ClearPings();
            return;
        }

        PartyView? previous = this.Current;
        PartyMemberView[] members = new PartyMemberView[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            // A member keeps what is known of it until its next vitals.
            PartyMemberWire row = rows[i];
            PartyMemberView? known = null;
            for (int k = 0; previous is not null && k < previous.Members.Count; k++)
            {
                if (string.Equals(previous.Members[k].Name, row.Name, StringComparison.Ordinal))
                {
                    known = previous.Members[k];
                }
            }

            members[i] = known is null ? new PartyMemberView(row.Name, row.IsOnline) : known with { Online = row.IsOnline };
        }

        Volatile.Write(ref _current, new PartyView(members, pkt.LeaderIndex, pkt.SelfIndex));
    }

    /// <summary>Takes one member's vitals (network thread).</summary>
    public void OnVitals(PartyVitalsChangedEvent pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        if (this.Current is not { } view || pkt.Slot >= view.Members.Count)
        {
            return;
        }

        PartyMemberView[] members = [.. view.Members];
        members[pkt.Slot] = members[pkt.Slot] with
        {
            Health = pkt.Health,
            MaxHealth = pkt.MaxHealth,
            Mana = pkt.Mana,
            MaxMana = pkt.MaxMana,
            Power = pkt.Power,
            X = pkt.X,
            Y = pkt.Y,
            WorldId = pkt.WorldId ?? string.Empty,
            IsDead = pkt.IsDead,
        };
        Volatile.Write(ref _current, view with { Members = members });
    }

    /// <summary>Forgets the party (the world session ended).</summary>
    public void Reset()
    {
        Volatile.Write(ref _current, null);
        this.ClearPings();
    }

    // The pings still shown, without the one of the sender about to be replaced.
    private PartyPingView[] Live(PartyPingView[] pings, string? replacedSender)
    {
        List<PartyPingView> live = new(pings.Length);
        for (int i = 0; i < pings.Length; i++)
        {
            if (!this.IsExpired(pings[i]) && !string.Equals(pings[i].SenderName, replacedSender, StringComparison.Ordinal))
            {
                live.Add(pings[i]);
            }
        }

        return [.. live];
    }

    private bool IsExpired(PartyPingView ping) => _clock.GetElapsedTime(ping.Received) >= s_pingShown;

    private static async Task SendPingAsync(TcpSession session, int tileX, int tileY, PartyPingKind kind)
    {
        try
        {
            using PacketScope<PingParty> lease = PacketFactory<PingParty>.Acquire();
            lease.Value.TileX = tileX;
            lease.Value.TileY = tileY;
            lease.Value.Kind = kind;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path.
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<PartyChangedEvent>(this.OnStatus));
        subscriptions.Add(tcp.On<PartyVitalsChangedEvent>(this.OnVitals));
        subscriptions.Add(tcp.On<PartyPingedEvent>(this.OnPing));
    }
}
