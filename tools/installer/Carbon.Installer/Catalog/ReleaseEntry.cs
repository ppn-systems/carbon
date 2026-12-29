// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Catalog;

/// <summary>An installable Carbon Desktop release entry presented to the user.</summary>
public sealed record ReleaseEntry(
    string Version,
    string Channel,
    bool IsPrerelease,
    string ReleaseNotesUrl,
    ReleaseArchive Archive,
    bool IsDraft = false)
{
    /// <summary>Formats a localized release label with channel badge and archive size.</summary>
    public string FormatLabel(UiLanguage language, bool isRecommended)
    {
        double sizeMb = this.Archive.SizeBytes > 0
            ? this.Archive.SizeBytes / (1024d * 1024d)
            : 0d;

        string channelTag;
        if (this.IsDraft)
        {
            channelTag = language == UiLanguage.Vietnamese ? "Bản nháp (Draft)" : "Draft";
        }
        else if (this.IsPrerelease)
        {
            channelTag = language == UiLanguage.Vietnamese ? "Thử nghiệm (Pre-release)" : "Pre-release";
        }
        else
        {
            channelTag = isRecommended
                ? (language == UiLanguage.Vietnamese ? "Ổn định — Khuyên dùng" : "Stable — Recommended")
                : (language == UiLanguage.Vietnamese ? "Ổn định" : "Stable");
        }

        if (sizeMb > 0d)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Carbon v{this.Version} • {channelTag} ({sizeMb:0.0} MB)");
        }

        return $"Carbon v{this.Version} • {channelTag}";
    }
}
