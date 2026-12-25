// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Chat;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Where one world's system notices go: the host hands the service in after the world is built, so the features that
/// speak through it hold this instead of the world.
/// </summary>
internal sealed class NoticeBoard
{
    /// <summary>Gets or sets the service that delivers notices; <see langword="null"/> where no chat runs.</summary>
    public ISystemNoticeService? Service { get; set; }
}
