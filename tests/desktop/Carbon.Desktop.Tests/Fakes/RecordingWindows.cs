// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Interaction;
using Carbon.Desktop.Gameplay.Interaction;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>An <see cref="IWindowOpener"/> that keeps what it was asked to open.</summary>
internal sealed class RecordingWindows(bool opens = true) : IWindowOpener
{
    /// <summary>Gets the targets asked for, in order.</summary>
    public List<InteractionTarget> Opened { get; } = [];

    public bool TryOpen(in InteractionTarget target)
    {
        this.Opened.Add(target);
        return opens;
    }
}
