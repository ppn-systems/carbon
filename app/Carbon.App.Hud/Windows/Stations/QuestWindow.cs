// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Activities.Rift;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Common.Labels;
using Carbon.App.Hud.Elements;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.App.Ui.Controls;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Windows.Stations;

/// <summary>
/// The quest book (ADR-107): pointer, wheel, keys and focus of the list, the letter, and the scenes and questions of the
/// story (ADR-223). A hand-in is sent only after its scene and its question are done.
/// </summary>
public sealed class QuestWindow : InGameWindow
{
    private readonly HudSurface _surface;
    private readonly QuestModalWidget _widget;
    private readonly QuestSubjects _subjects = new();
    private readonly AskFirst<string> _skip = new(LeaveConfirm.MaxSeconds);

    private readonly IQuestSession _quests;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldInventoryView _inventory;
    private readonly IWorldCombatView _combat;

    private (string Quest, QuestAnswers Answers, int Version) _replayOf;
    private bool _replayable;
    private bool _opening;
    private bool _openingSeen;

    // The last hand-in of the chain was asked for, and its ending has not been told yet.
    private bool _endingDue;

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

    /// <summary>Gets the scene or question on the card.</summary>
    internal QuestStory Story => _widget.Story;

    /// <summary>Gets the words of the card that scroll.</summary>
    internal QuestProse Prose => _widget.Prose;

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    internal override void OnOpened()
    {
        this.Log.Reset();
        this.HandIn.Reset();
        this.Story.End();
        _opening = true;
        _endingDue = false;
    }

    // Closing chooses nothing and sends nothing.
    internal override void OnClosed() => _opening = false;

    internal override void OnFadeEnded() => this.Story.End();

    internal override int FocusPage => this.Story.Running ? ((int)this.Story.Step << 16) + this.Story.PageNumber + 1 : 0;

    internal override void Render(in WindowFrame f)
    {
        QuestView view = _quests.View;
        this.HandIn.Follow(view.Received ? view.Completed : 0, f.AnimTime);
        this.Log.Hold(this.HandIn.Shown);

        // A closing book keeps the page it showed until it has gone.
        if (this.IsOpen)
        {
            this.Follow();
            this.TellEndingWhenDue();
        }

        // The book takes only clicks, so a held scroll bar follows the pointer from here.
        RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        if (f.Mouse is { } held)
        {
            RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
            _ = this.Log.ScrollBar.HandlePointer(in track, this.Log.Range, held, pressed: false, _surface.State.PointerDown);
            RectangleF words = QuestProse.Track(this.BodyOf(in panel));
            _ = this.Prose.ScrollBar.HandlePointer(in words, this.Prose.Range, held, pressed: false, _surface.State.PointerDown);
        }

        f.DrawScrim(138);
        QuestPage? page = this.PageOf(in f);
        _widget.Render(in f, this.Log, this.NpcNetworkId, _surface.State.PointerDown, in page);
    }

    // Once a frame and before every press: ends a story the hero walked or was struck out of, and opens the one the book
    // starts with.
    private void Follow()
    {
        QuestView view = _quests.View;
        if (!view.Received)
        {
            // Another visit: the opening is due again.
            _openingSeen = false;
            this.Story.End();
            return;
        }

        this.Story.Watch(_terrain.LocalPlayerInterpolatedPosition, _combat.LocalPlayerHealth);
        if (this.Story.Running && this.Story.Occasion == QuestStoryOccasion.HandIn && this.Story.Index != view.Completed)
        {
            this.Story.End();
        }

        if (!_opening)
        {
            return;
        }

        _opening = false;
        if (view.Completed == 0 && !_openingSeen)
        {
            _openingSeen = this.Read(QuestScenes.Opening, null, 0);
        }
    }

    // Right after the last hand-in (ADR-223 D6): once the server has counted it and its stamped letter has had its moment.
    private void TellEndingWhenDue()
    {
        QuestView view = _quests.View;
        if (_endingDue && this.HandIn.Shown is null && view.Received && QuestChainRules.IsOver(_quests.Catalog, view.Completed))
        {
            _endingDue = false;
            _ = this.Read(QuestScenes.Ending, null, view.Completed);
        }
    }

    private bool Read(string scene, QuestDefinition? quest, int index)
    {
        QuestAnswers answers = _quests.View.Answers;
        return this.Story.Tell(
            QuestScenes.Read(scene, in answers), QuestStoryOccasion.Reading, quest, index, in answers,
            _terrain.LocalPlayerInterpolatedPosition, _combat.LocalPlayerHealth);
    }

    // What the page is about: the quest that is read, with its buttons when it is the one the player is on.
    private QuestPage? PageOf(in WindowFrame f)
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
        bool current = chosen == view.Completed;
        return new QuestPage(
            quest, current, this.NpcNetworkId, _surface.State.PointerDown, this.IsAskingToSkip(_quests), style, finished,
            _subjects.Of(_combat, _inventory, quest), QuestScenes.ArchetypeOf(quest.Speaker), this.HeroLevel(),
            current && QuestOffer.CanTurnIn(_terrain, _quests, this.NpcNetworkId), !current && this.CanReplay(quest));
    }

    private int HeroLevel() => _combat.Progression?.Current?.StagePower.GetEquivalentStage(_combat.LocalPlayerPower) ?? 0;

    // What a finished quest has to read again: its scene, and from the last of the chain the ending (ADR-223 D6).
    private string ReplaySceneOf(QuestDefinition quest)
    {
        QuestCatalog quests = _quests.Catalog;
        return quest.Id == quests[^1].Id ? QuestScenes.Ending : quest.Scene;
    }

    // Whether that has words, found again only when what picks them changes.
    private bool CanReplay(QuestDefinition quest)
    {
        string scene = this.ReplaySceneOf(quest);
        if (scene.Length == 0 || this.HandIn.Shown is not null)
        {
            return false;
        }

        (string, QuestAnswers, int) of = (quest.Id, _quests.View.Answers, GameText.Current.Version);
        if (_replayOf != of)
        {
            _replayOf = of;
            _replayable = QuestScenes.Read(scene, _quests.View.Answers).Count > 0;
        }

        return _replayable;
    }

    // Enter without a focused control turns the page of a scene, or ends the moment, as a click does. A question has no
    // default: a choice is not made by Enter alone.
    internal override bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        bool scene = this.Story.Step == QuestStoryStep.Scene;
        point = scene ? QuestWindowLayout.Primary(in panel).Center : panel.Center;
        return scene || this.HandIn.Shown is not null;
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

    // The drop key passes over the rest of a scene.
    internal override void HandleInput(in WindowInput input)
    {
        if (input.Drop && this.Story.Step == QuestStoryStep.Scene)
        {
            this.Follow();
            if (this.Story.Step == QuestStoryStep.Scene)
            {
                this.EndScene();
            }

            return;
        }

        base.HandleInput(in input);
    }

    internal override bool HandlePointer(in WindowInput p)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        if (!panel.Contains(p.Mouse) || QuestWindowLayout.Close(in panel).Contains(p.Mouse))
        {
            _skip.Reset();
            this.Story.End();
            this.Registry.Close(this);
            return true;
        }

        bool told = this.Story.Running;
        this.Follow();
        if (told || this.Story.Running)
        {
            // A story that ended under the pointer takes the press with it: it was aimed at what is gone.
            if (this.Story.Running)
            {
                this.PressStory(in panel, p.Mouse);
            }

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

        if (ending || this.PressWords(in panel, p.Mouse))
        {
            return true;
        }

        // A finished quest is only read, and what it has to read again.
        if (!this.ReadsCurrent(_quests))
        {
            if (this.ReplayedQuest() is { } replayed && QuestWindowLayout.Replay(in panel).Contains(p.Mouse))
            {
                _ = this.Read(this.ReplaySceneOf(replayed), replayed, this.Log.Chosen);
            }

            return true;
        }

        if (QuestWindowLayout.Primary(in panel).Contains(p.Mouse))
        {
            if (QuestOffer.CanAccept(_quests))
            {
                _ = _quests.TryAccept();
            }
            else if (QuestOffer.CanTurnIn(_terrain, _quests, this.NpcNetworkId))
            {
                this.BeginHandIn();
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

    private void PressStory(in RectangleF panel, Vector2 mouse)
    {
        if (this.PressWords(in panel, mouse))
        {
            return;
        }

        if (this.Story.Step == QuestStoryStep.Scene)
        {
            if (QuestWindowLayout.Primary(in panel).Contains(mouse))
            {
                if (!this.Story.Turn())
                {
                    this.EndScene();
                }
            }
            else if (QuestWindowLayout.Skip(in panel).Contains(mouse))
            {
                this.EndScene();
            }

            return;
        }

        for (byte i = 0; i < QuestAnswers.Options; i++)
        {
            if (QuestWindowLayout.Option(in panel, i).Contains(mouse))
            {
                this.Story.Pick((byte)(i + 1));
                return;
            }
        }

        // The pick is asked once more: only the second press sends it.
        if (this.Story.Picked == 0)
        {
            return;
        }

        if (QuestWindowLayout.Primary(in panel).Contains(mouse))
        {
            byte answer = this.Story.Picked;
            this.Story.End();
            this.Send(answer);
        }
        else if (QuestWindowLayout.Skip(in panel).Contains(mouse))
        {
            this.Story.Pick(0);
        }
    }

    // The scene of the quest first, then the question of its choice, then the hand-in.
    private void BeginHandIn()
    {
        QuestView view = _quests.View;
        QuestDefinition quest = _quests.Catalog[view.Completed];
        QuestAnswers answers = view.Answers;
        if (quest.Scene.Length > 0 && this.Story.Tell(
            QuestScenes.Read(quest.Scene, in answers), QuestStoryOccasion.HandIn, quest, view.Completed, in answers,
            _terrain.LocalPlayerInterpolatedPosition, _combat.LocalPlayerHealth))
        {
            return;
        }

        this.AskOrSend(quest);
    }

    private void EndScene()
    {
        QuestDefinition? quest = this.Story.Occasion == QuestStoryOccasion.HandIn ? this.Story.Quest : null;
        this.Story.End();
        if (quest is not null)
        {
            this.AskOrSend(quest);
        }
    }

    private void AskOrSend(QuestDefinition quest)
    {
        QuestView view = _quests.View;
        QuestAnswers answers = view.Answers;
        if (QuestChoiceRules.IsDue(quest, in answers))
        {
            this.Story.Ask(quest, view.Completed, in answers, _terrain.LocalPlayerInterpolatedPosition, _combat.LocalPlayerHealth);
        }
        else
        {
            this.Send(QuestAnswers.NotAnswered);
        }
    }

    private void Send(byte answer)
    {
        // The hero may have moved or emptied the bag while the story was told.
        if (!QuestOffer.CanTurnIn(_terrain, _quests, this.NpcNetworkId))
        {
            return;
        }

        // Read before the send: the answer moves the count past the quest that was asked about.
        int completed = _quests.View.Completed;
        if (_quests.TryTurnIn(this.NpcNetworkId, answer))
        {
            this.HandIn.Asked(completed);
            _endingDue = completed == _quests.Catalog.Count - 1;
        }
    }

    // A press on the words shows more of them.
    private bool PressWords(in RectangleF panel, Vector2 mouse)
    {
        if (!this.Prose.Range.IsScrollable)
        {
            return false;
        }

        RectangleF body = this.BodyOf(in panel);
        RectangleF track = QuestProse.Track(in body);
        if (this.Prose.ScrollBar.HandlePointer(in track, this.Prose.Range, mouse, pressed: true, down: true))
        {
            return true;
        }

        if (!body.Contains(mouse))
        {
            return false;
        }

        this.Prose.Page();
        return true;
    }

    // Where the words that scroll are on the card as it is now.
    internal RectangleF BodyOf(in RectangleF panel)
    {
        if (this.Story.Step == QuestStoryStep.Question)
        {
            return QuestStoryView.AskBody(QuestWindowLayout.Ask(in panel));
        }

        if (this.Story.Step == QuestStoryStep.Scene)
        {
            QuestScenePage page = this.Story.Page;
            return QuestStoryView.SceneBody(in panel, in page);
        }

        int chosen = this.Log.Chosen;
        bool speaker = chosen >= 0 && chosen < _quests.Catalog.Count && QuestScenes.ArchetypeOf(_quests.Catalog[chosen].Speaker) != 0;
        return QuestWindowLayout.Body(in panel, speaker);
    }

    private QuestDefinition? ReplayedQuest()
    {
        int chosen = this.Log.Chosen;
        return _quests.View.Received && chosen >= 0 && chosen < _quests.Catalog.Count && this.CanReplay(_quests.Catalog[chosen])
            ? _quests.Catalog[chosen]
            : null;
    }

    internal override bool HandleWheel(in WindowInput p, int notches)
    {
        RectangleF panel = QuestWindowLayout.Panel(p.ViewportWidth, p.ViewportHeight);
        this.Follow();
        this.Sync(_quests, in panel);
        if (this.Story.Running || (this.Prose.Range.IsScrollable && QuestWindowLayout.Card(in panel).Contains(p.Mouse)))
        {
            _ = this.Prose.Range.Step(notches);
        }
        else
        {
            _ = this.Log.Range.Step(notches);
        }

        return true;
    }

    internal override void CollectFocus(FocusTargets targets, int width, int height)
    {
        RectangleF panel = QuestWindowLayout.Panel(width, height);
        this.Follow();
        this.Sync(_quests, in panel);
        if (this.Story.Step == QuestStoryStep.Scene)
        {
            targets.Add(QuestWindowLayout.Primary(in panel));
            targets.Add(QuestWindowLayout.Skip(in panel));
        }
        else if (this.Story.Step == QuestStoryStep.Question)
        {
            for (int i = 0; i < QuestAnswers.Options; i++)
            {
                targets.Add(QuestWindowLayout.Option(in panel, i));
            }

            if (this.Story.Picked != 0)
            {
                targets.Add(QuestWindowLayout.Primary(in panel));
                targets.Add(QuestWindowLayout.Skip(in panel));
            }
        }
        else
        {
            this.CollectLetterFocus(targets, in panel);
        }

        if (this.Prose.Range.IsScrollable)
        {
            targets.Add(this.BodyOf(in panel));
        }

        targets.Add(QuestWindowLayout.Close(in panel));
    }

    private void CollectLetterFocus(FocusTargets targets, in RectangleF panel)
    {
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
        else if (this.ReplayedQuest() is not null)
        {
            targets.Add(QuestWindowLayout.Replay(in panel));
        }
    }

    private bool ReadsCurrent(IQuestSession quests) => quests.View.Received && this.Log.Chosen == quests.View.Completed && this.Log.Chosen >= 0;

    private void Sync(IQuestSession quests, in RectangleF panel) =>
        this.Log.Sync(quests.Catalog, quests.View.Received ? quests.View.Completed : 0, QuestWindowLayout.List(in panel));
}
