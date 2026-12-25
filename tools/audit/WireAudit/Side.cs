// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace WireAudit;

/// <summary>Whose code something is: a shared layer belongs to the sides that call it.</summary>
internal enum Side
{
    Shared,
    Server,
    Client,
}
