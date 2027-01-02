// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>
/// Who hears that a place is free (ADR-205 D6, D7): those who fought are credited with the deed, those near the banner are
/// told. Call under the world lock.
/// </summary>
internal sealed class OutpostFreedNews(
    PlayerRegistry players,
    WorldSimulation simulation,
    PlayerDeeds deeds,
    WorldChatService notices,
    OutpostDocument settings,
    float tileSize)
{
    public void Spread(OutpostPlace place)
    {
        string[] args = [OutpostKinds.Id(place.Site.Kind)];
        float reach = settings.NoticeTiles * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (place.Fighters.Contains(state.SourceCharacter.Id))
            {
                deeds.RecordDeed(state, AchievementDeed.OutpostFreed, (uint)place.Site.Kind);
                deeds.RecordQuestDeed(state, PlayerDeed.Outpost, 0U);
            }

            if (simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, place.Centre) <= reach * reach)
            {
                notices.QueueSystemNoticeLocked(pair.Key, SystemNoticeKind.OutpostFreed, args);
            }
        }
    }
}
