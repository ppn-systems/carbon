// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

/// <summary>One hint row of <c>resources/ui/onboarding.json</c>.</summary>
internal sealed class OnboardingHintEntry
{
    /// <summary>Gets or sets the stable lower_snake id remembered once the hint is done.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the trigger name (<c>entered_world</c>, <c>item_in_bag</c>, <c>interact_prompt</c>, <c>level_up</c>).</summary>
    [JsonPropertyName("trigger")]
    public string Trigger { get; set; } = string.Empty;

    /// <summary>Gets or sets the localization key of the hint text; it may use the key placeholders of <see cref="OnboardingHintWidget"/>.</summary>
    [JsonPropertyName("text")]
    public string Text { get; set; } = string.Empty;
}
