// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Rift;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Contracts.Items;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The quest book (ADR-107): pointer, wheel and focus of the list and the letter.</summary>
public sealed class QuestWindow : HudWindow
{
    // The book is opened anew when it was not drawn for this long.
    private const float ReopenedSeconds = 0.25f;

    private readonly HudSurface _surface;
    private readonly QuestModalWidget _widget = new();
    private readonly AskFirst<string> _skip = new(LeaveConfirm.MaxSeconds);
    private float _drawnAt = float.NegativeInfinity;

    internal QuestWindow(HudSurface surface) => _surface = surface;

    internal override bool TakesPointerOnly => true;

    /// <summary>Gets the NPC the book was opened by talking to; 0 when opened by its key (ADR-107).</summary>
    public ulong NpcNetworkId { get; private set; }

    /// <summary>Closes every window and opens the book.</summary>
    public void Open(ulong npcNetworkId)
    {
        this.Registry.CloseAll();
        this.NpcNetworkId = npcNetworkId;
        this.Registry.Open(this);
    }

    internal TimeProvider Time { get; set; } = TimeProvider.System;

    internal QuestLog Log { get; } = new();

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    internal override void Render(in HudWindowFrame f)
    {
        if (f.AnimTime - _drawnAt > ReopenedSeconds)
        {
            this.Log.Reset();
        }

        _drawnAt = f.AnimTime;
        // The book takes only clicks, so a held scroll bar follows the pointer from here.
        if (f.Mouse is { } held)
        {
            RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
            RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
            _ = this.Log.ScrollBar.HandlePointer(in track, this.Log.Range, held, pressed: false, _surface.State.PointerDown);
        }

        f.DrawScrim(138);
        _widget.Render(in f, this.Log, this.NpcNetworkId, _surface.State.PointerDown, this.IsAskingToSkip(f.World));
    }

    internal bool IsAskingToSkip(IWorldReadModel world) =>
        QuestOffer.CanSkip(world) && _skip.IsAsking(this.Now) && _skip.WasAskedAbout(world.Quests.Catalog[world.Quests.View.Completed].Id);

    // A quest window opened from the quest key stands at no NPC.
    internal override bool StaysOpen(IWorldSession session) => this.NpcNetworkId == 0UL || StationNpcReach.IsWithin(session, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        return QuestWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => QuestWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(IWorldSession session, in HudWindowInput p)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || QuestWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _skip.Reset();
            this.Registry.Close(this);
            return true;
        }

        this.Sync(session, in panel);
        RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
        if (this.Log.ScrollBar.HandlePointer(in track, this.Log.Range, p.Mouse, pressed: true, down: true))
        {
            return true;
        }

        if (this.Log.Rows(QuestWindowLayout.List(in panel)).TryHit(p.Mouse, out int entry))
        {
            this.Log.Choose(entry);
            return true;
        }

        // A finished quest is only read.
        if (!this.ReadsCurrent(session))
        {
            return true;
        }

        ulong npc = this.NpcNetworkId;
        if (QuestWindowLayout.Primary(in panel).Contains(p.Mouse))
        {
            if (QuestOffer.CanAccept(session))
            {
                _ = session.Quests.TrySend(QuestAction.Accept, npc, tracked: false);
            }
            else if (QuestOffer.CanTurnIn(session, npc))
            {
                _ = session.Quests.TrySend(QuestAction.TurnIn, npc, tracked: false);
            }
        }
        else if (QuestWindowLayout.Track(in panel).Contains(p.Mouse))
        {
            _ = session.Quests.TrySend(QuestAction.Track, npc, !session.Quests.View.Tracked);
        }
        else if (QuestOffer.CanSkip(session) && QuestWindowLayout.Skip(in panel).Contains(p.Mouse) &&
            _skip.Press(session.Quests.Catalog[session.Quests.View.Completed].Id, this.Now))
        {
            // The reward is gone for good, so the first press only asked.
            _ = session.Quests.TrySend(QuestAction.Skip, npc, tracked: false);
        }

        return true;
    }

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        this.Sync(session, in panel);
        _ = this.Log.Range.Step(notches);
        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        this.Sync(world, in panel);
        UiRowList rows = this.Log.Rows(QuestWindowLayout.List(in panel));
        for (int i = this.Log.Range.First; i < this.Log.Range.First + rows.Drawn; i++)
        {
            if (!this.Log.Entries[i].IsCaption && rows.TryGetRect(i, out RectangleF row))
            {
                targets.Add(row);
            }
        }

        if (this.ReadsCurrent(world))
        {
            targets.Add(QuestWindowLayout.Primary(in panel));
            targets.Add(QuestWindowLayout.Track(in panel));
            if (QuestOffer.CanSkip(world))
            {
                targets.Add(QuestWindowLayout.Skip(in panel));
            }
        }

        targets.Add(QuestWindowLayout.Close(in panel));
    }

    private bool ReadsCurrent(IWorldReadModel world) => world.Quests.View.Received && this.Log.Chosen == world.Quests.View.Completed && this.Log.Chosen >= 0;

    private void Sync(IWorldReadModel world, in RectangleF panel) =>
        this.Log.Sync(world.Quests.Catalog, world.Quests.View.Received ? world.Quests.View.Completed : 0, QuestWindowLayout.List(in panel));
}
