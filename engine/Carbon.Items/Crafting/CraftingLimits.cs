// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Crafting;

/// <summary>Limits of a craft request, shared so the client never asks for more than the server accepts.</summary>
public static class CraftingLimits
{
    /// <summary>The most crafts one request may ask for.</summary>
    public const int MaxPerRequest = 64;
}
