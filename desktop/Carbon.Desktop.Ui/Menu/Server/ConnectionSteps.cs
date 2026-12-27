// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Ui.Menu.Server;

/// <summary>The steps of the quality of a connection, their bars and their colours: the server list's and the ping's.</summary>
internal static class ConnectionSteps
{
    /// <summary>The step of a time: under 60 ms excellent, under 120 ms good, under 250 ms fair, slower poor.</summary>
    public static ConnectionQuality Of(double milliseconds) =>
        milliseconds < 60 ? ConnectionQuality.Excellent
        : milliseconds < 120 ? ConnectionQuality.Good
        : milliseconds < 250 ? ConnectionQuality.Fair
        : ConnectionQuality.Poor;

    /// <summary>Gets the lit signal bars of a step, 0–4.</summary>
    public static int Bars(ConnectionQuality quality) => quality switch
    {
        ConnectionQuality.Excellent => 4,
        ConnectionQuality.Good => 3,
        ConnectionQuality.Fair => 2,
        ConnectionQuality.Poor => 1,
        ConnectionQuality.Unknown => 0,
        _ => 0,
    };

    /// <summary>Gets the colour of a step.</summary>
    public static ColorRgba Color(ConnectionQuality quality) => quality switch
    {
        ConnectionQuality.Poor => MenuPalette.ErrorText,
        ConnectionQuality.Fair => MenuPalette.WarningText,
        ConnectionQuality.Excellent or ConnectionQuality.Good => MenuPalette.SuccessText,
        ConnectionQuality.Unknown => MenuPalette.MeterTrack,
        _ => MenuPalette.MeterTrack,
    };
}
