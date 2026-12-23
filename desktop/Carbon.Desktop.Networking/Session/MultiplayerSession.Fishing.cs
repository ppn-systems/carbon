// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Fishing requests (ADR-083); the rules live in <see cref="FishingSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public FishingView LocalFishing => _fishing.View;

    private async Task<OpStatus> SendFishingCastAsync(int tileX, int tileY)
    {
        using PacketScope<FishingCast> lease = PacketFactory<FishingCast>.Acquire();
        lease.Value.TileX = tileX;
        lease.Value.TileY = tileY;
        return await this.RequestFishingAsync(lease.Value, MutationReplies.FishingCast).ConfigureAwait(false);
    }

    private async Task<OpStatus> SendFishingReelAsync()
    {
        using PacketScope<FishingReel> lease = PacketFactory<FishingReel>.Acquire();
        return await this.RequestFishingAsync(lease.Value, MutationReplies.FishingReel).ConfigureAwait(false);
    }

    private async Task<OpStatus> RequestFishingAsync<TPacket>(TPacket packet, Func<MutationResult, bool> reply)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (_connection.Tcp is not TcpSession tcp)
        {
            return OpStatus.Ok;
        }

        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        try
        {
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(packet, options, reply, CancellationToken.None).ConfigureAwait(false);
            return answer.Status;
        }
        catch (RequestRejectedException ex)
        {
            return RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
        catch (TimeoutException)
        {
            return OpStatus.Ok; // A lost reply says nothing about the cast; the status push does.
        }
    }

    private void ShowFishingRefusal(string key)
    {
        lock (_world.Gate)
        {
            _hudNotifications.Add(HudNotice.Warning(GameText.Get(key)));
        }
    }
}
