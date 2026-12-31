// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>
/// The mass of a motherlode (ADR-194 D8): rocks from the back to the front, some three tiles wide. The crown breaks first,
/// then the right shoulder, then the left, and last the core, whose ore shows more with each rock gone before it.
/// </summary>
internal static class MotherlodeShape
{
    public static readonly MotherlodeLump[] Lumps =
    [
        // Back left and back right shoulders.
        new(3, new(-25f, -24f),
            [new(-42f, -10f), new(-39f, -36f), new(-25f, -49f), new(-9f, -38f), new(-6f, -8f), new(-20f, 8f), new(-38f, 6f)],
            [new(new(-30f, -32f), 7.5f, -0.35f), new(new(-21f, -20f), 4.5f, 0.25f)]),
        new(2, new(22f, -26f),
            [new(3f, -34f), new(17f, -53f), new(35f, -42f), new(43f, -16f), new(35f, 6f), new(14f, 8f), new(3f, -8f)],
            [new(new(27f, -34f), 8f, 0.4f), new(new(35f, -20f), 5f, 0.75f)]),

        // The core.
        new(4, new(-1f, -9f),
            [new(-23f, -13f), new(-13f, -28f), new(3f, -32f), new(19f, -23f), new(23f, -4f), new(13f, 13f), new(-12f, 14f), new(-23f, 3f)],
            [
                new(new(-3f, -16f), 11f, -0.1f), new(new(9f, -9f), 8f, 0.45f), new(new(-13f, -6f), 7f, -0.55f),
                new(new(2f, 2f), 5.5f, 0.2f), new(new(12f, -18f), 4.5f, 0.6f),
            ]),

        // The crown, which rests on the rest.
        new(1, new(-3f, -44f),
            [new(-21f, -28f), new(-18f, -50f), new(-5f, -64f), new(10f, -56f), new(20f, -34f), new(7f, -22f), new(-10f, -23f)],
            [new(new(-7f, -49f), 10f, -0.2f), new(new(6f, -39f), 6.5f, 0.5f)]),

        // The front.
        new(2, new(27f, -2f),
            [new(14f, -10f), new(28f, -22f), new(42f, -6f), new(43f, 12f), new(30f, 21f), new(14f, 14f)],
            [new(new(30f, -4f), 6f, 0.5f)]),
        new(3, new(-28f, 0f),
            [new(-43f, 2f), new(-36f, -17f), new(-22f, -19f), new(-12f, -2f), new(-14f, 16f), new(-30f, 22f), new(-42f, 14f)],
            [new(new(-30f, -4f), 6f, -0.5f)]),
        new(1, new(2f, 12f),
            [new(-18f, 6f), new(-6f, -2f), new(12f, 0f), new(20f, 14f), new(10f, 24f), new(-10f, 25f), new(-20f, 17f)],
            [new(new(5f, 8f), 5f, 0.3f), new(new(-8f, 11f), 3.5f, -0.3f)]),
    ];
}
