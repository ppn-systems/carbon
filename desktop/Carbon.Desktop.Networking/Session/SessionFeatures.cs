// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Catalog;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The features of the client session, in the order they are told. The order matters where two take the same packet:
/// the earlier one is called first.
/// </summary>
/// <param name="ordered">The features, once each.</param>
internal sealed class SessionFeatures(params SessionFeature[] ordered)
{
    private readonly SessionFeature[] _ordered = ordered ?? throw new ArgumentNullException(nameof(ordered));

    /// <summary>Gets the one feature of a type: how a test or the capture tool hands a packet to the class that takes it.</summary>
    public T Get<T>()
        where T : SessionFeature
    {
        foreach (SessionFeature feature in _ordered)
        {
            if (feature is T found)
            {
                return found;
            }
        }

        throw new InvalidOperationException($"The client session has no {typeof(T).Name}.");
    }

    /// <inheritdoc cref="SessionFeature.Subscribe"/>
    public void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.Subscribe(tcp, subscriptions);
        }
    }

    /// <inheritdoc cref="SessionFeature.SubscribeDatagrams"/>
    public void SubscribeDatagrams(DatagramSession udp, CompositeSubscription subscriptions)
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.SubscribeDatagrams(udp, subscriptions);
        }
    }

    /// <inheritdoc cref="SessionFeature.OnConnectionLost"/>
    public void OnConnectionLost()
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.OnConnectionLost();
        }
    }

    /// <inheritdoc cref="SessionFeature.OnWorldLeft"/>
    public void OnWorldLeft()
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.OnWorldLeft();
        }
    }

    /// <inheritdoc cref="SessionFeature.OnZoneLeft"/>
    public void OnZoneLeft()
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.OnZoneLeft();
        }
    }

    /// <inheritdoc cref="SessionFeature.OnConfigApplied"/>
    public void OnConfigApplied(ConfigCatalog catalog)
    {
        foreach (SessionFeature feature in _ordered)
        {
            feature.OnConfigApplied(catalog);
        }
    }
}
