// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Modding;
using Carbon.Abstractions.World;
using Carbon.Configuration.Modding;

namespace Carbon.Host.Composition;

/// <summary>
/// Bundled community modding collaborators wired at <c>Carbon.Host</c> startup (ADR-069).
/// </summary>
internal sealed record HostModdingRuntime(
    IModPackCatalog ModCatalog,
    IModScriptRuntime Scripts,
    IModScriptContext? Context,
    IWorldLifecycleObserver? LifecycleObserver);
