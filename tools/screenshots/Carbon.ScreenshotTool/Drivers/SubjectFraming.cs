// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Shots;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>Counts what of a capture's subject is framed in the window.</summary>
internal static class SubjectFraming
{
    // The share of the window a monster must be clear of to count as framed: the HUD columns at the sides, above, and the
    // hotbar and chat below.
    private const float SideMargin = 0.25f;
    private const float TopMargin = 0.2f;
    private const float BottomMargin = 0.25f;

    // How far into its wind-up a monster has locked its aim, whatever way it strikes (ADR-158).
    private const float LockedWindup = 0.8f;

    public static int Monsters(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window, bool bossOnly, IReadOnlyList<ushort>? species)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            if (world[i].Kind != EntityKind.Monster || (bossOnly && world[i].Rank != MonsterRank.Boss) || !SubjectName.IsOf(species, world[i].ArchetypeId))
            {
                continue;
            }

            Vector2 screen = worldToScreen(world[i].Position);
            if (screen.X >= window.X * SideMargin && screen.X <= window.X * (1f - SideMargin) &&
                screen.Y >= window.Y * TopMargin && screen.Y <= window.Y * (1f - BottomMargin))
            {
                count++;
            }
        }

        return count;
    }

    public static int Windups(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Monster && world[i].Attack is { Phase: AttackPhase.Windup, PhaseProgress: >= LockedWindup } &&
                screen.X >= window.X * SideMargin && screen.X <= window.X * (1f - SideMargin) &&
                screen.Y >= window.Y * TopMargin && screen.Y <= window.Y * (1f - BottomMargin))
            {
                count++;
            }
        }

        return count;
    }

    // A monster's shot in the air near the hero, who stands in the middle of the window: clear of the body, still in the frame.
    public static int Shots(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            float away = Vector2.Distance(worldToScreen(world[i].Position), window / 2f);
            if (world[i].Kind == EntityKind.Projectile && ShotSide.IsMonsters(world[i].ArchetypeId) &&
                away >= window.Y * 0.08f && away <= window.Y * 0.42f)
            {
                count++;
            }
        }

        return count;
    }

    // A newcomer is taken where it is born, also above the middle of the screen: the boss of an arena stands there.
    public static int Arrivals(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window, bool bossOnly)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Monster && (!bossOnly || world[i].Rank == MonsterRank.Boss) &&
                world[i].VisualEffects.HasFlag(ActorVisualEffectMask.Arriving) &&
                screen.X >= 0f && screen.X <= window.X && screen.Y >= -window.Y && screen.Y <= window.Y)
            {
                count++;
            }
        }

        return count;
    }

    // The other players: the local player is not among the remote entities. Anywhere on screen counts.
    public static int Players(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Player && screen.X >= 0f && screen.X <= window.X && screen.Y >= 0f && screen.Y <= window.Y)
            {
                count++;
            }
        }

        return count;
    }

    // A pet standing at a wounded monster: the shot of a fight with a pet (ADR-104).
    public static int PetFights(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, Vector2 window)
    {
        int fights = 0;
        for (int p = 0; p < world.Count; p++)
        {
            if (world[p].Kind != EntityKind.Pet)
            {
                continue;
            }

            for (int m = 0; m < world.Count; m++)
            {
                RemoteEntityView monster = world[m];
                Vector2 screen = worldToScreen(monster.Position);
                if (monster.Kind == EntityKind.Monster && monster.CurrentHealth < monster.MaxHealth &&
                    Vector2.DistanceSquared(monster.Position, world[p].Position) < 60f * 60f &&
                    screen.X > window.X * SideMargin && screen.X < window.X * (1f - SideMargin) &&
                    screen.Y > window.Y * TopMargin && screen.Y < window.Y * (1f - BottomMargin))
                {
                    fights++;
                }
            }
        }

        return fights;
    }
}
