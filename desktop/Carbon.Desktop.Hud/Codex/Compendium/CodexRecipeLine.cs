// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Codex.Compendium;

/// <summary>One row of the materials: a material with its quantity, or the heading of another way to make the item.</summary>
/// <param name="ItemId">The material; zero for a heading.</param>
/// <param name="Quantity">How many of it.</param>
/// <param name="Heading">The text of the heading; <see langword="null"/> for a material.</param>
internal readonly record struct CodexRecipeLine(uint ItemId, int Quantity, string? Heading)
{
    public bool IsMaterial => this.Heading is null;
}
