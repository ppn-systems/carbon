// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

/// <summary>The local player's status effects (ADR-029 D9): the list the server sends, and the definitions of the synced config.</summary>
/// <param name="effects">The effects on the player.</param>
/// <param name="movement">Predicts the movement the effects change.</param>
/// <param name="worldGate">The world lock the frame reads under.</param>
internal sealed class StatusEffectSession(StatusEffectState effects, MovementSession movement, Lock worldGate) : SessionFeature
{
    private readonly StatusEffectState _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly MovementSession _movement = movement ?? throw new ArgumentNullException(nameof(movement));
    private readonly Lock _worldGate = worldGate ?? throw new ArgumentNullException(nameof(worldGate));

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<StatusEffectSync>(this.OnStatusEffectSync));

    /// <inheritdoc/>
    public override void OnConnectionLost() => this.Clear();

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.Clear();

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog) => _effects.ApplyConfig(catalog);

    /// <summary>Takes the server's list; it sends the whole list, and only when it changes.</summary>
    public void OnStatusEffectSync(StatusEffectSync packet) => _movement.ApplyStatusEffects(CombatPacketViews.ToLocalStatusEffects(packet));

    /// <summary>Empties the effects shown, as before the server pushes another character's.</summary>
    public void Clear()
    {
        lock (_worldGate)
        {
            _effects.Effects = [];
        }
    }
}
