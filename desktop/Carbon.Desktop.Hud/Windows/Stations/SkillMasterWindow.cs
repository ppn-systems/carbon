// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Character.Skills;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements;
using Carbon.Progression.Characters;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The Skill Master's timed training window (ADR-080).</summary>
public sealed class SkillMasterWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly SkillMasterModalWidget _widget = new();
    private readonly TrainingQuestion _confirm = new();

    /// <summary>The clock of the double-click guard.</summary>
    internal TimeProvider Time { get; set; } = TimeProvider.System;

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;
    private float _lastAlpha;

    private readonly IWorldCombatView _combat;
    private readonly IWorldEconomyView _economy;
    private readonly ITraderSession _trading;
    private readonly IWorldTerrainView _terrain;

    internal SkillMasterWindow(HudSurface surface,
        IWorldCombatView combat, IWorldEconomyView economy, ITraderSession trading, IWorldTerrainView terrain)
    {
        _surface = surface;
        _combat = combat;
        _economy = economy;
        _trading = trading;
        _terrain = terrain;
    }

    /// <summary>Gets the network id of the Skill Master the window was opened at (ADR-080).</summary>
    public ulong NpcNetworkId { get; private set; }

    /// <summary>Opens the window at <paramref name="npcNetworkId"/>.</summary>
    public void Open(ulong npcNetworkId)
    {
        this.NpcNetworkId = npcNetworkId;
        _widget.Open();
        this.Registry.Open(this);
    }

    internal override bool TakesPointerOnly => true;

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
        HudWindowFrame behind = f with { Mouse = mouse };
        SkillMomentStyle style = SkillMomentStyle.Of(_surface, f.ReduceMotion);
        _widget.Render(in behind, _surface.State.PointerDown, in style);
        _confirm.Draw(in f, _surface.State.PointerDown);
    }

    // The question on top closes before its window.
    internal override bool HandleEscape(IWorldSession session)
    {
        if (!_confirm.IsOpen)
        {
            return false;
        }

        _confirm.Close();
        return true;
    }

    internal override int FocusPage => _confirm.IsOpen ? 1 : 0;

    internal override bool StaysOpen(IWorldSession session) => StationNpcReach.IsWithin(_terrain, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => SkillMasterModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => SkillMasterModalWidget.ContainsPoint(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        if (_confirm.IsOpen)
        {
            if (_confirm.Click(_combat, _economy, p.Mouse, p.ViewportWidth, p.ViewportHeight, this.Now))
            {
                _ = _confirm.Operation == SkillTrainingOp.SkipWithDiamonds
                    ? _combat.Growth.TrySkipSkillTraining(this.NpcNetworkId)
                    : _combat.Growth.TryCancelSkillTraining(this.NpcNetworkId);
            }

            return true;
        }

        if (SkillMasterModalWidget.TryHitTestCloseButton(p.Mouse, p.ViewportWidth, p.ViewportHeight) ||
            !SkillMasterModalWidget.ContainsPoint(p.Mouse, p.ViewportWidth, p.ViewportHeight))
        {
            this.Registry.Close(this);
            return true;
        }

        SkillMasterModalWidget.ActionKind action = _widget.TryHandleClick(_combat, _economy, p.Mouse, p.ViewportWidth, p.ViewportHeight,
            out ushort skillId);
        switch (action)
        {
            case SkillMasterModalWidget.ActionKind.StartTraining:
                _ = _combat.Growth.TryStartSkillTraining(this.NpcNetworkId, skillId);
                return true;
            case SkillMasterModalWidget.ActionKind.SkipWithDiamonds:
                _confirm.Open(SkillTrainingOp.SkipWithDiamonds, skillId, this.Now);
                return true;
            case SkillMasterModalWidget.ActionKind.CancelTraining:
                _confirm.Open(SkillTrainingOp.Cancel, skillId, this.Now);
                return true;
            case SkillMasterModalWidget.ActionKind.OpenTomeShop:
                ulong npcId = this.NpcNetworkId;
                this.Registry.Close(this);
                _ = _trading.TryOpen(npcId);
                return true;
            case SkillMasterModalWidget.ActionKind.None:
            default:
                return true;
        }
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_confirm.IsOpen)
        {
            _confirm.CollectFocus(targets, width, height);
            return;
        }

        _widget.CollectFocus(targets, _combat, _economy, width, height);
    }
}
