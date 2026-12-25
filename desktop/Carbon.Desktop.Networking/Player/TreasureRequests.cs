// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Desktop.Networking.Session;
using Nalix.Codec.Pooling;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Player;

/// <summary>Treasure hunt requests (ADR-088); the state lives in <see cref="TreasureSession"/>.</summary>
/// <param name="tcp">The reliable session, or <see langword="null"/> while offline.</param>
/// <param name="hunt">The running hunt.</param>
/// <param name="answered">Shows the localization key of an answer to the player.</param>
/// <param name="began">Starts the player's own act where they stand.</param>
internal sealed class TreasureRequests(Func<TcpSession?> tcp, TreasureSession hunt, Action<string> answered, Action<PlayerAct> began)
{
    private readonly Action<PlayerAct> _began = began ?? throw new ArgumentNullException(nameof(began));
    private readonly Func<TcpSession?> _tcp = tcp ?? throw new ArgumentNullException(nameof(tcp));
    private readonly TreasureSession _hunt = hunt ?? throw new ArgumentNullException(nameof(hunt));
    private readonly Action<string> _answered = answered ?? throw new ArgumentNullException(nameof(answered));

    /// <summary>Asks to do <paramref name="action"/> on the running hunt; false without one.</summary>
    public bool TrySend(TreasureAction action)
    {
        if (!_hunt.View.IsHunting)
        {
            return false;
        }

        if (action == TreasureAction.Dig)
        {
            _began(PlayerAct.Dig);
        }

        _ = this.SendAsync(action);
        return true;
    }

    // What happens next arrives as a push; only a request sent too fast is worth a word of its own.
    private async Task SendAsync(TreasureAction action)
    {
        using PacketScope<TreasureDig> lease = PacketFactory<TreasureDig>.Acquire();
        lease.Value.Action = action;
        if (await MutationRequests.SendAsync(_tcp(), lease.Value, MutationReplies.TreasureDig).ConfigureAwait(false) == OpStatus.RateLimited)
        {
            _answered(RequestRejections.TooFastKey);
        }
    }
}
