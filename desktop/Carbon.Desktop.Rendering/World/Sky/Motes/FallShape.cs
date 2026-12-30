// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Cells;

namespace Carbon.Desktop.Rendering.World.Sky.Motes;

/// <summary>
/// The water of a fall, cell by cell: closed at the lip, then strands, then drops. A pure function of the column, the
/// distance below the lip and the time.
/// </summary>
internal static class FallShape
{
    /// <summary>How far the water falls before it is all spray, in art pixels.</summary>
    public const int Length = 74;

    public const int SheetTo = 24;
    public const int StrandsTo = 50;

    private const float FlowPerSecond = 46f;

    public const byte None = 0;
    public const byte Water = 1;
    public const byte Light = 2;
    public const byte Foam = 3;
    public const byte Deep = 4;

    /// <summary>Returns the tone of the fall in world column <paramref name="column"/>, <paramref name="below"/> its lip.</summary>
    public static byte At(int column, int below, float time)
    {
        if (below >= Length)
        {
            return None;
        }

        // Threads two cells wide run through the whole height, each with its own stagger.
        int thread = column >> 1;
        int scroll = below - (int)(time * FlowPerSecond) + (int)(CellHash.Value(thread, 601) * 64f);
        int phase = Mod(scroll, 17);
        float strength = CellHash.Value(thread, 602);
        if (below < SheetTo)
        {
            return Streak(phase, strength);
        }

        if (below < StrandsTo)
        {
            // The sheet tears: ever more threads stand apart.
            float torn = (below - SheetTo) / (float)(StrandsTo - SheetTo);
            return CellHash.Value(column / 3, 603) < torn * 0.55f ? None : Streak(phase, strength);
        }

        float fallen = (below - StrandsTo) / (float)(Length - StrandsTo);
        int drop = (int)MathF.Floor(scroll / 7f);
        if (Mod(scroll, 7) >= 3 || CellHash.Value(column + (drop * 131), 604) > 0.5f - (0.42f * fallen))
        {
            return None;
        }

        return Mod(scroll, 7) == 2 ? Foam : Light;
    }

    private static byte Streak(int phase, float strength) =>
        phase < 3 ? (strength > 0.55f ? Foam : Light) : phase < 7 ? Light : strength < 0.3f ? Deep : Water;

    private static int Mod(int value, int by) => ((value % by) + by) % by;
}
