// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;

namespace Carbon.ScreenshotTool;

/// <summary>A sign of the underworld held where the picture wants it, aged by the frames after the shot.</summary>
/// <param name="Kind">The sign.</param>
/// <param name="Tiles">Its place, in tiles from the hero.</param>
/// <param name="Age">Its age at the shot, in seconds.</param>
/// <param name="Step">What each frame after the shot adds, in seconds.</param>
internal sealed record DreadPin(SignKind Kind, Vector2 Tiles, float Age, float Step)
{
    private Vector2? _place;

    /// <summary>Reads <c>kind:dx:dy:age:step</c>; <see langword="null"/> without words.</summary>
    public static DreadPin? Read(string? words)
    {
        if (string.IsNullOrEmpty(words))
        {
            return null;
        }

        string[] parts = words.Split(':');
        if (parts.Length != 5 || !Enum.TryParse(parts[0], ignoreCase: true, out SignKind kind))
        {
            throw new ArgumentException($"CARBON_CAPTURE_DREAD is '{words}'; it takes kind:dx:dy:age:step.");
        }

        float Number(int index) => float.Parse(parts[index], CultureInfo.InvariantCulture);
        return new DreadPin(kind, new Vector2(Number(1), Number(2)), Number(3), Number(4));
    }

    /// <summary>Gets the dread as the picture shows it, <paramref name="frames"/> frames after the shot.</summary>
    public DreadView Over(in DreadView seen, Vector2 hero, float tileSize, int frames)
    {
        float seconds =
            this.Kind == SignKind.Shape ? 2.2f
            : this.Kind == SignKind.GlowcapsDark ? 4.5f
            : this.Kind == SignKind.LanternSinks ? 1.8f
            : this.Kind == SignKind.Ripple ? 3.2f
            : this.Kind == SignKind.LateReflection ? 5f
            : 8f;
        // The sign stands where it was first put, whatever the hero does after.
        Vector2 place = _place ??= hero + (this.Tiles * tileSize);

        // A tile's middle, as the signs stand.
        place = new Vector2((MathF.Floor(place.X / tileSize) + 0.5f) * tileSize, (MathF.Floor(place.Y / tileSize) + 0.5f) * tileSize);
        Sign sign = new(this.Kind, place, Vector2.UnitX, this.Age + (this.Step * frames), seconds, this.Kind == SignKind.LateReflection ? 3u : 2u);
        return seen with { Sign = sign };
    }
}
