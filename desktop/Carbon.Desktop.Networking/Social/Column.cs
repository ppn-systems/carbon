// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Networking.Social;

/// <summary>Reads a column of a list the server sends as parallel arrays.</summary>
internal static class Column
{
    /// <summary>Gets the cell of a row, or <paramref name="otherwise"/> when the column is shorter than the list.</summary>
    public static T At<T>(T[]? column, int index, T otherwise) => column is not null && index < column.Length ? column[index] : otherwise;
}
