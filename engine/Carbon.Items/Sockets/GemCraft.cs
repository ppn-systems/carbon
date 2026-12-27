// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Sockets;

/// <summary>How gems are made at the forge (ADR-099): what is cut, into how many, and how many make the next level.</summary>
/// <param name="RoughGemItemId">The item a gem is cut from.</param>
/// <param name="CutCount">How many gems one cut gives.</param>
/// <param name="CombineCount">How many equal gems combine into one of the next level.</param>
internal readonly record struct GemCraft(uint RoughGemItemId, int CutCount, int CombineCount);
