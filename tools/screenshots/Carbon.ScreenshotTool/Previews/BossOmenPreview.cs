// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Adventures.WorldBosses.S2C;
using Carbon.Desktop.Networking.Activities;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>boss-omen</c>: a Tempest Roc due up and right of the hero in <c>CARBON_OMEN_SECONDS</c>, counting down from the shot.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class BossOmenPreview(PreviewSeed seed) : SamplePreview(seed, ShotFrame)
{
    private const ushort OmenSpecies = 128;
    private const float OmenEast = 130f;
    private const float OmenNorth = 70f;
    private const int ShotFrame = 90;

    private readonly float _seconds = seed.Words.OmenSeconds;
    private Vector2? _place;

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (frame < ShotFrame - 30)
        {
            return;
        }

        _place ??= client.LocalPlayerInterpolatedPosition + new Vector2(OmenEast, -OmenNorth);
        float left = _seconds - (MathF.Max(0f, frame - ShotFrame) / 15f);
        using WorldBossChangedEvent status = new()
        {
            Phase = left > 0f ? WorldBossPhase.Announced : WorldBossPhase.Active,
            Species = OmenSpecies,
            X = _place.Value.X,
            Y = _place.Value.Y,
            TimeLeftMs = (uint)(MathF.Max(0f, left) * 1000f),
        };
        client.Feature<WorldBossSession>().OnStatus(status);
        this.Pushed = true;
    }
}
