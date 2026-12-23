// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Lightning warnings (ADR-091).</summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public int CopyLightning(Span<LightningView> destination) => _lightning.Copy(destination);

    /// <inheritdoc/>
    public (uint Count, Vector2 Position) LandedStrikes => _lightning.Landed();

    private void OnLightningWarning(LightningWarning packet) =>
        _lightning.OnWarning(packet, Volatile.Read(ref _latestServerTime), _tickRate);
}
