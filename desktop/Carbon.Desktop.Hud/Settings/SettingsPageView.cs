// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Settings;

/// <summary>
/// One page of the settings window: its rows and their hit test, its keyboard stops and its drawing. Positions are given
/// from the panel's origin, which <see cref="SettingsModalLayout.Frame"/> puts by page.
/// </summary>
internal abstract class SettingsPageView : IFocusSlider
{
    /// <summary>Gets which page this is.</summary>
    public abstract SettingsPage Id { get; }

    /// <summary>Gets the localization key of its heading.</summary>
    public abstract string HeadingKey { get; }

    /// <summary>Gets or sets where the page is shown.</summary>
    public SettingsModalContext Context { get; set; }

    /// <summary>Gets whether the page has a Done button under its rows.</summary>
    public virtual bool HasDone => true;

    /// <summary>Gets how large its heading stands where the window draws none of its own.</summary>
    public virtual float TitleScale => 1.15f;

    /// <summary>Gets whether the page walks its own focus, so a window adds no stops.</summary>
    public virtual bool MovesOwnFocus => false;

    /// <summary>Gets whether a question stands over the page and takes every click.</summary>
    public virtual bool IsAsking => false;

    /// <summary>Gives a click to the question over the page.</summary>
    public virtual SettingsModalAction AnswerQuestion(Vector2 point, int viewportWidth, int viewportHeight) => SettingsModalAction.None;

    /// <summary>Puts the question away unanswered; <see langword="false"/> when none stood.</summary>
    public virtual bool DismissQuestion() => false;

    /// <summary>Draws the question over the page, in the text pass.</summary>
    public virtual void DrawQuestion(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, int viewportWidth, int viewportHeight, Vector2? mouse)
    {
    }

    /// <summary>Gets where the panel of this page stands.</summary>
    public RectangleF Panel(int viewportWidth, int viewportHeight)
    {
        (float ox, float oy, float width, float height) =
            SettingsModalLayout.Frame(this.Id, viewportWidth, viewportHeight, this.Context.IsOwnWorld);
        return new RectangleF(ox, oy, width, height);
    }

    /// <summary>Gets the kind of the Done button.</summary>
    public virtual UiButtonKind DoneKind => UiButtonKind.Primary;

    /// <summary>Gets the keyboard stops a menu walks itself: each row, then Done.</summary>
    public virtual int FocusCount => 0;

    /// <summary>Gets the rectangle of row <paramref name="index"/> of <see cref="FocusCount"/>, Done left out.</summary>
    public virtual RectangleF RowRect(int index, float ox, float oy) => default;

    /// <summary>Gets whether keyboard stop <paramref name="index"/> is a volume slider.</summary>
    public virtual bool IsSliderStop(int index) => false;

    /// <summary>
    /// Gives an editing key to keyboard stop <paramref name="index"/>: Left and Right move a slider a step and save.
    /// <see langword="true"/> when something changed.
    /// </summary>
    public virtual bool TakeKey(int index, EditingKey key) => false;

    /// <summary>Adds the stops of the page's rows for a window that walks them over a world.</summary>
    public virtual void CollectStops(HudFocusTargets targets, float ox, float oy)
    {
    }

    /// <summary>Takes a click inside the panel that was not Done or the close cross.</summary>
    public abstract SettingsModalAction Click(Vector2 point, float ox, float oy);

    /// <summary>Draws the skin of the page.</summary>
    public abstract void DrawSkin(in SettingsSkinPass pass, float ox, float oy);

    /// <summary>Draws the geometry of the page.</summary>
    public virtual void DrawGeometry(in SettingsGeometryPass pass, float ox, float oy)
    {
    }

    /// <summary>Draws the words of the page.</summary>
    public abstract void DrawText(SpriteBatch spriteBatch, BitmapFont font, float ox, float oy);

    /// <summary>Called when the page comes up.</summary>
    public virtual void Enter()
    {
    }

    /// <summary>Called when the page is left, whichever way: drops what was half done.</summary>
    public virtual void Leave()
    {
    }
}
