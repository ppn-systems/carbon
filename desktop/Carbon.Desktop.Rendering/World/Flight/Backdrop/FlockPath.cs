// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics.Particles;

namespace Carbon.Desktop.Rendering.World.Flight.Backdrop;

/// <summary>Where the birds of a flight are: a flock of the town's flying (<see cref="BirdFlight"/>) that crosses the way.</summary>
internal static class FlockPath
{
    // The flock's own way across the screen in cells a second of travel, and its rise or sink with the air.
    private const float Sideways = 38f;
    private const float Climb = 9f;

    // The town's flock is laid out in world units, about this many to a cell of the film.
    private const float Spread = 0.9f;

    private const int Flock = 7;

    public static int Count => 4;

    /// <summary>Returns where bird <paramref name="bird"/> is after <paramref name="travel"/> seconds, in cells.</summary>
    public static Vector2 Place(in FlightView view, int bird, float travel, bool ascending)
    {
        int stream = FlightHeading.Stream(ascending);

        // The flock starts on the side it flies from, clear of the balloon.
        float start = (0.5f - (stream * 0.27f)) * view.Columns;
        Vector2 middle = new(
            start + (stream * Sideways * travel),
            (view.Rows * 0.30f) + (FlightHeading.Climb(ascending) * Climb * travel));

        // The leader is at the head of the way it flies, the others behind.
        Vector2 place = BirdFlight.Place(Flock, bird, travel) * Spread;
        return middle + new Vector2(stream * place.X, place.Y);
    }

    /// <summary>Returns the wing picture of bird <paramref name="bird"/>; wings keep the plain time, however slow the air.</summary>
    public static int Wing(int bird, float time) => BirdFlight.Wing(Flock, bird, time);
}
