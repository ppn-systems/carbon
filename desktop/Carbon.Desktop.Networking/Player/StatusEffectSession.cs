// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player.Movement;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The local player's status effects (ADR-029 D9): the list the server sends, and the definitions of the synced config.</summary>
/// <param name="effects">The effects on the player.</param>
/// <param name="replay">The prediction, which a change of saddle replays.</param>
/// <param name="worldGate">The world lock the frame reads under.</param>
internal sealed class StatusEffectSession(StatusEffectState effects, CorrectionReplay replay, Lock worldGate) : SessionFeature
{
    private readonly StatusEffectState _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly CorrectionReplay _replay = replay ?? throw new ArgumentNullException(nameof(replay));
    private readonly Lock _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<StatusEffectsChangedEvent>(this.OnStatusEffectsChangedEvent));

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog) => _effects.ApplyConfig(catalog);

    /// <summary>Takes the server's list; it sends the whole list, and only when it changes.</summary>
    public void OnStatusEffectsChangedEvent(StatusEffectsChangedEvent packet) => _replay.ApplyStatusEffects(CombatPacketViews.ToLocalStatusEffects(packet));

    /// <summary>Empties the effects shown, as before the server pushes another character's.</summary>
    public void Clear()
    {
        lock (_worldGate)
        {
            _effects.Effects = [];
        }
    }
}
