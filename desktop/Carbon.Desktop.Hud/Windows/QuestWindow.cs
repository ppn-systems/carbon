// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Quests;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The quest book, also the elder's dialogue (ADR-107).</summary>
public sealed class QuestWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly QuestModalWidget _widget = new();

    internal QuestWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Quests;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, _surface.State.QuestNpcNetworkId, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown);
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        return QuestWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => QuestWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudPointer p)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || QuestWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _surface.State.ShowQuestModal = false;
            return true;
        }

        ulong npc = _surface.State.QuestNpcNetworkId;
        if (QuestWindowLayout.Primary(in panel).Contains(p.Mouse))
        {
            if (QuestModalWidget.CanAccept(p.World))
            {
                _ = p.Controller.TrySendQuestCommand(QuestAction.Accept, npc, tracked: false);
            }
            else if (QuestModalWidget.CanTurnIn(p.World, npc))
            {
                _ = p.Controller.TrySendQuestCommand(QuestAction.TurnIn, npc, tracked: false);
            }
        }
        else if (QuestWindowLayout.Track(in panel).Contains(p.Mouse) && p.World.Quest.Received)
        {
            _ = p.Controller.TrySendQuestCommand(QuestAction.Track, npc, !p.World.Quest.Tracked);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        targets.Add(QuestWindowLayout.Primary(in panel));
        targets.Add(QuestWindowLayout.Track(in panel));
        targets.Add(QuestWindowLayout.Close(in panel));
    }
}
