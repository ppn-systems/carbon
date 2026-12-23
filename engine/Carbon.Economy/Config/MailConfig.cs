// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Config;

/// <summary>Mail tunables (<c>economy.json → mail</c>, ADR-110 D3 to D5). Server-only; the client is sent the postage terms.</summary>
public sealed record MailConfig
{
    /// <summary>Gets the postage of a letter.</summary>
    public long Postage { get; set; } = 20;

    /// <summary>Gets the extra postage of each attached stack.</summary>
    public long PostagePerItem { get; set; } = 30;

    /// <summary>Gets the extra postage in percent of the attached gold.</summary>
    public int GoldPercent { get; set; } = 2;

    /// <summary>Gets how many letters one character sends a day (UTC).</summary>
    public int SendsPerDay { get; set; } = 20;

    /// <summary>Gets how many letters an inbox holds; returned letters come in regardless.</summary>
    public int InboxSize { get; set; } = 50;

    /// <summary>Gets how long a letter stays, and how long a returned one stays, in days.</summary>
    public int KeepDays { get; set; } = 30;

    /// <summary>Gets the most gold one letter carries.</summary>
    public long MaxGold { get; set; } = 100_000_000;

    internal bool IsValid() =>
        this.Postage is >= 0 and <= uint.MaxValue && this.PostagePerItem is >= 0 and <= uint.MaxValue && this.GoldPercent is >= 0 and <= 100 &&
        this.SendsPerDay >= 1 && this.InboxSize is >= 1 and <= ushort.MaxValue && this.KeepDays is >= 1 and <= 365 &&
        this.MaxGold is >= 0 and <= uint.MaxValue;
}
