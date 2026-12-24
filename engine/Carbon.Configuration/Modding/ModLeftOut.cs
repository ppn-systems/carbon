// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding;

/// <summary>A pack, or <c>mods.json</c>, that could not be used.</summary>
/// <param name="Pack">The pack id, or the file or folder name when no id could be read.</param>
/// <param name="Reason">Why it was left out.</param>
/// <param name="Detail">The id the reason is about, or empty.</param>
public sealed record ModLeftOut(string Pack, ModLeftOutReason Reason, string Detail = "");
