// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings;

/// <summary>The localization keys of a question of the settings window.</summary>
/// <param name="Title">The question.</param>
/// <param name="Body">What answering yes does.</param>
/// <param name="Accept">The answer that does it.</param>
/// <param name="Cancel">The answer that does nothing.</param>
internal readonly record struct SettingsQuestionKeys(string Title, string Body, string Accept, string Cancel);
