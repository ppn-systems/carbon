// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Singleplayer.Storage;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>How the local world's host stopped.</summary>
/// <param name="Save">Whether the world was saved.</param>
/// <param name="OutputPath">A file with the last lines of the host's output; <see langword="null"/> when saved or unwritable.</param>
public readonly record struct LocalWorldStop(LocalWorldSave Save, string? OutputPath);
