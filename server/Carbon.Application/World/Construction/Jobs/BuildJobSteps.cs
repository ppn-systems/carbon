// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Construction.Materials;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Stamina;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Construction.Jobs;

/// <summary>The tick of every player's construction, deconstruction or repair job. Call under the world lock.</summary>
internal sealed class BuildJobSteps(
    PlayerRegistry players,
    BuildActors actors,
    StaminaService stamina,
    PlayerMaterialSource materials,
    JobWork jobs,
    BuildOrders orders,
    StructureCatalog catalog)
{
    public void Step(float dt)
    {
        float work = catalog.Rules.BuilderWorkPerSecond * dt;
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if (state.IsDead)
            {
                orders.End(state.Build);
                continue;
            }

            if (state.Build.Kind == BuildJobKind.None || !actors.TryCreateForOrder(state, out BuildActor actor))
            {
                continue;
            }

            // ADR-033: building and demolition work pause while exhausted and drain stamina while they progress.
            if (!stamina.CanWork(state))
            {
                continue;
            }

            materials.Bind(state, (state.Build.TileX, state.Build.TileY));
            if (jobs.Advance(state, actor, materials, work))
            {
                stamina.DrainWork(state, dt);
            }
        }
    }
}
