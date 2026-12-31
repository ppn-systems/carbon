// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player.Combat;

/// <summary>The respawn request (ADR-031); the death state lives in <see cref="DeathSession"/>.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="feedback">Where a refusal for coming too fast is told.</param>
internal sealed class RespawnRequests(Func<TcpSession?> tcp, SessionFeedback feedback)
{
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <summary>Sends one request and returns the server's answer.</summary>
    public async Task<OpStatus> SendAsync(RespawnMode mode)
    {
        if (_tcp() is not TcpSession tcp)
        {
            return OpStatus.Invalid;
        }

        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        using PacketScope<RespawnCharacter> lease = PacketFactory<RespawnCharacter>.Acquire();
        lease.Value.Mode = mode;
        try
        {
            using MutationResult reply = await tcp.RequestAsync<MutationResult>(lease.Value, options, MutationReplies.RespawnCharacter, CancellationToken.None).ConfigureAwait(false);
            return reply.Status;
        }
        catch (RequestRejectedException ex)
        {
            if (RequestRejections.IsTooFast(ex))
            {
                _feedback.Notify(HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)));
            }

            return RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
    }
}
