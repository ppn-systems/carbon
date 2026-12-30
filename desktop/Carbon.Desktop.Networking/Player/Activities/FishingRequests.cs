// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Core;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Player.Activities;

/// <summary>The fishing packets (ADR-083, ADR-208); the rules live in <see cref="FishingSession"/>.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
internal sealed class FishingRequests(Func<TcpSession?> tcp)
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));

    /// <summary>Casts at a water tile.</summary>
    public async Task<OpStatus> CastAsync(int tileX, int tileY)
    {
        using PacketScope<CastFishingRod> lease = PacketFactory<CastFishingRod>.Acquire();
        lease.Value.TileX = tileX;
        lease.Value.TileY = tileY;
        return await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.CastFishingRod).ConfigureAwait(false);
    }

    /// <summary>Reels the line in.</summary>
    public async Task<OpStatus> ReelAsync()
    {
        using PacketScope<ReelFishingLine> lease = PacketFactory<ReelFishingLine>.Acquire();
        return await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.ReelFishingLine).ConfigureAwait(false);
    }

    /// <summary>Sends the next steps of the contest.</summary>
    public async Task<OpStatus> PlayAsync(ushort firstStep, byte count, ulong held)
    {
        using PacketScope<PlayFishFight> lease = PacketFactory<PlayFishFight>.Acquire();
        lease.Value.FirstStep = firstStep;
        lease.Value.Count = count;
        lease.Value.Held = held;
        return await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.PlayFishFight).ConfigureAwait(false);
    }
}
