// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;

namespace Carbon.Desktop.Hud.Quests;

/// <summary>
/// The quest book (ADR-107): the list of quests beside the letter of the chosen one. Opened by talking to someone, it is
/// their dialogue and carries their name and portrait.
/// </summary>
internal sealed class QuestModalWidget
{
    private readonly CachedLabel<(int Archetype, int Version)> _heading = new();
    private readonly QuestLogPainter _list = new();
    private readonly QuestLetter _letter = new();

    public void Render(in HudWindowFrame f, QuestLog log, ulong npcNetworkId, bool pointerDown, bool askingToSkip)
    {
        RectangleF panel = QuestWindowLayout.Panel(f.ViewportWidth, f.ViewportHeight);
        QuestView view = f.World.Quest;
        QuestCatalog quests = f.World.Quests;
        log.Sync(quests, view.Received ? view.Completed : 0, QuestWindowLayout.List(in panel));
        int chosen = view.Received ? log.Chosen : -1;
        QuestDefinition? quest = chosen >= 0 ? quests[chosen] : null;
        bool current = chosen == view.Completed;

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        RectangleF close = QuestWindowLayout.Close(in panel);
        UiWindowFrame.Draw(f.SpriteBatch, f.Skin, in panel, UiButton.Resolve(in close, f.Mouse, pointerDown));
        RectangleF card = QuestWindowLayout.Card(in panel);
        UiSurface.DrawCard(f.SpriteBatch, f.Skin, in card);
        if (view.Received)
        {
            QuestLogPainter.DrawSkin(f.SpriteBatch, f.Skin, log, view.Completed, in panel, f.Mouse);
        }

        if (quest is not null)
        {
            _letter.DrawSkin(in f, quest, current, npcNetworkId, in panel, pointerDown);
        }

        f.SpriteBatch.End();

        f.Geometry.Begin(f.ScreenProj);
        UiWindowFrame.DrawCloseGlyph(f.Geometry, in panel);
        if (quest is not null)
        {
            _letter.DrawGeometry(in f, quest, npcNetworkId, in panel);
        }

        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        UiWindowFrame.DrawTitle(f.SpriteBatch, f.Font, this.Heading(in f, npcNetworkId), panel.X + UiMetrics.WindowInset, panel.Y, panel.Width - 80f);
        if (view.Received)
        {
            _list.DrawText(f.SpriteBatch, f.Font, log, System.Math.Min(view.Completed, quests.Count), quests.Count, in panel);
        }

        if (quest is not null)
        {
            _letter.DrawText(in f, quest, current, npcNetworkId, in panel, pointerDown, askingToSkip);
        }
        else
        {
            NineSliceUiSkin.DrawCenteredText(f.SpriteBatch, f.Font, GameText.Get("quest.loading"), in card, UiPalette.TextMuted, UiPalette.TextOutline, UiMetrics.BodyScale);
        }

        f.SpriteBatch.End();
        if (quest is not null)
        {
            _letter.DrawCard(in f, quest, in panel);
        }
    }

    private string Heading(in HudWindowFrame f, ulong npcNetworkId) => _heading.Get(
        (QuestLetter.SpeakerOf(f.World, npcNetworkId), GameText.Current.Version),
        static k => k.Archetype == 0
            ? GameText.Get("quest.book_title")
            : GameText.Get(EntityNameKeys.NpcKey(NpcCatalog.Embedded.GetSpec((ushort)k.Archetype).Name)));
}
