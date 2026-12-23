// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Seasons;

/// <summary>One event window of <c>seasons.json</c>, in Vietnam dates, both ends included.</summary>
public sealed class SeasonDateEntry
{
    /// <summary>Gets or sets the season code, for example <c>christmas</c>.</summary>
    public string Season { get; set; } = string.Empty;

    /// <summary>Gets or sets the first day (<c>yyyy-MM-dd</c>).</summary>
    public string Start { get; set; } = string.Empty;

    /// <summary>Gets or sets the last day (<c>yyyy-MM-dd</c>).</summary>
    public string End { get; set; } = string.Empty;
}
