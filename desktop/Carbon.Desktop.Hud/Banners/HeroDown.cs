// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// Whether the hero is down, the one rule of it: dead (<paramref name="Death"/>) or, in a rift, waiting out a fall for
/// <paramref name="RiftWait"/> seconds.
/// </summary>
internal readonly record struct HeroDown(DeathView? Death, int RiftWait)
{
    /// <summary>Gets whether either is so.</summary>
    public bool IsDown => this.Death is not null || this.RiftWait > 0;

    /// <summary>Reads it from the world; <paramref name="preview"/> is the death a capture shows.</summary>
    public static HeroDown Of(DeathView? preview, IWorldReadModel world)
    {
        DeathView? death = preview ?? world.Death.View;
        return new HeroDown(death, death is null && world.Rift.View.IsRunning ? world.Rift.View.RespawnSeconds : 0);
    }
}
