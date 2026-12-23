// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Treasure;
using Nalix.Codec.Pooling;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Treasure hunt requests (ADR-088); the state lives in <see cref="Player.TreasureSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public TreasureView LocalTreasure => _treasure.View;

    /// <inheritdoc/>
    public bool TryDigTreasure() => this.TrySendTreasure(TreasureAction.Dig);

    /// <inheritdoc/>
    public bool TryGiveUpTreasure() => this.TrySendTreasure(TreasureAction.GiveUp);

    private bool TrySendTreasure(TreasureAction action)
    {
        if (!_treasure.View.IsHunting)
        {
            return false;
        }

        _ = this.SendTreasureAsync(action);
        return true;
    }

    // What happens next arrives as a push; only a request sent too fast is worth a word of its own.
    private async Task SendTreasureAsync(TreasureAction action)
    {
        using PacketScope<TreasureDig> lease = PacketFactory<TreasureDig>.Acquire();
        lease.Value.Action = action;
        if (await this.RequestFishingAsync(lease.Value, MutationReplies.TreasureDig).ConfigureAwait(false) == OpStatus.RateLimited)
        {
            this.ShowTreasureAnswer(RequestRejections.TooFastKey);
        }
    }

    private void ShowTreasureAnswer(string key)
    {
        lock (_world.Gate)
        {
            _hudNotifications.Add(HudNotice.Info(GameText.Get(key)));
        }
    }
}
