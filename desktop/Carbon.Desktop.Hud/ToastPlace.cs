// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud;

/// <summary>Where one toast lies under the first one's top, and its slide from where it last showed.</summary>
internal sealed class ToastPlace
{
    private float _from;
    private float _slideAge;
    private bool _placed;

    /// <summary>Gets the message broken onto its lines.</summary>
    public HudTwoLineText Lines { get; } = new();

    /// <summary>Gets the place the toast rests at, below the top of the stack.</summary>
    public float Top { get; private set; }

    public float Height { get; private set; }

    /// <summary>Gets where the toast shows now: between its places while a gap closes.</summary>
    public float ShownTop => _from + ((this.Top - _from) * UiMotion.EaseOutCubic(_slideAge / ToastFeedWidget.EnterSeconds));

    /// <summary>Rests the toast at <paramref name="top"/>. A new toast is there at once; another slides from where it shows.</summary>
    public void MoveTo(float top, float height)
    {
        this.Height = height;
        if (!_placed)
        {
            _placed = true;
            _from = top;
            _slideAge = ToastFeedWidget.EnterSeconds;
            this.Top = top;
        }
        else if (top != this.Top)
        {
            _from = this.ShownTop;
            _slideAge = 0f;
            this.Top = top;
        }
    }

    public void Step(float seconds) => _slideAge += seconds;
}
