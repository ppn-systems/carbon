// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Gives every new number its start: beside the head of whoever was hit, never on their plate, and a critical over the
/// plate. A number about nobody, or about somebody gone, starts where it was sent.
/// </summary>
internal static class NumberStarts
{
    // How far down a figure its head is, as a share of its height, and half its drawn width to that height.
    private const float HeadDown = 0.3f;
    private const float WidthShare = 0.4f;

    /// <summary>Places every number that has no place yet.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="names">The plates as placed this frame; <see langword="null"/> without plates.</param>
    /// <param name="views">What a figure is read from.</param>
    /// <param name="own">What the local player's own state is read from.</param>
    public static void Place(in OverlayFrame frame, NameplateLayout? names, in FigureViews views, in HeroViews own)
    {
        CombatTextFeed feed = frame.Feedback.Texts;
        for (int i = 0; i < CombatTextFeed.Capacity; i++)
        {
            ref readonly FloatingCombatText text = ref feed.FromOldest(i);
            if (!CombatTextFeed.IsAlive(in text) || text.Stand != NumberStand.Unplaced)
            {
                continue;
            }

            if (text.Kind is CombatTextKind.Label or CombatTextKind.Xp ||
                !TryFindFigure(in frame, in views, in own, in text, out Vector2 top, out float halfWidth, out float height))
            {
                feed.Place(i, text.Position, NumberStand.AsSent);
                continue;
            }

            RectangleF plate = names?.PlateBoxOf(text.OnHero ? NameplateLayout.LocalPlateId : text.TargetNetworkId) ?? default;
            if (text.Kind == CombatTextKind.Crit)
            {
                float over = plate.Width > 0f
                    ? MathF.Min(top.Y, frame.Camera.Camera.ScreenToWorld(new Vector2(plate.X, plate.Y)).Y)
                    : top.Y;
                // Half a line up: the number and its star are centred, and stand on the plate, not across it.
                over -= CombatTextMotion.LineOf(CombatNumberSize.Large) * 0.5f * frame.Scale.Pixels / frame.Camera.Camera.Zoom;
                feed.Place(i, new Vector2(top.X, over), NumberStand.Over);
                continue;
            }

            float edge = MathF.Max(halfWidth, plate.Width * 0.5f / frame.Camera.Camera.Zoom);
            feed.Place(i, new Vector2(top.X + (text.Side * edge), top.Y + (height * HeadDown)), NumberStand.Beside);
        }
    }

    // The top of the figure a number is about, with its size, in world units.
    private static bool TryFindFigure(
        in OverlayFrame frame,
        in FigureViews views,
        in HeroViews own,
        in FloatingCombatText text,
        out Vector2 top,
        out float halfWidth,
        out float height)
    {
        if (text.OnHero)
        {
            height = HeroOutline.LocalHeight(views, own, frame.Art);
            top = HeroOutline.LocalFeet(views, own, frame.Art) - new Vector2(0f, height);
            halfWidth = HeroOutline.HalfWidth;
            return true;
        }

        IReadOnlyList<RemoteEntityView> remotes = views.Terrain.RemoteEntities;
        for (int i = 0; text.TargetNetworkId != 0UL && i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.NetworkId != text.TargetNetworkId)
            {
                continue;
            }

            height = FigureCrown.Height(in r, frame.Art, views);
            top = FigureCrown.Over(in r, frame.Art, views) + new Vector2(0f, FigureCrown.Clearance);
            halfWidth = MathF.Max(HeroOutline.HalfWidth, height * WidthShare);
            return true;
        }

        top = default;
        halfWidth = height = 0f;
        return false;
    }
}
