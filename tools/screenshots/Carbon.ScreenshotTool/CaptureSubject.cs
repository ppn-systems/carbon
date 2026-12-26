// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Maps.Hydrology;

namespace Carbon.ScreenshotTool;

/// <summary>
/// The screenshot tool's subject check (<c>CARBON_CAPTURE_SUBJECT=monster|boss|arrival|arrival_boss|windup|petfight|swim|dive|fallen|companion</c>): holds
/// the automatic capture until a monster (or one far into the wind-up of an attack) or another player is on screen, the player swims or dives, or the player lies
/// fallen in a rift, for at most
/// <see cref="MaxWaitFrames"/> frames (<see cref="MaxFallWaitFrames"/> for a fall), then logs
/// a <c>[Subject]</c> line when the subject was framed, or sets <see cref="Failure"/>: a scenario that no longer frames
/// its subject saves no picture.
/// </summary>
/// <param name="subject">The subject to wait for; empty when the check is off.</param>
internal sealed class CaptureSubject(string subject)
{
    /// <summary>Frames to wait for the subject before capturing anyway.</summary>
    private const int MaxWaitFrames = 900;

    /// <summary>Frames to wait for a fall: the party has to form and the monsters have to win first.</summary>
    private const int MaxFallWaitFrames = 6000;

    /// <summary>
    /// Time the player must have lain before the shot: the pose blends in from the standing one, and the monsters need a
    /// moment to turn to someone else and uncover the body. Well inside the ten seconds before a rift raises it.
    /// </summary>
    private const long FallSettleMs = 2000L;

    private long _fellAtMs;

    /// <summary>Share of the window width on each side a monster must be clear of to count as framed (the HUD columns).</summary>
    private const float SideMargin = 0.25f;

    /// <summary>Share of the window height above a monster must be clear of to count as framed.</summary>
    private const float TopMargin = 0.2f;

    /// <summary>Share of the window height below a monster must be clear of to count as framed (the hotbar and chat).</summary>
    private const float BottomMargin = 0.25f;

    /// <summary>World distance to the nearest monster at which the player stops walking toward it (under five tiles, inside the framed middle of the screen).</summary>
    private const float SteerStopDistance = 150f;

    /// <summary>How far into its wind-up a monster has locked its aim, whatever way it strikes (ADR-158).</summary>
    private const float LockedWindup = 0.8f;

    private readonly string _subject = subject ?? string.Empty;
    private bool _reported;

    /// <summary>Gets why the subject was not framed, or <see langword="null"/>.</summary>
    public string? Failure { get; private set; }

    /// <summary>Returns whether the capture should still wait for the subject on this frame.</summary>
    /// <param name="frame">Frames rendered so far.</param>
    /// <param name="world">The world read model.</param>
    /// <param name="water">The local player's water state.</param>
    /// <param name="worldToScreen">Maps a world position to window pixels.</param>
    /// <param name="width">Window width in pixels.</param>
    /// <param name="height">Window height in pixels.</param>
    /// <param name="playerDead">Whether the player is downed (the death screen would cover the subject).</param>
    /// <param name="playerFallen">Whether the player lies in a rift run waiting to be raised.</param>
    /// <returns><see langword="true"/> while the subject is not framed and the wait has not run out.</returns>
    public bool IsCaptureWaiting(int frame, IReadOnlyList<RemoteEntityView> world, WaterView water, Func<Vector2, Vector2> worldToScreen, int width, int height, bool playerDead = false, bool playerFallen = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(worldToScreen);
        if (_subject.Length == 0 || _reported)
        {
            return false;
        }

        int framed = _subject switch
        {
            "monster" => CountMonstersOnScreen(world, worldToScreen, width, height, bossOnly: false),
            "boss" => CountMonstersOnScreen(world, worldToScreen, width, height, bossOnly: true),
            "arrival" => CountArrivalsOnScreen(world, worldToScreen, width, height, bossOnly: false),
            "arrival_boss" => CountArrivalsOnScreen(world, worldToScreen, width, height, bossOnly: true),
            "windup" => CountWindupsOnScreen(world, worldToScreen, width, height),
            "petfight" => CountPetFightsOnScreen(world, worldToScreen, width, height),
            "companion" => CountPlayersOnScreen(world, worldToScreen, width, height),
            "swim" => water.SwimState == SwimState.Swimming ? 1 : 0,
            "dive" => water.SwimState == SwimState.Diving ? 1 : 0,
            "fallen" => this.HasLain(playerFallen) ? 1 : 0,
            _ => -1,
        };
        if (playerDead)
        {
            _reported = true;
            this.Failure = $"{_subject}: the player died at frame {frame}";
            return false;
        }

        bool longWait = _subject is "fallen" or "arrival_boss";
        if (framed != 0 || frame >= (longWait ? MaxFallWaitFrames : MaxWaitFrames))
        {
            _reported = true;
            if (framed > 0)
            {
                Console.WriteLine($"[Subject] {_subject} framed ({framed}) at frame {frame}");
            }
            else
            {
                this.Failure = framed == 0
                    ? $"{_subject} after {frame} frames (player {water.SwimState})"
                    : $"unknown subject '{_subject}' (use monster, boss, arrival, arrival_boss, windup, petfight, swim, dive, fallen or companion)";
            }

            return false;
        }

        return true;
    }

    private bool HasLain(bool fallen)
    {
        long now = Environment.TickCount64;
        _fellAtMs = !fallen ? 0L : _fellAtMs == 0L ? now : _fellAtMs;
        return fallen && now - _fellAtMs >= FallSettleMs;
    }

    /// <summary>
    /// Steers the player toward the nearest monster in the Area of Interest until it is close (monsters spawn at least
    /// 12 tiles from a player, outside the view); real movement input the server validates. Leaves the move alone for
    /// other subjects, after the capture, or while no monster is known.
    /// </summary>
    /// <param name="move">The move direction from input or <c>CARBON_AUTO_WALK</c>.</param>
    /// <param name="world">The world read model.</param>
    /// <param name="player">The local player's world position.</param>
    /// <returns>The move direction to use this frame.</returns>
    public Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> world, Vector2 player)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (_reported || _subject is not ("monster" or "windup" or "petfight"))
        {
            return move;
        }

        float best = float.MaxValue;
        Vector2 target = default;
        for (int i = 0; i < world.Count; i++)
        {
            float distance = Vector2.DistanceSquared(world[i].Position, player);
            if (world[i].Kind == EntityKind.Monster && distance < best)
            {
                best = distance;
                target = world[i].Position;
            }
        }

        if (best == float.MaxValue)
        {
            return move;
        }

        return best > SteerStopDistance * SteerStopDistance ? Vector2.Normalize(target - player) : Vector2.Zero;
    }

    private static int CountMonstersOnScreen(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, int width, int height, bool bossOnly)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            if (world[i].Kind != EntityKind.Monster || (bossOnly && world[i].Rank != MonsterRank.Boss))
            {
                continue;
            }

            Vector2 screen = worldToScreen(world[i].Position);
            if (screen.X >= width * SideMargin && screen.X <= width * (1f - SideMargin) &&
                screen.Y >= height * TopMargin && screen.Y <= height * (1f - BottomMargin))
            {
                count++;
            }
        }

        return count;
    }

    private static int CountWindupsOnScreen(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, int width, int height)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Monster && world[i].Attack is { Phase: AttackPhase.Windup, PhaseProgress: >= LockedWindup } &&
                screen.X >= width * SideMargin && screen.X <= width * (1f - SideMargin) &&
                screen.Y >= height * TopMargin && screen.Y <= height * (1f - BottomMargin))
            {
                count++;
            }
        }

        return count;
    }

    // A newcomer is taken where it is born, also above the middle of the screen: the boss of an arena stands there.
    private static int CountArrivalsOnScreen(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, int width, int height, bool bossOnly)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Monster && (!bossOnly || world[i].Rank == MonsterRank.Boss) &&
                world[i].VisualEffects.HasFlag(ActorVisualEffectMask.Arriving) &&
                screen.X >= 0f && screen.X <= width && screen.Y >= -height && screen.Y <= height)
            {
                count++;
            }
        }

        return count;
    }

    // The other players: the local player is not among the remote entities. Anywhere on screen counts.
    private static int CountPlayersOnScreen(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, int width, int height)
    {
        int count = 0;
        for (int i = 0; i < world.Count; i++)
        {
            Vector2 screen = worldToScreen(world[i].Position);
            if (world[i].Kind == EntityKind.Player && screen.X >= 0f && screen.X <= width && screen.Y >= 0f && screen.Y <= height)
            {
                count++;
            }
        }

        return count;
    }

    // A pet standing at a wounded monster: the shot of a fight with a pet (ADR-104).
    private static int CountPetFightsOnScreen(IReadOnlyList<RemoteEntityView> world, Func<Vector2, Vector2> worldToScreen, int width, int height)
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
                    screen.X > width * SideMargin && screen.X < width * (1f - SideMargin) &&
                    screen.Y > height * TopMargin && screen.Y < height * (1f - BottomMargin))
                {
                    fights++;
                }
            }
        }

        return fights;
    }
}
