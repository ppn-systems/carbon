// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Death;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>death</c> (ADR-031): the death screen after a sample slime kill with its dropped gold.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class DeathPreview(PreviewSeed seed) : MomentPreview(seed)
{
    private readonly PreviewSeed _seed = seed;

    // The loot countdown runs on the wall clock: staged once, a slow machine would show another number.
    protected override bool IsStagedEveryFrame => true;

    protected override bool TryStart()
    {
        _seed.Hud.State.DeathPreview = new DeathView(DeathCause.Monster, 0, "monster.wild_slime.name", GoldDropped: 120,
            Loot: new LootCountdown(TimeProvider.System, TimeProvider.System.GetTimestamp(), 300), ReviveDiamonds: 1);
        return true;
    }
}
