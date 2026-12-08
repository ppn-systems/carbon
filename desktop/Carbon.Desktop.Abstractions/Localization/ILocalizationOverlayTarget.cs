// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Localization;

/// <summary>
/// Capability port implemented by localizers supporting runtime mod localization directory overlays (ADR-069).
/// </summary>
public interface ILocalizationOverlayTarget
{
    /// <summary>Merges community mod localization directories onto the active tables and returns applied key count.</summary>
    int ApplyOverlays(IReadOnlyList<string> localizationDirectories);
}
