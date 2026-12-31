// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Host.Composition.Runtime;

/// <summary>Where a dedicated server keeps its observability key and recorded metric history (ADR-190).</summary>
/// <param name="PrivateKeyPath">File holding the 32-byte hex key (<c>observability.private</c>).</param>
/// <param name="HistoryDirectory">Directory holding daily <c>.nxh</c> metric files.</param>
internal readonly record struct ObservabilityPaths(string PrivateKeyPath, string HistoryDirectory);
