// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Maps.Hydrology;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>
/// The screenshot tool's subject check (<c>CARBON_CAPTURE_SUBJECT=monster|monster:&lt;archetype ids&gt;|boss|arrival|arrival_boss|windup|shot|petfight|swim|dive|fallen|companion</c>): holds
/// the automatic capture until a monster (or one far into the wind-up of an attack), a shot of a monster in the air or another player is on screen, the player swims or dives, or the player lies
/// fallen in a rift, for at most
/// <see cref="MaxWaitFrames"/> frames (<see cref="MaxFallWaitFrames"/> for a fall), then logs
/// a <c>[Subject]</c> line when the subject was framed, or sets <see cref="Failure"/>: a scenario that no longer frames
/// its subject saves no picture.
/// </summary>
/// <param name="subject">The subject to wait for; empty when the check is off.</param>
internal sealed class CaptureSubject(string subject) : CaptureDriver
{
    /// <summary>Frames to wait for the subject before capturing anyway.</summary>
    private const int MaxWaitFrames = 900;

    /// <summary>Frames to wait for one named species: the spawner refills over minutes and picks by weight.</summary>
    private const int MaxSpeciesWaitFrames = 3000;

    /// <summary>Frames to wait for a fall: the party has to form and the monsters have to win first.</summary>
    private const int MaxFallWaitFrames = 6000;

    /// <summary>
    /// Time the player must have lain before the shot: the pose blends in from the standing one, and the monsters need a
    /// moment to turn to someone else and uncover the body. Well inside the ten seconds before a rift raises it.
    /// </summary>
    private const long FallSettleMs = 2000L;

    private long _fellAtMs;

    /// <summary>World distance to the nearest monster at which the player stops walking toward it (under five tiles, inside the framed middle of the screen).</summary>
    private const float SteerStopDistance = 150f;

    private readonly SubjectName _name = SubjectName.Parse(subject);
    private bool _reported;

    private string? _failure;

    /// <summary>Gets why the subject was not framed, or <see langword="null"/>.</summary>
    public override string? Failure => _failure;

    /// <summary>Returns whether the capture should still wait for the subject on this frame.</summary>
    public override bool IsCaptureWaiting(in CaptureFrame view)
    {
        if (_name.Kind.Length == 0 || _reported)
        {
            return false;
        }

        (int frame, IReadOnlyList<RemoteEntityView> world, WaterView water, Func<Vector2, Vector2> onScreen, Vector2 window, bool dead, bool fallen) = view;
        int framed = _name.Kind switch
        {
            "monster" => SubjectFraming.Monsters(world, onScreen, window, bossOnly: false, _name.Species),
            "boss" => SubjectFraming.Monsters(world, onScreen, window, bossOnly: true, species: null),
            "arrival" => SubjectFraming.Arrivals(world, onScreen, window, bossOnly: false),
            "arrival_boss" => SubjectFraming.Arrivals(world, onScreen, window, bossOnly: true),
            "windup" => SubjectFraming.Windups(world, onScreen, window),
            "shot" => SubjectFraming.Shots(world, onScreen, window),
            "petfight" => SubjectFraming.PetFights(world, onScreen, window),
            "companion" => SubjectFraming.Players(world, onScreen, window),
            "swim" => water.SwimState == SwimState.Swimming ? 1 : 0,
            "dive" => water.SwimState == SwimState.Diving ? 1 : 0,
            "fallen" => this.HasLain(fallen) ? 1 : 0,
            _ => -1,
        };
        if (dead)
        {
            _reported = true;
            _failure = $"{_name.Text}: the player died at frame {frame}";
            return false;
        }

        int patience = _name.Kind is "fallen" or "arrival_boss" ? MaxFallWaitFrames
            : _name.Species is null ? MaxWaitFrames : MaxSpeciesWaitFrames;
        if (framed != 0 || frame >= patience)
        {
            _reported = true;
            if (framed > 0)
            {
                Console.WriteLine($"[Subject] {_name.Text} framed ({framed}) at frame {frame}");
            }
            else
            {
                _failure = framed == 0
                    ? $"{_name.Text} after {frame} frames (player {water.SwimState})"
                    : $"unknown subject '{_name.Text}' (use monster, monster:<ids>, boss, arrival, arrival_boss, windup, shot, petfight, swim, dive, fallen or companion)";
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
    public override Vector2 Steer(Vector2 move, IReadOnlyList<RemoteEntityView> remotes, Vector2 player)
    {
        ArgumentNullException.ThrowIfNull(remotes);
        if (_reported || _name.Kind is not ("monster" or "windup" or "shot" or "petfight"))
        {
            return move;
        }

        float best = float.MaxValue;
        Vector2 target = default;
        for (int i = 0; i < remotes.Count; i++)
        {
            float distance = Vector2.DistanceSquared(remotes[i].Position, player);
            if (_name.Takes(remotes[i]) && distance < best)
            {
                best = distance;
                target = remotes[i].Position;
            }
        }

        if (best == float.MaxValue)
        {
            return move;
        }

        return best > SteerStopDistance * SteerStopDistance ? Vector2.Normalize(target - player) : Vector2.Zero;
    }
}
