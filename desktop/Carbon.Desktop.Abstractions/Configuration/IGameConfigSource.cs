// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Catalog;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Gameplay config received from the server (ADR-014). The client never ships or hardcodes gameplay tables:
/// domain code reads its document (<c>items</c>, <c>monsters</c>, ...) from <see cref="GameConfig"/>.
/// </summary>
public interface IGameConfigSource
{
    /// <summary>Gets the last fully verified config, or <see langword="null"/> before the first sync completes.</summary>
    ConfigCatalog? GameConfig { get; }
}
