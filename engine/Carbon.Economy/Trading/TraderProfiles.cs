// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Trading;

/// <summary>The ids of the trader profiles of <c>traders.json</c> that the game places or treats by name.</summary>
public static class TraderProfiles
{
    /// <summary>The market stall merchant of a village.</summary>
    public const string Merchant = "merchant";

    /// <summary>The general goods store.</summary>
    public const string General = "general";

    /// <summary>The blacksmith, who also repairs gear (ADR-025 D17).</summary>
    public const string Blacksmith = "blacksmith";

    /// <summary>The ore broker.</summary>
    public const string OreBroker = "ore_broker";

    /// <summary>The food provisioner.</summary>
    public const string Provisioner = "provisioner";

    /// <summary>The skill scroll merchant.</summary>
    public const string ScrollMerchant = "scroll_merchant";

    /// <summary>The wandering trader (ADR-089), who buys nothing.</summary>
    public const string Wanderer = "wanderer";

    /// <summary>The keeper of a wayfarer inn (ADR-212), who buys what is gathered in the wild.</summary>
    public const string Innkeeper = "innkeeper";

    /// <summary>The old angler at a lighthouse (ADR-210), who buys fish and sells bait.</summary>
    public const string Angler = "angler";
}
