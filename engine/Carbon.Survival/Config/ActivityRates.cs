// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;
using Carbon.Primitives.Validation;
using Carbon.Survival.Components;

namespace Carbon.Survival.Config;

/// <summary>
/// Per-activity multipliers applied to a base drain rate. Walking is the reference activity.
/// </summary>
public sealed class ActivityRates
{
    /// <summary>Gets the multiplier while idle.</summary>
    [JsonInclude]
    public float Idle { get; internal set; } = 1f;

    /// <summary>Gets the multiplier while walking.</summary>
    [JsonInclude]
    public float Walking { get; internal set; } = 1f;

    /// <summary>Gets the multiplier while sprinting.</summary>
    [JsonInclude]
    public float Sprinting { get; internal set; } = 1f;

    /// <summary>Gets the multiplier while fighting.</summary>
    [JsonInclude]
    public float Fighting { get; internal set; } = 1f;

    /// <summary>Gets the multiplier while swimming.</summary>
    [JsonInclude]
    public float Swimming { get; internal set; } = 1f;

    /// <summary>Gets the multiplier while resting.</summary>
    [JsonInclude]
    public float Resting { get; internal set; } = 1f;

    /// <summary>
    /// Returns the multiplier for <paramref name="activity"/>.
    /// </summary>
    /// <param name="activity">Current activity.</param>
    /// <returns>The drain multiplier.</returns>
    public float For(NeedsActivity activity) => activity switch
    {
        NeedsActivity.Idle => this.Idle,
        NeedsActivity.Walking => this.Walking,
        NeedsActivity.Sprinting => this.Sprinting,
        NeedsActivity.Fighting => this.Fighting,
        NeedsActivity.Swimming => this.Swimming,
        NeedsActivity.Resting => this.Resting,
        NeedsActivity.Sleeping => this.Resting,
        _ => this.Walking,
    };

    internal void Validate(string name)
    {
        ConfigRange.Require(this.Idle, 0f, 10f, "needs.json", name + ".idle");
        ConfigRange.Require(this.Walking, 0f, 10f, "needs.json", name + ".walking");
        ConfigRange.Require(this.Sprinting, 0f, 10f, "needs.json", name + ".sprinting");
        ConfigRange.Require(this.Fighting, 0f, 10f, "needs.json", name + ".fighting");
        ConfigRange.Require(this.Swimming, 0f, 10f, "needs.json", name + ".swimming");
        ConfigRange.Require(this.Resting, 0f, 10f, "needs.json", name + ".resting");
    }
}
