// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Discovery;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Hears what a test says it hears, and remembers whether it was asked to listen.</summary>
internal sealed class FakeLanWorldWatch : ILanWorldWatch
{
    public bool IsListening { get; private set; }

    public bool IsDeaf { get; set; }

    public IReadOnlyList<LanWorld> Heard { get; set; } = [];

    public void Listen() => this.IsListening = true;

    public void StopListening() => this.IsListening = false;

    public IReadOnlyList<LanWorld> Collect() => this.Heard;

    public void Dispose() => this.IsListening = false;
}
