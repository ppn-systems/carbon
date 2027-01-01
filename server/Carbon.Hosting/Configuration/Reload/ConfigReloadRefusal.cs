// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Hosting.Configuration.Reload;

/// <summary>Why a reload changed nothing.</summary>
/// <param name="File">The file that was refused.</param>
/// <param name="Reason">What is wrong with it, on one line.</param>
public sealed record ConfigReloadRefusal(string File, string Reason);
