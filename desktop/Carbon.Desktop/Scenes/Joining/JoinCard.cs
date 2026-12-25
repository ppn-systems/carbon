// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>One kind of join card: its title, height, controls, clicks, typed characters and three drawing passes.</summary>
internal abstract class JoinCard
{
    protected JoinCard(JoinState state, JoinCardFrame frame)
    {
        this.State = state ?? throw new ArgumentNullException(nameof(state));
        this.Frame = frame ?? throw new ArgumentNullException(nameof(frame));
    }

    protected JoinState State { get; }

    protected JoinCardFrame Frame { get; }

    protected ServerJoinForm Form => this.State.Display.Form;

    public abstract string Title { get; }

    /// <summary>Gets the height of the card under the server's name.</summary>
    public abstract float ContentHeight { get; }

    /// <summary>Gets what the card's fields hold.</summary>
    public virtual ServerJoinEntry Entry => default;

    /// <summary>Places the controls from <paramref name="y"/> down, in the panel that starts at <paramref name="panelX"/>.</summary>
    public abstract void Place(float panelX, float x, float y, float width);

    /// <summary>Sets what the card's buttons say, once as its step is reached.</summary>
    public virtual void Open()
    {
    }

    public virtual void SyncFocus() => this.Frame.SyncFocus(this.Form.Focus);

    /// <summary>Reads the frame's input, after Back and Tab have had their say.</summary>
    public virtual JoinCardAction Update(in JoinCardInput input) => JoinCardAction.None;

    /// <summary>Gives the card's button its frame and returns whether it was clicked.</summary>
    protected bool UpdatePrimary(in JoinCardInput input, bool showsBusy)
    {
        MenuButton primary = this.Frame.PrimaryButton;
        primary.IsEnabled = !this.State.Busy;
        primary.IsBusy = showsBusy;
        return primary.Update(input.Pointer, input.LeftDown, input.LeftPressed, input.Dt);
    }

    /// <summary>
    /// Sends what a card with fields holds: on a click, on Space on the button, or on an Enter the form takes as a send.
    /// </summary>
    protected JoinCardAction Send(in JoinCardInput input, bool showsBusy, string confirm)
    {
        bool clicked = this.UpdatePrimary(in input, showsBusy);
        if (this.State.Busy)
        {
            return JoinCardAction.None;
        }

        if (clicked || (input.Space && this.Form.Focus == ServerJoinFocus.Submit) ||
            (input.Enter && this.Form.Enter(confirm) == FormEnterOutcome.Submit))
        {
            return JoinCardAction.Submit;
        }

        this.SyncFocus();
        return JoinCardAction.None;
    }

    /// <summary>Says under each field what is wrong or right with it.</summary>
    public virtual void Refresh(bool capsLockOn)
    {
    }

    public virtual void Type(char ch)
    {
    }

    public virtual void Backspace()
    {
    }

    public virtual void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
    }

    public virtual void DrawGeometry(GeometryBatch geometry, BitmapFont font, float elapsed)
    {
    }

    public abstract void DrawTexts(SpriteBatch spriteBatch, BitmapFont font);
}
