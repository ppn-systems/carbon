// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Biomes;
using Carbon.Desktop.Rendering.Common;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>
/// The sky as the scene reads it: the shown light on its way to the wanted one, and what the biome, the water over a
/// diver and a strike do to it.
/// </summary>
internal sealed class SceneSky
{
    private SkyLight _wanted = SkyLight.Day;
    private bool _settled;

    /// <summary>Gets the shown light.</summary>
    public SkyLight Light { get; private set; } = SkyLight.Day;

    /// <summary>Gets or sets how much brighter than its settled dark a place under the ground is on arrival (1 = settled).</summary>
    public float Arrival { get; set; } = 1f;

    /// <summary>Gets or sets whether the scene lies under the ground.</summary>
    public bool Underground { get; set; }

    /// <summary>Gets or sets whether the local player currently has night vision.</summary>
    public bool NightVisionActive { get; set; }

    /// <summary>Gets or sets the colour of the biome's ambient light (<see cref="BiomeMood.AmbientTint"/>).</summary>
    public Vector3 AmbientTint { get; set; } = Vector3.One;

    /// <summary>Gets or sets how much a landed lightning strike raises the ambient light now (0 = none).</summary>
    public float StrikeBoost { get; set; }

    /// <summary>Gets or sets what the water over a diver takes from the light (<see cref="DepthLight.For"/>).</summary>
    public DepthLight Depth { get; set; } = DepthLight.None;

    /// <summary>
    /// Gets the ambient light the scene is lit with: the shown light in the biome's colour, under the water above a diver,
    /// raised by a strike. Night vision holds its floor under water too.
    /// </summary>
    public Vector3 SceneAmbient
    {
        get
        {
            Vector3 light = this.Depth.Apply(this.Light.Ambient * this.AmbientTint);
            if (this.Depth.IsSubmerged && this.NightVisionActive)
            {
                light = Vector3.Max(light, SkyLightRule.NightVisionFloor);
            }

            return light * (1f + this.StrikeBoost) * this.Arrival;
        }
    }

    /// <summary>
    /// Gets how much lamps and glows show: the night's darkness, or the dark of the water above a diver at any hour.
    /// </summary>
    public float Gloom => this.Depth.IsSubmerged
        ? MathF.Max(this.Light.Night, SkyLightRule.DarknessOf(this.SceneAmbient))
        : this.Light.Night;

    /// <summary>Sets the light the shown one goes to.</summary>
    public void Want(in SkyLight wanted) => _wanted = wanted;

    /// <summary>Makes the next step take the wanted light over at once: another world is another sky.</summary>
    public void Forget() => _settled = false;

    /// <summary>Eases the shown light toward the wanted one, or takes it over at once if nothing is shown yet.</summary>
    /// <param name="dt">Frame time in seconds; zero moves nothing.</param>
    /// <param name="flash">The thunderstorm's flash, as it strikes.</param>
    public void Ease(float dt, float flash)
    {
        if (!_settled)
        {
            this.Light = _wanted;
            _settled = true;
        }
        else if (dt > 0f)
        {
            this.Light = this.Light.Toward(in _wanted, dt, flash);
        }
    }
}
