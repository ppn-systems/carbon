// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Diagnostics;

/// <summary>
/// Capture-tool driver (<c>CARBON_AUTO_REST=1</c>): asks once to rest, as the rest key does, so that a screenshot shows a
/// sleeper or one who sits. The server alone says which of the two.
/// </summary>
internal sealed class AutoRestDriver
{
    // Long enough for the chunks around the spawn to be there.
    private const float WaitSeconds = 2f;

    private float _waited;
    private bool _asked;

    /// <summary>Advances the driver by a frame.</summary>
    public void Update(float dt, IWorldTerrainView world, IHeroGrowth growth)
    {
        if (_asked || !world.IsReady)
        {
            return;
        }

        _waited += dt;
        if (_waited >= WaitSeconds)
        {
            _asked = growth.TryToggleRest();
        }
    }
}
