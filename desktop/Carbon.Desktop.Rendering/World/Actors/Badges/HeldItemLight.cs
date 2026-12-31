// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Actors.Badges;

/// <summary>The light that goes out from a lit thing another player holds: a torch, a lantern.</summary>
internal static class HeldItemLight
{
    /// <summary>Adds the light of what <paramref name="remote"/> holds, if it gives one.</summary>
    public static void Add(List<PointLight> lights, IWorldInventoryView inventory, in RemoteEntityView remote, ImpactFeelOptions feel, float animTime)
    {
        if (PlayerLightResolver.TryGetItemLightSpec(inventory, remote.EquippedWeaponId, out float radius, out ColorRgba color, out float intensity, out bool flickers))
        {
            float flicker = flickers && !feel.ReduceFlashes
                ? 0.94f + (0.06f * MathF.Sin((animTime * 11.5f) + (remote.NetworkId % 17))) + (0.03f * MathF.Cos((animTime * 17.3f) + (remote.NetworkId % 13)))
                : 1f;
            lights.Add(new PointLight(remote.Position + new Vector2(0f, -14f), radius * flicker, color, intensity * flicker));
        }
    }
}
