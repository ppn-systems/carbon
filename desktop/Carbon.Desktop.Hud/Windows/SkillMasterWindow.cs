// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The Skill Master's timed training window (ADR-080).</summary>
public sealed class SkillMasterWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SkillMasterModalWidget _widget = new();
    private readonly TrainingConfirmPopupWidget _confirm = new();
    private float _lastAlpha;

    internal SkillMasterWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.SkillMaster;

    internal override void Render(in HudWindowFrame f)
    {
        // The alpha only falls while the window closes, or when it opens again: the question is not kept past that.
        if (f.TransitionAlpha < _lastAlpha)
        {
            _confirm.Close();
        }

        _lastAlpha = f.TransitionAlpha;
        f.DrawScrim(138);
        Vector2? mouse = _confirm.IsOpen ? null : f.Mouse;
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, f.ViewportWidth, f.ViewportHeight, mouse, _surface.State.PointerDown);
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(f.ViewportWidth, f.ViewportHeight);
        _confirm.DrawOverlay(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, in layout, f.World, f.Mouse, _surface.State.PointerDown);
    }

    /// <summary>Drops the open question on Escape, leaving the window.</summary>
    /// <returns>Whether a question was open.</returns>
    public bool HandleSkillMasterEscape()
    {
        if (!_confirm.IsOpen)
        {
            return false;
        }

        _confirm.Close();
        return true;
    }

    internal override int FocusPage => _confirm.IsOpen ? 1 : 0;

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => SkillMasterModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => SkillMasterModalWidget.ContainsPoint(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        if (_confirm.IsOpen)
        {
            PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(p.ViewportWidth, p.ViewportHeight);
            if (_confirm.HandleClick(p.World, p.Mouse, in layout))
            {
                _ = p.Controller.TrySkillTraining(_surface.State.SkillMasterNpcNetworkId, _confirm.SkillId, _confirm.Operation);
            }

            return true;
        }

        if (SkillMasterModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight) ||
            !SkillMasterModalWidget.ContainsPoint(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            _surface.State.ShowSkillMasterModal = false;
            return true;
        }

        SkillMasterModalWidget.ActionKind action = _widget.TryHandleClick(p.World, p.Mouse, p.ViewportWidth, p.ViewportHeight, out ushort skillId);
        switch (action)
        {
            case SkillMasterModalWidget.ActionKind.StartTraining:
                _ = p.Controller.TrySkillTraining(_surface.State.SkillMasterNpcNetworkId, skillId, SkillTrainingOp.Start);
                return true;
            case SkillMasterModalWidget.ActionKind.SkipWithDiamonds:
                _confirm.Open(SkillTrainingOp.SkipWithDiamonds, skillId);
                return true;
            case SkillMasterModalWidget.ActionKind.CancelTraining:
                _confirm.Open(SkillTrainingOp.Cancel, skillId);
                return true;
            case SkillMasterModalWidget.ActionKind.OpenTomeShop:
                ulong npcId = _surface.State.SkillMasterNpcNetworkId;
                _surface.State.ShowSkillMasterModal = false;
                _ = p.Trading.TryOpen(npcId);
                return true;
            case SkillMasterModalWidget.ActionKind.None:
            default:
                return true;
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(width, height);
        if (_confirm.IsOpen)
        {
            RectangleF popup = TrainingConfirmPopupWidget.GetPopupRect(in layout);
            targets.Add(TrainingConfirmPopupWidget.GetConfirmButtonRect(in popup, layout.Scale));
            targets.Add(TrainingConfirmPopupWidget.GetBackButtonRect(in popup, layout.Scale));
            return;
        }

        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 0));
        targets.Add(ClassSkillsLayout.GetTabRect(in layout, 1));
        for (int i = 0; i < ClassSkillsLayout.MaxRenderedCards; i++)
        {
            targets.Add(ClassSkillsLayout.GetTrainButtonRect(in layout, i));
        }

        targets.Add(SkillMasterModalWidget.GetShopButtonRect(in layout));
        targets.Add(SkillMasterModalWidget.GetCancelButtonRect(in layout));
        targets.Add(SkillMasterModalWidget.GetSkipButtonRect(in layout));
        targets.Add(SkillMasterModalWidget.GetCloseRect(in layout));
    }
}
