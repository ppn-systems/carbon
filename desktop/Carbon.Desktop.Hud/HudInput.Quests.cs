// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Quests;

namespace Carbon.Desktop.Hud;

public sealed partial class HudInput
{
    /// <summary>Handles a click while the quest book is open.</summary>
    public bool HandleQuestClick(IWorldReadModel world, IGameplayController controller, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(controller);
        (mousePos, viewportWidth, viewportHeight) = this.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_state.IsVisible || !_state.ShowQuestModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        Graphics.Batching.Common.RectangleF panel = QuestWindowLayout.Panel(viewportWidth, viewportHeight);
        if (!panel.Contains(mousePos) || QuestWindowLayout.Close(in panel).Contains(mousePos))
        {
            _state.ShowQuestModal = false;
            return true;
        }

        ulong npc = _state.QuestNpcNetworkId;
        if (QuestWindowLayout.Primary(in panel).Contains(mousePos))
        {
            if (QuestModalWidget.CanAccept(world))
            {
                _ = controller.TrySendQuestCommand(QuestAction.Accept, npc, tracked: false);
            }
            else if (QuestModalWidget.CanTurnIn(world, npc))
            {
                _ = controller.TrySendQuestCommand(QuestAction.TurnIn, npc, tracked: false);
            }
        }
        else if (QuestWindowLayout.Track(in panel).Contains(mousePos) && world.Quest.Received)
        {
            _ = controller.TrySendQuestCommand(QuestAction.Track, npc, !world.Quest.Tracked);
        }

        return true;
    }
}
