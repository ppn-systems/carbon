// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing.C2S;
using Carbon.Contracts.Common;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The fishing packets (ADR-083); the rules live in <see cref="FishingSession"/>.</summary>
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
}
