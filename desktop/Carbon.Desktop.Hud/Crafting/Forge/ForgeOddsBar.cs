// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Enhancement;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>
/// The odds of one attempt as one bar with a part for each outcome. Its parts glide to new odds; with Reduce Motion they
/// are there at once.
/// </summary>
internal sealed class ForgeOddsBar
{
    private const float Frequency = 18f;

    private static readonly ColorRgba[] s_colors = [ForgeOutcomeStyle.Success, ForgeOutcomeStyle.NoChange, ForgeOutcomeStyle.Downgrade, ForgeOutcomeStyle.Destroy];

    // Where each of the first three parts ends; the last ends with the bar.
    private readonly UiSpring[] _ends = new UiSpring[ForgeOdds.Outcomes - 1];
    private bool _shown;

    /// <summary>Gets the part of <paramref name="bar"/> outcome <paramref name="index"/> fills; the parts add to the whole bar.</summary>
    internal static RectangleF PartRect(in RectangleF bar, ForgeOdds odds, int index)
    {
        int before = 0;
        for (int i = 0; i < index; i++)
        {
            before += odds[i];
        }

        return Part(in bar, before, before + odds[index]);
    }

    /// <summary>Gets where part <paramref name="index"/> of the first three ends now, in thousandths.</summary>
    internal float End(int index) => _ends[index].Value;

    /// <summary>Carries the parts towards <paramref name="odds"/>.</summary>
    public void Step(ForgeOdds odds, float dt, bool reduceMotion)
    {
        int end = 0;
        for (int i = 0; i < _ends.Length; i++)
        {
            end += odds[i];
            if (!_shown)
            {
                _ends[i] = new UiSpring(end);
            }

            _ = _ends[i].Step(end, dt, reduceMotion, Frequency, 1f);
        }

        _shown = true;
    }

    /// <summary>The next odds are shown where they are, not carried from the last.</summary>
    public void Forget() => _shown = false;

    public void Draw(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF bar, ForgeOdds odds)
    {
        ArgumentNullException.ThrowIfNull(skin);
        float before = 0f;
        for (int i = 0; i < ForgeOdds.Outcomes; i++)
        {
            float end = !_shown ? before + odds[i] : i < _ends.Length ? _ends[i].Value : EnhancementStep.WeightTotal;
            RectangleF part = Part(in bar, before, end);
            if (part.Width > 0f)
            {
                skin.DrawFill(spriteBatch, in part, s_colors[i]);
            }

            before = end;
        }
    }

    private static RectangleF Part(in RectangleF bar, float from, float to)
    {
        float left = MathF.Round(bar.Width * from / EnhancementStep.WeightTotal);
        float right = MathF.Round(bar.Width * to / EnhancementStep.WeightTotal);
        return new RectangleF(bar.X + left, bar.Y, MathF.Max(0f, right - left), bar.Height);
    }
}
