// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Activities.Quests;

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
        _letter = new QuestLetter(quests, inventory);
        _footer = new QuestFooter(quests, terrain, inventory, cards);
    }

    private readonly CachedLabel<(int Archetype, int Version)> _heading = new();
    private readonly QuestLogPainter _list = new();
    private readonly QuestStage _stage;
    private readonly QuestLetter _letter;
    private readonly QuestFooter _footer;

    /// <summary>Draws the book: the list, and the page that <paramref name="page"/> describes, or none before the server told.</summary>
    public void Render(in HudWindowFrame f, QuestLog log, ulong npcNetworkId, bool pointerDown, in QuestPage? page)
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

        if (page is { } shown)
        {
            QuestStage.DrawSkin(in f, in stage);
            _letter.DrawSkin(in f, in shown, in panel);
            _footer.DrawSkin(in f, in shown, in panel);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        if (page is { } drawn)
        {
            ThingStageStyle style = drawn.Style;
            _stage.DrawGeometry(in f, in drawn, in stage, in style);
            _letter.DrawGeometry(in f, in drawn, in panel);
            _footer.DrawGeometry(in f, in drawn);
            if (drawn.FinishedSince is { } since)
            {
                QuestStamp.DrawGeometry(in f, in stage, since, in style);
            }
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, this.Heading(npcNetworkId), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 80f);
        if (view.Received)
        {
            _list.DrawText(f.SpriteBatch, f.Font, log, System.Math.Min(view.Completed, quests.Count), quests.Count, in panel);
        }

        if (page is { } written)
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
        if (page is not null)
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
