// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// One part of the client session: the packets it takes, and what it takes over when the config changes.
/// A feature overrides what concerns it and is named once, in <see cref="SessionFeatures"/>; when it forgets is
/// listed in <see cref="SessionPartings"/>.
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

    /// <summary>A verified config of the server is in use.</summary>
    public virtual void OnConfigApplied(ConfigCatalog catalog)
    {
    }
}
