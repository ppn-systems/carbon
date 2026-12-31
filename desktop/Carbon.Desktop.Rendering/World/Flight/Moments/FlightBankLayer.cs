// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Sky.Clouds;

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>One depth of cloud banks in a flight, in cells.</summary>
/// <param name="Grid">The banks' shapes and how often one stands: its grid is in cells.</param>
/// <param name="Sideways">Cells the layer streams by in a second of travel.</param>
/// <param name="Climb">Cells it sinks or rises in a second of travel.</param>
/// <param name="Haze">How far its colours go to the sky behind it, 0 to 1.</param>
/// <param name="Lanes">The rows the banks' middles start on, as shares of the window.</param>
internal sealed record FlightBankLayer(CloudLayer Grid, float Sideways, float Climb, float Haze, float[] Lanes)
{
    public static FlightBankLayer Far { get; } = new(new CloudLayer(0, 130, 40, 58, 0f, 0f), 11f, 4f, 0.56f, [0.17f, 0.44f, 0.61f]);

    public static FlightBankLayer Middle { get; } = new(new CloudLayer(1, 210, 22, 58, 0f, 0f), 46f, 17f, 0.14f, [0.07f, 0.44f, 0.80f]);

    /// <summary>In front of the balloon: large, few, and only along the window's edges.</summary>
    public static FlightBankLayer Near { get; } = new(new CloudLayer(2, 330, 14, 62, 0f, 0f), 150f, 22f, 0f, [-0.23f, 1.08f]);
}
