// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// One part of the client session: the packets it takes, and what it drops or takes over when the session changes.
/// A feature overrides what concerns it and is named once, in <see cref="SessionFeatures"/>.
/// </summary>
internal abstract class SessionFeature
{
    /// <summary>Takes the pushes of a new TCP connection.</summary>
    public virtual void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
    }

    /// <summary>Takes the pushes of a new UDP channel. Everything sent over it also arrives over TCP when it is down.</summary>
    public virtual void SubscribeDatagrams(DatagramSession udp, CompositeSubscription subscriptions)
    {
    }

    /// <summary>The connection is gone and the session will try to come back; the server sends again what still holds.</summary>
    public virtual void OnConnectionLost()
    {
    }

    /// <summary>The character is left: a sign-out, another sign-in or the end of the client.</summary>
    public virtual void OnWorldLeft()
    {
    }

    /// <summary>The server moves the character to another zone; runs on the network thread.</summary>
    public virtual void OnZoneLeft()
    {
    }

    /// <summary>A verified config of the server is in use.</summary>
    public virtual void OnConfigApplied(ConfigCatalog catalog)
    {
    }
}
