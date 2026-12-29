// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;
using Carbon.Application.World.Core;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Where system notices go: the host hands the service in after the worlds are built, so the features that speak through
/// it hold this instead of a world.
/// </summary>
/// <param name="service">The slot the service is set in.</param>
internal sealed class NoticeBoard(Late<ISystemNoticeService> service)
{
    /// <summary>Gets the service that delivers notices; <see langword="null"/> where no chat runs.</summary>
    public ISystemNoticeService? Service => service.OrNull;
}
