// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.App.Ui.Skin;
using Carbon.App.Ui.Skin.Elements;
using Carbon.App.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>
/// The quest book (ADR-107): the list of quests beside the letter of the chosen one. Opened by talking to someone, it is
/// their dialogue and carries their name and portrait.
/// </summary>
internal sealed class QuestModalWidget
{
    private readonly IQuestSession _quests;
    private readonly IWorldTerrainView _terrain;

    internal QuestModalWidget(IQuestSession quests, IWorldTerrainView terrain, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _quests = quests;
        _terrain = terrain;
        _stage = new QuestStage(inventory);
        QuestSpeaker speaker = new();
        _letter = new QuestLetter(quests, inventory, this.Prose, speaker);
        _footer = new QuestFooter(quests, terrain, inventory, cards);
        _story = new QuestStoryView(this.Story, this.Prose, speaker);
    }

    /// <summary>Gets the scene or question on the card; while none runs the card is the letter.</summary>
    public QuestStory Story { get; } = new();

    /// <summary>Gets the words of the card that scroll.</summary>
    public QuestProse Prose { get; } = new();

    private readonly CachedLabel<(int Archetype, int Version)> _heading = new();
    private readonly QuestLogPainter _list = new();
    private readonly QuestStage _stage;
    private readonly QuestLetter _letter;
    private readonly QuestFooter _footer;
    private readonly QuestStoryView _story;

    /// <summary>Draws the book: the list, and the page that <paramref name="page"/> describes, or none before the server told.</summary>
    public void Render(in WindowFrame f, QuestLog log, ulong npcNetworkId, bool pointerDown, in QuestPage? page)
    {
        RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        QuestView view = _quests.View;
        QuestCatalog quests = _quests.Catalog;
        RectangleF stage = QuestWindowLayout.Stage(in panel);

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        RectangleF close = QuestWindowLayout.Close(in panel);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        RectangleF card = QuestWindowLayout.Card(in panel);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in card);
        if (view.Received)
        {
            QuestLogPainter.DrawSkin(f.SpriteBatch, f.Skin, log, view.Completed, in panel, f.Mouse);
        }

        bool telling = this.Story.Running;
        if (page is { } shown)
        {
            if (this.Story.Step != QuestStoryStep.Question)
            {
                QuestStage.DrawSkin(in f, in stage);
            }

            if (telling)
            {
                _story.DrawSkin(in f, in panel, shown.PointerDown);
            }
            else
            {
                _letter.DrawSkin(in f, in shown, in panel);
                _footer.DrawSkin(in f, in shown, in panel);
            }
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        if (page is { } drawn)
        {
            ThingStageStyle style = drawn.Style;
            if (telling)
            {
                if (this.Story.Step == QuestStoryStep.Scene)
                {
                    _stage.DrawGeometry(in f, this.Story.Page.TextKey, _story.Subject, in stage, in style);
                }

                _story.DrawGeometry(in f, in panel);
            }
            else
            {
                _stage.DrawGeometry(in f, drawn.Quest.Id, drawn.Subject, in stage, in style);
                _letter.DrawGeometry(in f, in drawn, in panel);
                _footer.DrawGeometry(in f, in drawn);
                if (drawn.FinishedSince is { } since)
                {
                    QuestStamp.DrawGeometry(in f, in stage, since, in style);
                }
            }
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, this.Heading(npcNetworkId), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 80f);
        if (view.Received)
        {
            _list.DrawText(f.SpriteBatch, f.Font, log, System.Math.Min(view.Completed, quests.Count), quests.Count, in panel);
        }

        if (page is { } told && telling)
        {
            _story.DrawText(in f, in panel, told.PointerDown);
        }
        else if (page is { } written)
        {
            _letter.DrawText(in f, in written, in panel);
            _footer.DrawText(in f, in written, in panel);
            if (written.FinishedSince is { } since)
            {
                ThingStageStyle style = written.Style;
                QuestStamp.DrawText(in f, in stage, since, in style);
            }
        }
        else
        {
            UiText.DrawCenteredText(f.SpriteBatch, f.Font, GameText.Get("quest.loading"), in card, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        f.SpriteBatch.End();
        if (page is not null && !telling)
        {
            _footer.DrawCard(in f);
        }
    }

    private string Heading(ulong npcNetworkId) => _heading.Get(
        (QuestOffer.SpeakerOf(_terrain, npcNetworkId), GameText.Current.Version),
        static k => k.Archetype == 0
            ? GameText.Get("quest.book_title")
            : GameText.Get(EntityNameKeys.NpcKey(NpcCatalog.Embedded.GetSpec((ushort)k.Archetype).Name)));
}
