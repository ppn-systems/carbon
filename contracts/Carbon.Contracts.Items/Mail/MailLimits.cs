// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Characters;

namespace Carbon.Contracts.Items.Mail;

/// <summary>Wire bounds of mail (ADR-110). Server tunables are in <c>economy.json</c>.</summary>
public static class MailLimits
{
    /// <summary>Item stacks one letter carries at most (D2).</summary>
    public const int MaxItems = 4;

    /// <summary>Longest message (D2).</summary>
    public const int MaxTextLength = 200;

    /// <summary>Longest recipient name sent; a character name is shorter.</summary>
    public const int MaxNameLength = CharacterNameLimits.MaxLength;

    /// <summary>Letters on one page of the inbox.</summary>
    public const int PageSize = 8;
}
