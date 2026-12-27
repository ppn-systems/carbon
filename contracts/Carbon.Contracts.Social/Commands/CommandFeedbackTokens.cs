// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Commands.S2C;

namespace Carbon.Contracts.Social.Commands;

/// <summary>
/// Single source of truth for language-neutral argument tokens exchanged in <see cref="CommandFeedbackEvent"/>
/// and matched by client formatting/suggestions (ADR-065).
/// </summary>
public static class CommandFeedbackTokens
{
    /// <summary>Boolean state token for active/enabled.</summary>
    public const string On = "on";

    /// <summary>Boolean state token for inactive/disabled.</summary>
    public const string Off = "off";

    /// <summary>Daylight cycle frozen token.</summary>
    public const string Frozen = "frozen";

    /// <summary>Daylight cycle running token.</summary>
    public const string Running = "running";

    /// <summary>Clear sky weather token.</summary>
    public const string Clear = "clear";

    /// <summary>Rain weather token.</summary>
    public const string Rain = "rain";

    /// <summary>Thunderstorm weather token.</summary>
    public const string Thunder = "thunder";

    /// <summary>Gold currency key token.</summary>
    public const string Gold = "gold";

    /// <summary>Diamond currency key token.</summary>
    public const string Diamond = "diamond";

    /// <summary>Expected-argument token for whole integers.</summary>
    public const string WholeNumber = "integer";

    /// <summary>Expected-argument token for any valid value.</summary>
    public const string Valid = "valid";

    /// <summary>Expected-argument token for <c>/locate</c> POI/biome target names.</summary>
    public const string LocateTarget = "locate_target";

    /// <summary>Automatic lunar progression mode token.</summary>
    public const string Auto = "auto";

    /// <summary>Manual override mode token.</summary>
    public const string Manual = "manual";

    /// <summary>Blood Moon event token.</summary>
    public const string BloodMoon = "blood_moon";

    /// <summary>Warning phase token for an upcoming night event.</summary>
    public const string Warning = "warning";

    /// <summary>Active phase token for an ongoing night event.</summary>
    public const string Active = "active";

    /// <summary>None/cleared token for inactive night events.</summary>
    public const string None = "none";

    /// <summary>Survival game mode token (ADR-078).</summary>
    public const string Survival = "survival";

    /// <summary>Creative game mode token (ADR-078).</summary>
    public const string Creative = "creative";

    /// <summary>The <c>/ban</c> step that marks the account banned.</summary>
    public const string BanFlag = "ban_flag";

    /// <summary>The <c>/ban</c> step that expels the player and closes the connections.</summary>
    public const string BanConnections = "ban_connections";

    /// <summary>The <c>/ban</c> step that deletes the remembered sign-ins.</summary>
    public const string BanSignIns = "ban_sign_ins";

    /// <summary>A journey refused because only the Tower Keeper leads into the tower.</summary>
    public const string JourneyTower = "tower";

    /// <summary>A journey refused because only the Rift Keeper leads into a rift.</summary>
    public const string JourneyRift = "rift";

    /// <summary>A journey refused because only the guild war leads onto the battlefield and off it.</summary>
    public const string JourneyWar = "war";
}
