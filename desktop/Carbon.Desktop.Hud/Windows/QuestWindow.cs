// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Rift;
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
    private readonly AskFirst<string> _skip = new(LeaveConfirm.MaxSeconds);

    internal QuestWindow(HudSurface surface) => _surface = surface;

    /// <summary>Gets or sets the clock the skip question is timed by.</summary>
    internal TimeProvider Time { get; set; } = TimeProvider.System;

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    internal override HudModalKind Kind => HudModalKind.Quests;

    internal override void Render(in HudWindowFrame f)
    {
        f.DrawScrim(138);
        _widget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Font, f.ScreenProj, f.World, _surface.State.QuestNpcNetworkId, f.ViewportWidth, f.ViewportHeight, f.Mouse, _surface.State.PointerDown, this.IsAskingToSkip(f.World));
    }

    /// <summary>Gets whether the book is asking about the quest it shows.</summary>
    internal bool IsAskingToSkip(IWorldReadModel world) =>
        QuestModalWidget.CanSkip(world) && _skip.IsAsking(this.Now) && _skip.WasAskedAbout(world.Quests[world.Quest.Completed].Id);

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
            _skip.Reset();
            _surface.State.ShowQuestModal = false;
            return true;
        }

        ulong npc = _surface.State.QuestNpcNetworkId;
        bool canSkip = QuestModalWidget.CanSkip(p.World);
        if (QuestWindowLayout.Primary(in panel, canSkip).Contains(p.Mouse))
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
        else if (QuestWindowLayout.Track(in panel, canSkip).Contains(p.Mouse) && p.World.Quest.Received)
        {
            _ = p.Controller.TrySendQuestCommand(QuestAction.Track, npc, !p.World.Quest.Tracked);
        }
        else if (canSkip && QuestWindowLayout.Skip(in panel).Contains(p.Mouse) && _skip.Press(p.World.Quests[p.World.Quest.Completed].Id, this.Now))
        {
            // The reward is gone for good, so the first press only asked.
            _ = p.Controller.TrySendQuestCommand(QuestAction.Skip, npc, tracked: false);
        }

        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        bool canSkip = QuestModalWidget.CanSkip(world);
        targets.Add(QuestWindowLayout.Primary(in panel, canSkip));
        targets.Add(QuestWindowLayout.Track(in panel, canSkip));
        if (canSkip)
        {
            targets.Add(QuestWindowLayout.Skip(in panel));
        }

        targets.Add(QuestWindowLayout.Close(in panel));
    }
}
