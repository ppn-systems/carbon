// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Rendering.PostProcessing;

/// <summary>
/// The graphics preset in effect and its pass plan (ADR-041): the override of the environment wins over the saved choice,
/// which wins over the default for the GPU. Resolved only when one of the three changes.
/// </summary>
internal sealed class WorldPreset
{
    private readonly string? _override;
    private GraphicsQuality? _choice;
    private string? _gpu;

    /// <summary>Initializes a new instance of the <see cref="WorldPreset"/> class.</summary>
    /// <param name="qualityOverride">The value of <c>CARBON_GRAPHICS_QUALITY</c>, or <see langword="null"/>.</param>
    public WorldPreset(string? qualityOverride)
    {
        _override = qualityOverride;
        this.Resolve();
    }

    /// <summary>Gets or sets the player's saved quality (<see langword="null"/> = auto).</summary>
    public GraphicsQuality? Choice
    {
        get => _choice;
        set
        {
            if (_choice != value)
            {
                _choice = value;
                this.Resolve();
            }
        }
    }

    /// <summary>Gets the preset in effect.</summary>
    public GraphicsQuality Quality { get; private set; }

    /// <summary>Gets the passes <see cref="Quality"/> runs.</summary>
    public PostPassPlan Plan { get; private set; }

    /// <summary>Tells the GPU the frames are drawn on, known once there is a context.</summary>
    public void Found(string? gpu)
    {
        _gpu = gpu;
        this.Resolve();
    }

    private void Resolve()
    {
        this.Quality = GraphicsQualityPolicy.Resolve(_override, _choice, _gpu);
        this.Plan = PostPassPlan.For(this.Quality);
    }
}
