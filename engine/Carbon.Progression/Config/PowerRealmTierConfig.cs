// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Serialization;

namespace Carbon.Progression.Config;

/// <summary>
/// One Dark Fantasy power realm threshold from <c>progression.json</c> (ADR-080).
/// </summary>
public sealed class PowerRealmTierConfig
{
    /// <summary>Ordinal tier (<c>1..N</c>), strictly ascending.</summary>
    [JsonInclude]
    public byte Tier { get; internal set; } = 1;

    /// <summary>Stable lower_snake identifier used for localization (<c>power_realm.&lt;code&gt;.name</c>).</summary>
    [JsonRequired, JsonInclude]
    public string Code { get; internal set; } = "forsaken_stray";

    /// <summary>Minimum cumulative Power (SM) required to enter this realm.</summary>
    public ulong MinPower { get; init; }

    /// <summary>Maximum steps per core attribute allowed in this realm (<c>0</c> = unlimited).</summary>
    public uint MaxCoreSteps { get; init; }

    /// <summary>Maximum steps per special attribute allowed in this realm (<c>0</c> = use attribute cap).</summary>
    public uint MaxSpecialSteps { get; init; }

    private string[]? _noticeArgs;

    /// <summary>Pre-allocated single-element notice argument array containing <see cref="Code"/> for zero-alloc server broadcasts.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string[] NoticeArgs => _noticeArgs ??= [this.Code];
}
