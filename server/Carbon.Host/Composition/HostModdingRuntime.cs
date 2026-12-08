// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Modding;
using Carbon.Abstractions.World;
using Carbon.Configuration.Modding.Scripting;
using Carbon.Configuration.Modding.Scripting.Ports;

namespace Carbon.Host.Composition;

/// <summary>
/// Bundled community modding collaborators wired at <c>Carbon.Host</c> startup (ADR-069).
/// </summary>
internal sealed record HostModdingRuntime(
    IModCatalog ModCatalog,
    IScriptRuntime Scripts,
    IScriptContext? Context,
    IWorldLifecycleObserver? LifecycleObserver);
