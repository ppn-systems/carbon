// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Activities.Quests;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The quest book (ADR-107): pointer, wheel and focus of the list and the letter.</summary>
public sealed class QuestWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly QuestModalWidget _widget;
    private readonly QuestSubjects _subjects = new();
    private readonly AskFirst<string> _skip = new(LeaveConfirm.MaxSeconds);

    private readonly IQuestSession _quests;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldCombatView _combat;

    internal QuestWindow(HudSurface surface,
        IQuestSession quests, IWorldTerrainView terrain, IWorldInventoryView inventory, IWorldCombatView combat)
    {
        _combat = combat;
        _inventory = inventory;
        _widget = new QuestModalWidget(quests, terrain, inventory, surface.Cards);
        _surface = surface;
        _quests = quests;
        _terrain = terrain;
    }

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

    /// <summary>Gets the moment of a finished letter.</summary>
    internal QuestHandIn HandIn { get; } = new();

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    internal override void OnOpened()
    {
        this.Log.Reset();
        this.HandIn.Reset();
    }

    internal override void Render(in HudWindowFrame f)
    {
        QuestView view = _quests.View;
        this.HandIn.Follow(view.Received ? view.Completed : 0, f.AnimTime);
        this.Log.Hold(this.HandIn.Shown);

        // The book takes only clicks, so a held scroll bar follows the pointer from here.
        if (f.Mouse is { } held)
        {
            RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
            RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
            _ = this.Log.ScrollBar.HandlePointer(in track, this.Log.Range, held, pressed: false, _surface.State.PointerDown);
        }

        f.DrawScrim(138);
        QuestPage? page = this.PageOf(in f);
        _widget.Render(in f, this.Log, this.NpcNetworkId, _surface.State.PointerDown, in page);
    }

    // What the page is about: the quest that is read, with its buttons when it is the one the player is on.
    private QuestPage? PageOf(in HudWindowFrame f)
    {
        QuestView view = _quests.View;
        QuestCatalog quests = _quests.Catalog;
        RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        this.Sync(_quests, in panel);
        int chosen = view.Received ? this.Log.Chosen : -1;
        if (chosen < 0)
        {
            return null;
        }

        DisplaySettings display = _surface.Settings.Display;
        ThingStageStyle style = ThingStageStyle.Of(in f, display, _surface.QualityInUse);
        float? finished = this.HandIn.Shown is null ? null : this.HandIn.Since;
        QuestDefinition quest = quests[chosen];
        QuestSubject subject = _subjects.Of(_combat, _inventory, quest);
        return new QuestPage(
            quest, chosen == view.Completed, this.NpcNetworkId, _surface.State.PointerDown, this.IsAskingToSkip(_quests), style, finished,
            subject, QuestLetter.Portrayed(QuestOffer.SpeakerOf(_terrain, this.NpcNetworkId), subject));
    }

    // Enter without a focused control ends the moment, as a click does.
    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        point = QuestWindowLayout.Panel(width, height).Center;
        return this.HandIn.Shown is not null;
    }

    internal bool IsAskingToSkip(IQuestSession quests) =>
        QuestOffer.CanSkip(quests) && _skip.IsAsking(this.Now) && _skip.WasAskedAbout(quests.Catalog[quests.View.Completed].Id);

    // A quest window opened from the quest key stands at no NPC.
    internal override bool StaysOpen() => this.NpcNetworkId == 0UL || StationNpcReach.IsWithin(_terrain, this.NpcNetworkId);

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        return QuestWindowLayout.Close(in panel).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => QuestWindowLayout.Contains(mouse, width, height);

    internal override bool HandlePointer(in HudWindowInput p)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || QuestWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _skip.Reset();
            this.Registry.Close(this);
            return true;
        }

        // A click during the moment of a finished letter ends it, and does nothing else but choose a row: the buttons of the
        // next letter were not seen yet.
        bool ending = this.HandIn.Shown is not null;
        this.HandIn.End();
        this.Log.Hold(null);
        this.Sync(_quests, in panel);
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
        if (ending || !this.ReadsCurrent(_quests))
        {
            return true;
        }

        ulong npc = this.NpcNetworkId;
        if (QuestWindowLayout.Primary(in panel).Contains(p.Mouse))
        {
            if (QuestOffer.CanAccept(_quests))
            {
                _ = _quests.TryAccept();
            }
            else if (QuestOffer.CanTurnIn(_terrain, _quests, npc))
            {
                // Read before the send: the answer moves the count past the quest that was asked about.
                int completed = _quests.View.Completed;
                if (_quests.TryTurnIn(npc))
                {
                    this.HandIn.Asked(completed);
                }
            }
        }
        else if (QuestWindowLayout.Track(in panel).Contains(p.Mouse))
        {
            _ = _quests.TryTrack(!_quests.View.Tracked);
        }
        else if (QuestOffer.CanSkip(_quests) && QuestWindowLayout.Skip(in panel).Contains(p.Mouse) &&
            _skip.Press(_quests.Catalog[_quests.View.Completed].Id, this.Now))
        {
            // The reward is gone for good, so the first press only asked.
            this.HandIn.Forget();
            _ = _quests.TrySkip();
        }

        return true;
    }

    internal override bool HandleWheel(in HudWindowInput p, int notches)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        this.Sync(_quests, in panel);
        _ = this.Log.Range.Step(notches);
        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        this.Sync(_quests, in panel);
        UiRowList rows = this.Log.Rows(QuestWindowLayout.List(in panel));
        for (int i = this.Log.Range.First; i < this.Log.Range.First + rows.Drawn; i++)
        {
            if (!this.Log.Entries[i].IsCaption && rows.TryGetRect(i, out RectangleF row))
            {
                targets.Add(row);
            }
        }

        if (this.ReadsCurrent(_quests))
        {
            targets.Add(QuestWindowLayout.Primary(in panel));
            targets.Add(QuestWindowLayout.Track(in panel));
            if (QuestOffer.CanSkip(_quests))
            {
                targets.Add(QuestWindowLayout.Skip(in panel));
            }
        }

        targets.Add(QuestWindowLayout.Close(in panel));
    }

    private bool ReadsCurrent(IQuestSession quests) => quests.View.Received && this.Log.Chosen == quests.View.Completed && this.Log.Chosen >= 0;

    private void Sync(IQuestSession quests, in RectangleF panel) =>
        this.Log.Sync(quests.Catalog, quests.View.Received ? quests.View.Completed : 0, QuestWindowLayout.List(in panel));
}
