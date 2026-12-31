// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Status.Targeting;

/// <summary>The hint at a bed to draw this frame.</summary>
/// <param name="Offer">What it says.</param>
/// <param name="Stand">Where the bed and the hero are on screen, which places it as an interact prompt is placed.</param>
public readonly record struct RestPrompt(RestOffer Offer, InteractionPrompt Stand);
