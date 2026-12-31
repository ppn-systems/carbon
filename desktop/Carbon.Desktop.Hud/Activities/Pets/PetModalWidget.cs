// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Activities.Pets;

/// <summary>Draws the pet window (ADR-104) in three passes: skin, figures, words.</summary>
/// <param name="surface">The settings the stage and the moments follow.</param>
/// <param name="time">The clock a knocked out pet's wait is counted down by.</param>
/// <param name="petsFeature">The hero's pets.</param>
/// <param name="combat">Names the monsters a pet was.</param>
/// <param name="inventory">Holds the food in the bag.</param>
internal sealed class PetModalWidget(IHudDisplay surface, TimeProvider time, IPetSession petsFeature, IWorldCombatView combat, IWorldInventoryView inventory)
{
    private readonly PetStagePainter _stage = new(time);
    private readonly PetDetail _detail = new(inventory);
    private readonly PetWords _words = new();

    public PetMoments Moments { get; } = new();

    public void Render(in HudWindowFrame f, PetChoice choice, bool pointerDown)
    {
        PetView pets = petsFeature.View;
        choice.Follow(pets);
        this.Moments.Follow(pets, f.AnimTime);
        int selected = choice.Selected;
        bool any = pets.Slots.Count > 0;
        bool armed = choice.IsReleaseArmed;
        _words.Read(combat, pets, selected);
        _detail.Read(in f, PetChoice.Held(inventory));
        ThingStageStyle style = ThingStageStyle.Of(in f, surface.Settings.Display, surface.QualityInUse);
        PetWindowLayout layout = PetWindowLayout.For(f.ViewportWidth, f.ViewportHeight);
        RectangleF window = layout.Window;
        RectangleF close = layout.Close;

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in window, UiButton.Resolve(in close, f.Mouse, pointerDown));
        PetCells.DrawSkin(in f, in layout, pets, selected);
        PetStagePainter.DrawSkin(in f, in layout);
        if (any)
        {
            _detail.DrawSkin(in f, in layout, pets, selected, this.Moments, in style, armed, pointerDown);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in window);
        PetCells.DrawFigures(in f, in layout, pets);
        if (any)
        {
            _stage.DrawFigure(in f, in layout, pets.Slots[selected], selected, this.Moments, in style);
            _detail.DrawIcons(in f, in layout);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, _words.Title, window.X + UiMetrics.WindowInset, window.Y, window.Width - 80f);
        PetCells.DrawText(in f, in layout, pets, _words);
        if (any)
        {
            _stage.DrawText(in f, in layout, pets.Slots[selected]);
            _detail.DrawText(in f, in layout, pets, selected, _words, this.Moments, in style, armed, pointerDown);
        }
        else
        {
            this.EmptyStable(in f, in layout);
        }

        f.SpriteBatch.End();
    }

    // What there is to do in the game, over as many lines as it takes.
    private void EmptyStable(in HudWindowFrame f, in PetWindowLayout layout)
    {
        RectangleF body = layout.Body;
        string text = GameText.Get("pets.empty");
        float y = body.Y;
        foreach ((int start, int length) in _words.Rows(text, f.Font, body.Width))
        {
            UiText.DrawTruncatedOutlinedString(
                f.SpriteBatch, f.Font, text.AsSpan(start, length), new Vector2(body.X, y), body.Width, UiPalette.TextMuted,
                UiPalette.TextOutline, UiMetrics.CaptionScale);
            y += 18f;
        }
    }
}
