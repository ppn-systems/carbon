// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>Draws what the Skill Master can do on the page: train the next rank, or finish and stop the training.</summary>
internal sealed class TrainingFootView
{
    private readonly DerivedTextCache _names = new("skill.", ".name");
    private readonly CachedText _busy = new();
    private readonly CachedLabel<(int Diamonds, int Language)> _skip = new();

    public void DrawSkin(in HudWindowFrame f, in SkillWindowLayout layout, TrainingOffer offer, bool pointerDown)
    {
        if (offer.Drilling)
        {
            this.Button(in f, layout.SkipButton, UiButtonKind.Primary, offer.Drill.CanPay, pointerDown);
            this.Button(in f, layout.CancelButton, UiButtonKind.Secondary, true, pointerDown);
        }
        else if (offer.Offered)
        {
            this.Button(in f, layout.TrainButton, UiButtonKind.Primary, offer.CanTrain, pointerDown);
        }
    }

    public void DrawText(in HudWindowFrame f, in SkillWindowLayout layout, TrainingOffer offer, SkillBook book)
    {
        if (offer.Drilling)
        {
            string skip = _skip.Get(
                (offer.Drill.Diamonds, GameText.Current.Version),
                static k => GameText.Format("skill_master.skip_btn", new TextArg("diamonds", k.Diamonds)));
            RectangleF skipRect = layout.SkipButton;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, skip, in skipRect, offer.Drill.CanPay ? UiButtonState.Normal : UiButtonState.Disabled);
            RectangleF cancel = layout.CancelButton;
            UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("skill_master.cancel_btn"), in cancel, UiButtonState.Normal);
            return;
        }

        if (!offer.Offered)
        {
            return;
        }

        RectangleF train = layout.TrainButton;
        UiButton.DrawLabel(f.SpriteBatch, f.Font, GameText.Get("skill_master.train_btn"), in train, offer.CanTrain ? UiButtonState.Normal : UiButtonState.Disabled);
        string reason = offer.Block switch
        {
            TrainingBlock.Busy when book.Find(offer.Drill.SkillId) is { } busy =>
                _busy.Format("hud.skills.why_drilling", new TextArg("name", _names.Text(busy.Code, busy.DisplayName))),
            TrainingBlock.Power => GameText.Get("hud.skills.why_power"),
            TrainingBlock.Potential => GameText.Get("hud.skills.why_potential"),
            TrainingBlock.None or TrainingBlock.Busy or _ => string.Empty,
        };
        RectangleF room = layout.Reason;
        UiText.DrawTruncatedOutlinedString(
            f.SpriteBatch, f.Font, reason, new Vector2(room.X, room.Y + 7f), room.Width, UiPalette.DangerText, UiPalette.TextOutline, UiMetrics.BodyScale);
    }

    private void Button(in HudWindowFrame f, RectangleF rect, UiButtonKind kind, bool enabled, bool pointerDown) =>
        UiButton.Draw(f.SpriteBatch, f.Skin, in rect, kind, UiButton.Resolve(in rect, f.Mouse, pointerDown, enabled));
}
