// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Social;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>duel-outside</c>: a fight against the player in view, with the local player a little past the ring's east side.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class DuelOutsidePreview(PreviewSeed seed) : UiPreview
{
    private const float RingRadius = 384f;

    private long _nextMs;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        long now = Environment.TickCount64;
        if (now < _nextMs || !seed.Session.IsReady || seed.Session.Duels is not DuelSession duels)
        {
            return null;
        }

        foreach (RemoteEntityView remote in seed.Session.RemoteEntities)
        {
            if (remote.Kind != EntityKind.Player)
            {
                continue;
            }

            _nextMs = now + 2000L;
            Vector2 centre = seed.Session.LocalPlayerInterpolatedPosition - new Vector2(RingRadius + 24f, 0f);
            using DuelChangedEvent status = new()
            {
                Phase = DuelPhase.Fighting,
                OpponentNetworkId = remote.NetworkId,
                CenterX = centre.X,
                CenterY = centre.Y,
                Radius = RingRadius,
                TimeLeftMs = 150_000U,
                ReturnMs = 4_000U,
            };
            duels.OnStatus(status);
            return null;
        }

        return null;
    }
}
