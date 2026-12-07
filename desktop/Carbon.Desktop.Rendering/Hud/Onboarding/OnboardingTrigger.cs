// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Hud.Onboarding;

/// <summary>A first-session moment that makes an onboarding hint eligible (<c>resources/ui/onboarding.json</c>).</summary>
public enum OnboardingTrigger : byte
{
    /// <summary>The character is in the world (<c>entered_world</c>).</summary>
    EnteredWorld,

    /// <summary>The bag holds at least one item (<c>item_in_bag</c>).</summary>
    ItemInBag,

    /// <summary>An interact prompt shows over something in reach (<c>interact_prompt</c>).</summary>
    InteractPrompt,

    /// <summary>The character gained a level (<c>level_up</c>).</summary>
    LevelUp,
}
