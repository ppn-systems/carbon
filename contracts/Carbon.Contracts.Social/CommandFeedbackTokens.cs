// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>
/// Single source of truth for language-neutral argument tokens exchanged in <see cref="S2C.CommandFeedback"/>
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
}
