// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

/// <summary>A validated onboarding hint: its id, the moment that makes it eligible and its localization key.</summary>
/// <param name="Id">Stable id remembered once done.</param>
/// <param name="Trigger">The moment that makes the hint eligible.</param>
/// <param name="TextKey">Localization key of the hint text.</param>
public sealed record OnboardingHint(string Id, OnboardingTrigger Trigger, string TextKey);
