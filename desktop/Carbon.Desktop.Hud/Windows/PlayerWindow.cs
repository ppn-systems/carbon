// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The unified tabbed player window.</summary>
public sealed class PlayerWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly HudPlayerTab[] _tabs; // indexed by PlayerModalTab

    internal PlayerWindow(HudSurface surface, params HudPlayerTab[] tabs)
    {
        _surface = surface;
        _tabs = tabs;
    }

    internal override HudModalKind Kind => HudModalKind.Player;

    internal override int FocusPage => ((int)_surface.State.ActivePlayerTab << 4) | this.Active.FocusPage;

    private HudPlayerTab Active => _tabs[(int)_surface.State.ActivePlayerTab];

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        this.Active.Render(in f);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => this.Active.HitCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => this.Active.Contains(mouse, width, height);

    internal override TextFieldBuffer? TextField => this.Active.TextField;

    internal override bool HandlePointer(in HudPointer p) => this.Active.HandlePointer(in p);

    internal override bool HandleWheel(in HudPointer p, int notches) => this.Active.HandleWheel(in p, notches);

    internal override void HandleDrag(in HudPointer p) => this.Active.HandleDrag(in p);

    internal override void HandleConfirm(in HudPointer p) => this.Active.HandleConfirm(in p);

    internal override void CycleTextFields() => this.Active.CycleTextFields();

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height) =>
        this.Active.CollectFocus(targets, world, width, height);
}
