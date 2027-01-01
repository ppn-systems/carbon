// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text;
using Carbon.Application.Chat;
using Carbon.Configuration.Catalog;

namespace Carbon.Runtime.Configuration;

/// <summary>Reads the chat rules from the <c>chat</c> document of the config snapshot, mod overlays included.</summary>
public static class ChatRulesLoader
{
    private const string DocumentName = "chat";

    /// <summary>Parses the chat rules of <paramref name="catalog"/>, or gives the defaults when there is no <c>chat.json</c>.</summary>
    public static ChatRules Load(ConfigCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.TryGet(DocumentName, out ConfigCatalogEntry? entry)
            ? ConfigDocuments.Read(DocumentName + ".json", () => ChatRules.Parse(Encoding.UTF8.GetString(entry.Utf8.Span)))
            : new ChatRules();
    }
}
