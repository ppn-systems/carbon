// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Menu.Server;

/// <summary>
/// What a server card shows (docs/art/menu-ui.md rule 17): a status word, a connection word and 0–4 signal bars. Never
/// an address, a port or milliseconds.
/// </summary>
internal readonly record struct ServerStatus(ServerHealth Health, ConnectionQuality Quality)
{
    /// <summary>A server not checked yet.</summary>
    public static readonly ServerStatus Checking = new(ServerHealth.Checking, ConnectionQuality.Unknown);

    /// <summary>Gets the lit signal bars, 0–4.</summary>
    public int Bars => ConnectionSteps.Bars(this.Quality);

    /// <summary>Gets the localization key of the status word.</summary>
    public string StatusKey => this.Health switch
    {
        ServerHealth.Online => "login.server_status.online",
        ServerHealth.Unreachable => "login.server_status.offline",
        ServerHealth.Checking => "login.server_status.checking",
        _ => "login.server_status.checking",
    };

    /// <summary>Gets the localization key of the connection word, or <see langword="null"/> when there is none.</summary>
    public string? QualityKey => this.Quality switch
    {
        ConnectionQuality.Excellent => "login.server_quality.excellent",
        ConnectionQuality.Good => "login.server_quality.good",
        ConnectionQuality.Fair => "login.server_quality.fair",
        ConnectionQuality.Poor => "login.server_quality.poor",
        ConnectionQuality.Unknown => null,
        _ => null,
    };

    /// <summary>
    /// Classifies a check: no answer is unreachable; otherwise the time to connect sets the quality
    /// (<see cref="ConnectionSteps.Of"/>).
    /// </summary>
    public static ServerStatus FromProbe(TimeSpan? connectTime) =>
        connectTime is not { } time || time < TimeSpan.Zero
            ? new ServerStatus(ServerHealth.Unreachable, ConnectionQuality.Unknown)
            : new ServerStatus(ServerHealth.Online, ConnectionSteps.Of(time.TotalMilliseconds));
}
