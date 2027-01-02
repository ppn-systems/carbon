// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.App.Hud.Activities.Quests.Story;

/// <summary>What the words of a block were laid out from: when it differs, they are laid out again.</summary>
/// <param name="Words">The main words' key.</param>
/// <param name="Hint">The key of the hint under them, if any.</param>
/// <param name="Answer">The key of the answer given, if any.</param>
/// <param name="Version">The language's version.</param>
/// <param name="Width">The width they wrap to.</param>
/// <param name="Font">The face.</param>
internal readonly record struct QuestProseKey(string? Words, string? Hint, string? Answer, int Version, float Width, BitmapFont Font);
