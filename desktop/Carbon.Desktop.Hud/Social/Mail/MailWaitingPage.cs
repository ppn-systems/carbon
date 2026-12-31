// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>
/// The pane while there is no page to read: a great envelope on a stage with one line, or the seal of the letter just
/// chosen breaking. With Reduce Motion the flap does not travel: the sealed letter fades into the open one.
/// </summary>
internal sealed class MailWaitingPage
{
    private const float EnvelopeWidth = 98f;
    private const float FlapStart = 0.3f;

    public static void DrawSkin(in HudWindowFrame f, in MailLayout layout) => ThingStage.DrawWell(f.SpriteBatch, f.Skin, layout.Stage);

    public static void DrawEnvelope(in HudWindowFrame f, in MailLayout layout, MailViewState view, bool sealedShown, bool parcel)
    {
        Vector2 center = new(layout.Stage.Center.X, layout.Stage.Y + MathF.Round(layout.Stage.Height * 0.58f));
        ThingStage.DrawLight(
            f.Geometry, layout.Stage, center, EnvelopeWidth, default, 0f, f.Quality, strength: 1.6f, shadowShare: 0.42f);
        float opening = view.Moments.IsOpening(view.Selected) ? view.Moments.Opening(f.AnimTime) : -1f;
        if (opening < 0f)
        {
            EnvelopeGlyph.Draw(f.Geometry, center, EnvelopeWidth, sealedShown ? 0f : 1f, parcel);
        }
        else if (f.ReduceMotion)
        {
            EnvelopeGlyph.Draw(f.Geometry, center, EnvelopeWidth, 0f, parcel, 1f - opening);
            EnvelopeGlyph.Draw(f.Geometry, center, EnvelopeWidth, 1f, parcel, opening);
        }
        else
        {
            float flap = Math.Clamp((opening - FlapStart) / (1f - FlapStart), 0f, 1f);
            EnvelopeGlyph.Draw(f.Geometry, center, EnvelopeWidth, flap, parcel);
        }
    }

    public static void DrawText(in HudWindowFrame f, in MailLayout layout, MailViewState view) =>
        MailWords.Center(in f, view.Labels.Waiting, layout.StageLine, UiPalette.TextPrimary);
}
