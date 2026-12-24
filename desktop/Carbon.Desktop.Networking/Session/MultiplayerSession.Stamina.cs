// Copyright (c) 2026 PPN Systems. All rights reserved.


using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Session;

public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public bool LocalPlayerStaminaExhausted => _locomotion.Stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _locomotion.Stamina.Flash;

    /// <inheritdoc/>
    public WaterView LocalWater => _locomotion.Water;
}
