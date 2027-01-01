// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Synced;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Player.Activities;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Maps.Hydrology;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Player.Movement;

/// <summary>Swimming and diving (ADR-032): the water under the predicted player, by the synced rules, and the server's oxygen.</summary>
internal sealed class SwimSession : SessionFeature
{
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly FlightBody _body;
    private readonly Riding _riding;
    private readonly SyncedWaterRules _waterRules = new();

    /// <summary>Initializes with no oxygen told yet.</summary>
    /// <param name="world">The replicated world.</param>
    /// <param name="avatar">The local avatar.</param>
    /// <param name="body">Whether the hero flies.</param>
    /// <param name="riding">Whether a boat carries the hero.</param>
    public SwimSession(ReplicatedWorld world, LocalAvatar avatar, FlightBody body, Riding riding)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _body = body ?? throw new ArgumentNullException(nameof(body));
        _riding = riding ?? throw new ArgumentNullException(nameof(riding));
    }

    /// <summary>Gets the server's oxygen and the water view.</summary>
    public WaterSession Oxygen { get; } = new();

    /// <summary>Gets the water rules of the synced catalog.</summary>
    public WaterRules WaterRules => _waterRules.Current;

    /// <summary>Gets the water at the predicted position; dry while flying or aboard.</summary>
    public WaterView Water =>
        _body.IsFlying || _riding.IsAboardLocked()
            ? default
            : this.Oxygen.ViewAt(_world.ChunkWorld, _avatar.Position);

    /// <inheritdoc/>
    public override void OnConfigApplied(ConfigCatalog catalog)
    {
        if (_waterRules.Apply(catalog) && _world.ChunkWorld is not null)
        {
            _world.ChunkWorld.Water.Rules = _waterRules.Current;
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<PlayerOxygenChangedEvent>(this.Oxygen.OnPlayerOxygenChangedEvent));

    /// <summary>Forgets the air under water.</summary>
    public void ForgetOxygen()
    {
        lock (_world.Gate)
        {
            this.Oxygen.Reset();
        }
    }
}
