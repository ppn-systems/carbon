// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Configuration.Modding.Scripting;

/// <summary>How a mod command ended.</summary>
public enum ScriptCommandStatus : byte
{
    /// <summary>No mod declares the command.</summary>
    Unknown = 0,

    /// <summary>The caller may run none of its rules.</summary>
    Refused = 1,

    /// <summary>The rules the caller may run were run.</summary>
    Ran = 2,
}
