// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.C2S;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Death screen state and the respawn request (ADR-031); the rules live in <see cref="DeathSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public DeathView? LocalDeath => _death.Death;

    /// <inheritdoc/>
    public bool IsRespawnPending => _death.IsRespawnPending;

    /// <inheritdoc/>
    public bool TryRequestRespawn(RespawnMode mode = RespawnMode.Sanctuary) =>
        this.IsReady && _connection.IsConnected && _death.TryRequestRespawn(mode);

    private async Task<OpStatus> SendRespawnRequestAsync(RespawnMode mode)
    {
        if (_connection.Tcp is not TcpSession tcp)
        {
            return OpStatus.Invalid;
        }

        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<RespawnRequest> lease = PacketFactory<RespawnRequest>.Acquire();
        lease.Value.Mode = mode;
        try
        {
            using MutationResult reply = await tcp.RequestAsync<MutationResult>(lease.Value, options, MutationReplies.Respawn, CancellationToken.None).ConfigureAwait(false);
            return reply.Status;
        }
        catch (RequestRejectedException ex)
        {
            if (RequestRejections.IsTooFast(ex))
            {
                lock (_world.Gate)
                {
                    _hudNotifications.Add(HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)));
                }
            }

            return RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
    }
}
