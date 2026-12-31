// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Status.Vitals;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Minimap.Travel;

/// <summary>
/// The traveller's cast bar (ADR-187 D5): where the journey leads, how far the preparation is, and how to call it off.
/// </summary>
internal sealed class JourneyBarWidget
{
    private static readonly MeterColors s_waystone = new(new(96, 214, 236), new(34, 150, 184), new(20, 96, 128), new(212, 248, 255));
    private static readonly MeterColors s_recall = new(new(190, 140, 250), new(132, 80, 208), new(88, 52, 144), new(232, 212, 255));
    private static readonly MeterColors s_balloon = new(new(250, 190, 96), new(206, 134, 44), new(142, 88, 30), new(255, 232, 188));

    private readonly CachedText _title = new();
    private uint _serial;
    private float _since;

    /// <summary>Draws the bar's frame and fill.</summary>
    public void DrawGeometry(GeometryBatch batch, in JourneyView journey, int viewportWidth, int viewportHeight, float time)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!this.TryProgress(in journey, time, out float progress))
        {
            return;
        }

        RectangleF rect = HudBarLayout.GetJourneyBarRect(viewportWidth, viewportHeight);
        MeterColors colors = journey.Kind switch
        {
            JourneyKind.Balloon => s_balloon,
            JourneyKind.Recall => s_recall,
            JourneyKind.Waystone or _ => s_waystone,
        };
        MeterPainter.Draw(batch, in rect, progress, progress, default, in colors, 0f, MeterPainter.Rim);
    }

    /// <summary>Draws the goal's name on the bar and the way to call the journey off under it.</summary>
    public void DrawText(
        SpriteBatch spriteBatch, BitmapFont font, ITravelSession travel, int viewportWidth, int viewportHeight, float time)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(travel);
        JourneyView journey = travel.Journey;
        if (!this.TryProgress(in journey, time, out _))
        {
            return;
        }

        RectangleF rect = HudBarLayout.GetJourneyBarRect(viewportWidth, viewportHeight);
        string title = _title.Format("journey.to", new TextArg("goal", GoalName(travel, in journey)));
        UiText.DrawCenteredText(spriteBatch, font, title, rect, UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        RectangleF hint = new(rect.X, rect.Bottom + 3f, rect.Width, rect.Height);
        UiText.DrawCenteredText(
            spriteBatch, font, GameText.Get("journey.move_to_cancel"), hint, UiPalette.TextWarm, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private static string GoalName(ITravelSession travel, in JourneyView journey)
    {
        switch (journey.Goal)
        {
            case JourneyGoal.Skyhaven:
                return GameText.Get("journey.goal.skyhaven");
            case JourneyGoal.Overworld:
                return GameText.Get("journey.goal.overworld");
            case JourneyGoal.HomeBed:
                return GameText.Get("journey.goal.home_bed");
            case JourneyGoal.Waystone:
                ReadOnlySpan<WaystoneDestinationView> listed = travel.Waystones.Entries;
                for (int i = 0; i < listed.Length; i++)
                {
                    if (listed[i].Id == journey.GoalId && listed[i].Name.Length > 0)
                    {
                        return listed[i].Name;
                    }
                }

                return GameText.Get("journey.goal.waystone");
            case JourneyGoal.Home:
            default:
                return GameText.Get("journey.goal.home");
        }
    }

    // The bar counts from the first frame that shows this preparation.
    private bool TryProgress(in JourneyView journey, float time, out float progress)
    {
        if (!journey.Preparing || journey.Milliseconds == 0U)
        {
            progress = 0f;
            return false;
        }

        if (journey.Serial != _serial || time < _since)
        {
            _serial = journey.Serial;
            _since = time;
        }

        progress = Math.Clamp((time - _since) * 1000f / journey.Milliseconds, 0f, 1f);
        return true;
    }
}
