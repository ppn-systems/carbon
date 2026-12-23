// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Carbon.Desktop.Abstractions.World.Parties;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Parties;

/// <summary>
/// Parties (ADR-101): sends intents and keeps the roster and vitals for the HUD and the maps. Packets arrive on the
/// network thread; readers get an immutable snapshot.
/// </summary>
/// <param name="tcp">Gets the TCP session while the world session is ready, else <see langword="null"/>.</param>
public sealed class PartySession(Func<TcpSession?> tcp) : IPartySession
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private PartyView? _current;

    /// <inheritdoc/>
    public PartyView? Current => Volatile.Read(ref _current);

    /// <inheritdoc/>
    public bool TrySend(PartyAction action, string targetName)
    {
        ArgumentNullException.ThrowIfNull(targetName);
        if (_tcp() is not { IsConnected: true } session)
        {
            return false;
        }

        _ = SendAsync(session, action, targetName);
        return true;
    }

    /// <summary>Takes a new roster (network thread). Vitals follow.</summary>
    public void OnStatus(PartyStatus pkt)
    {
        ArgumentNullException.ThrowIfNull(pkt);
        string[] names = pkt.Names;
        if (names is null || names.Length is 0 or > SocialLimits.MaxPartyMembers || pkt.Online is null ||
            pkt.Online.Length != names.Length || pkt.SelfIndex >= names.Length || pkt.LeaderIndex >= names.Length)
        {
            Volatile.Write(ref _current, null);
            return;
        }

        PartyView? previous = this.Current;
        PartyMemberView[] members = new PartyMemberView[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            // A member keeps what is known of it until its next vitals.
            PartyMemberView? known = null;
            for (int k = 0; previous is not null && k < previous.Members.Count; k++)
            {
                if (string.Equals(previous.Members[k].Name, names[i], StringComparison.Ordinal))
                {
                    known = previous.Members[k];
                }
            }

            members[i] = known is null ? new PartyMemberView(names[i], pkt.Online[i]) : known with { Online = pkt.Online[i] };
        }

        Volatile.Write(ref _current, new PartyView(members, pkt.LeaderIndex, pkt.SelfIndex));
    }

    /// <summary>Takes one member's vitals (network thread).</summary>
    public void OnVitals(PartyVitals pkt)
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
    public void Reset() => Volatile.Write(ref _current, null);

    private static async Task SendAsync(TcpSession session, PartyAction action, string targetName)
    {
        try
        {
            using PacketScope<PartyCommand> lease = PacketFactory<PartyCommand>.Acquire();
            lease.Value.Action = action;
            lease.Value.TargetName = targetName;
            await session.SendAsync(lease.Value, session.State.EncryptionEnabled, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A dropped connection is handled by the session's own fault path.
        }
    }
}
