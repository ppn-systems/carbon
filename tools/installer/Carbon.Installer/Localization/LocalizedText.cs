// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using Carbon.Installer.Catalog;

namespace Carbon.Installer.Localization;

/// <summary>Stateless bilingual (Vietnamese / English) UI strings for the Carbon installer and uninstaller.</summary>
public static partial class LocalizedText
{
    private const ushort PrimaryLangVietnamese = 0x002A;

    /// <summary>Detects the default UI language from the Windows user UI locale.</summary>
    public static UiLanguage DetectSystemLanguage()
    {
        if (OperatingSystem.IsWindows())
        {
            return IsVietnameseLocale(GetUserDefaultUILanguage())
                ? UiLanguage.Vietnamese
                : UiLanguage.English;
        }

        return CultureInfo.CurrentUICulture.Name.StartsWith("vi", StringComparison.OrdinalIgnoreCase)
            ? UiLanguage.Vietnamese
            : UiLanguage.English;
    }

    /// <summary>Returns <see langword="true"/> when <paramref name="langId"/> is Vietnamese.</summary>
    public static bool IsVietnameseLocale(ushort langId) => (langId & 0x03FF) == PrimaryLangVietnamese;

    internal static string Preparing(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang chuẩn bị..." : "Preparing...";

    internal static string CheckingRelease(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang kiểm tra phiên bản mới nhất..." : "Checking latest release...";

    internal static string StoppingRunningApp(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang đóng Carbon và máy chủ cục bộ..." : "Closing Carbon and local server...";

    internal static string ExtractingFiles(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang giải nén tệp trò chơi..." : "Extracting game files...";

    internal static string BackingUp(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang sao lưu bản hiện tại..." : "Backing up current version...";

    internal static string RegisteringShortcuts(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang tạo lối tắt & đăng ký hệ thống..." : "Creating shortcuts & system registration...";

    internal static string StartingApp(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang khởi động Carbon..." : "Starting Carbon...";

    internal static string InstallCompleted(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Cài đặt hoàn tất." : "Installation complete.";

    internal static string UpdateApplied(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Cập nhật hoàn tất." : "Update applied.";

    internal static string RemovingShortcuts(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang gỡ lối tắt và mục đăng ký..." : "Removing shortcuts and registration...";

    internal static string RemovingFiles(UiLanguage lang, bool purgePlayerData) =>
        lang == UiLanguage.Vietnamese
            ? (purgePlayerData
                ? "Đang gỡ tệp trò chơi và dữ liệu người chơi..."
                : "Đang gỡ tệp trò chơi (giữ nguyên thế giới & dữ liệu người chơi)...")
            : (purgePlayerData
                ? "Removing game files and player data..."
                : "Removing game files (preserving worlds & player data)...");

    internal static string UninstallCompleted(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đã gỡ cài đặt xong." : "Uninstall complete.";

    internal static string CancelConfirmMessage(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Quá trình cài đặt đang diễn ra. Bạn có chắc muốn hủy?"
            : "Installation is in progress. Are you sure you want to cancel?";

    internal static string UninstallCancelConfirmMessage(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Quá trình gỡ cài đặt đang diễn ra. Bạn có chắc muốn hủy?"
            : "Uninstallation is in progress. Are you sure you want to cancel?";

    internal static string[] SetupStepPills(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? ["1. Ngôn ngữ", "2. Tùy chọn", "3. Cài đặt", "4. Hoàn tất"]
            : ["1. Language", "2. Options", "3. Install", "4. Finish"];

    internal static string Step1Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Chào mừng đến với Carbon" : "Welcome to Carbon Setup";

    internal static string Step1Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Chọn ngôn ngữ hiển thị cho trình hướng dẫn cài đặt."
            : "Select your preferred language for the setup wizard.";

    internal static string LanguagePrompt(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Chọn ngôn ngữ hiển thị" : "Display language";

    internal static string LanguageVietnameseOption => "Tiếng Việt (Mặc định)";

    internal static string LanguageVietnameseSub => "Giao diện tiếng Việt đầy đủ cho toàn bộ quá trình cài đặt";

    internal static string LanguageEnglishOption => "English";

    internal static string LanguageEnglishSub => "Full English interface for setup and uninstaller";

    internal static string Step2Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Phiên bản & Tùy chọn cài đặt" : "Release & Setup Options";

    internal static string Step2Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Chọn phiên bản phát hành, kiểm tra vị trí cài đặt cố định và lối tắt."
            : "Choose the release version, review the canonical install path, and pick shortcuts.";

    internal static string VersionLabel(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Phiên bản phát hành" : "Release version";

    internal static string LoadingVersions(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Đang tải danh sách phiên bản từ GitHub Releases..."
            : "Loading available releases from GitHub...";

    internal static string RefreshButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Tải lại" : "Refresh";

    internal static string CanonicalLocationLabel(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Vị trí cài đặt cố định" : "Canonical install location";

    internal static string CanonicalLocationNote(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? @"Thế giới tại %LocalAppData%\Carbon & thư mục mods\ luôn được bảo toàn khi cập nhật."
            : @"Worlds in %LocalAppData%\Carbon & local mods\ are always preserved across updates.";

    internal static string DesktopShortcutCheckbox(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Tạo lối tắt trên màn hình Desktop" : "Create a Desktop shortcut";

    internal static string StartMenuShortcutCheckbox(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Tạo lối tắt trong Start Menu (kèm mục Gỡ cài đặt)" : "Create Start Menu shortcuts (including Uninstaller)";

    internal static string Step3Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang tải và cài đặt Carbon" : "Downloading & Installing Carbon";

    internal static string Step3Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Vui lòng chờ trong khi trình cài đặt tải xuống và xác thực SHA-256."
            : "Please wait while Setup downloads and verifies SHA-256 checksums.";

    internal static string[] SetupStageChecklist(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ?
            [
                "Kiểm tra bản phát hành",
                "Tải xuống & xác thực SHA-256",
                "Giải nén & cập nhật nguyên tử",
                "Tạo lối tắt & đăng ký hệ thống",
            ]
            :
            [
                "Verify release metadata",
                "Download & verify SHA-256 checksum",
                "Extract & apply atomic directory swap",
                "Register shortcuts & Installed Apps",
            ];

    internal static string Step4Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Cài đặt thành công" : "Installation Complete";

    internal static string Step4Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Carbon đã sẵn sàng trên máy tính của bạn."
            : "Carbon is ready to play on your computer.";

    internal static string LaunchNowCheckbox(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Chơi Carbon ngay sau khi đóng trình cài đặt" : "Launch Carbon now";

    internal static string FinishSummaryHeadline(UiLanguage lang, string version) =>
        lang == UiLanguage.Vietnamese
            ? $"Đã cài đặt thành công Carbon v{version}"
            : $"Successfully installed Carbon v{version}";

    internal static string FinishSummaryDetail(UiLanguage lang, string installDir) =>
        lang == UiLanguage.Vietnamese
            ? $"Thư mục: {installDir}\nBạn có thể gỡ cài đặt bất kỳ lúc nào qua Windows Installed Apps hoặc Uninstall.exe."
            : $"Folder: {installDir}\nYou can uninstall anytime from Windows Installed Apps or Uninstall.exe.";

    internal static string DiskSpaceSummary(UiLanguage lang, double requiredMb, ulong freeBytes)
    {
        if (freeBytes > 0)
        {
            double freeGb = freeBytes / (1024d * 1024d * 1024d);
            return lang == UiLanguage.Vietnamese
                ? string.Create(CultureInfo.InvariantCulture, $"Dung lượng tải: ~{requiredMb:0.0} MB • Ổ đĩa còn trống: {freeGb:0.1} GB")
                : string.Create(CultureInfo.InvariantCulture, $"Download size: ~{requiredMb:0.0} MB • Free disk space: {freeGb:0.1} GB");
        }

        return lang == UiLanguage.Vietnamese
            ? string.Create(CultureInfo.InvariantCulture, $"Dung lượng tải: ~{requiredMb:0.0} MB")
            : string.Create(CultureInfo.InvariantCulture, $"Download size: ~{requiredMb:0.0} MB");
    }

    internal static string BackButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "< Quay lại" : "< Back";

    internal static string NextButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Tiếp tục >" : "Next >";

    internal static string InstallButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Cài đặt" : "Install";

    internal static string UninstallButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Gỡ cài đặt" : "Uninstall";

    internal static string FinishButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Hoàn tất" : "Finish";

    internal static string CancelButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Hủy" : "Cancel";

    internal static string CloseButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đóng" : "Close";

    internal static string SwitchLanguageButton(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "English" : "Tiếng Việt";

    internal static string Downloading(UiLanguage lang, string version) =>
        lang == UiLanguage.Vietnamese
            ? (string.IsNullOrWhiteSpace(version) ? "Đang tải Carbon..." : $"Đang tải Carbon v{version}...")
            : (string.IsNullOrWhiteSpace(version) ? "Downloading Carbon..." : $"Downloading Carbon v{version}...");

    internal static string RetryingDownload(UiLanguage lang, int attempt, int maxAttempts) =>
        lang == UiLanguage.Vietnamese
            ? $"Kết nối gián đoạn, đang thử lại ({attempt}/{maxAttempts})..."
            : $"Connection interrupted, retrying ({attempt}/{maxAttempts})...";

    internal static string DownloadDetail(double downloadedMb, double totalMb, double speedMbPerSec)
    {
        if (totalMb > 0d)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{downloadedMb:0.0} / {totalMb:0.0} MB • {speedMbPerSec:0.0} MB/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{downloadedMb:0.0} MB • {speedMbPerSec:0.0} MB/s");
    }

    internal static string UninstallStep1Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Gỡ cài đặt Carbon" : "Uninstall Carbon";

    internal static string UninstallStep1Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Xác nhận gỡ bỏ chương trình và chọn dữ liệu muốn giữ lại."
            : "Confirm removal and choose which local data to preserve.";

    internal static string UninstallLocationTitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Phạm vi gỡ cài đặt" : "Removal summary";

    internal static string UninstallLocationBody(UiLanguage lang, string installDir, string playerDataDir) =>
        lang == UiLanguage.Vietnamese
            ? $"Thư mục sẽ gỡ: {installDir}\nDữ liệu người chơi (thế giới, ảnh chụp, cài đặt) mặc định được GIỮ NGUYÊN tại: {playerDataDir}"
            : $"Folder to remove: {installDir}\nPlayer data (worlds, screenshots, settings) is PRESERVED by default at: {playerDataDir}";

    internal static string PurgeModsCheckbox(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? @"Xóa luôn các gói Mod cục bộ (<InstallDir>\mods)"
            : @"Also delete local mod packs (<InstallDir>\mods)";

    internal static string PurgePlayerDataCheckbox(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? @"Xóa toàn bộ thế giới Singleplayer, ảnh chụp & cài đặt (%LocalAppData%\Carbon)"
            : @"Also delete all singleplayer worlds, screenshots & settings (%LocalAppData%\Carbon)";

    internal static string PurgePlayerDataWarning(UiLanguage lang, string playerDataDir) =>
        lang == UiLanguage.Vietnamese
            ? $"CẢNH BÁO: Bạn đã chọn xóa toàn bộ dữ liệu tại:\n{playerDataDir}\n\nMọi thế giới Singleplayer, bản sao lưu và ảnh chụp màn hình sẽ bị mất vĩnh viễn. Bạn có chắc chắn muốn tiếp tục?"
            : $"WARNING: You selected to delete all data in:\n{playerDataDir}\n\nAll singleplayer worlds, backups, and screenshots will be permanently lost. Are you sure you want to continue?";

    internal static string UninstallConfirmPrompt(UiLanguage lang, string installDir, bool purgeMods) =>
        lang == UiLanguage.Vietnamese
            ? $"Bạn có chắc chắn muốn gỡ cài đặt Carbon khỏi:\n{installDir}\n\n• Thế giới & dữ liệu người chơi tại %LocalAppData%\\Carbon sẽ được giữ nguyên.\n• Gói Mod cục bộ: {(purgeMods ? "Sẽ bị xóa cùng thư mục cài đặt." : "Được giữ nguyên.")}"
            : $"Are you sure you want to uninstall Carbon from:\n{installDir}\n\n• Worlds & player data in %LocalAppData%\\Carbon will be preserved.\n• Local mod packs: {(purgeMods ? "Will be deleted." : "Will be preserved.")}";

    internal static string UninstallStep2Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đang gỡ cài đặt Carbon" : "Uninstalling Carbon";

    internal static string UninstallStep2Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Đang dọn dẹp tệp trò chơi, lối tắt và mục đăng ký Windows."
            : "Removing game files, shortcuts, and Windows registration.";

    internal static string[] UninstallStageChecklist(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ?
            [
                "Đóng tiến trình đang chạy",
                "Gỡ lối tắt & mục đăng ký",
                "Dọn dẹp tệp cài đặt",
            ]
            :
            [
                "Stop running processes",
                "Remove shortcuts & registration",
                "Delete program files",
            ];

    internal static string UninstallStep3Title(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese ? "Đã gỡ cài đặt Carbon" : "Carbon Uninstalled";

    internal static string UninstallStep3Subtitle(UiLanguage lang) =>
        lang == UiLanguage.Vietnamese
            ? "Quá trình gỡ bỏ đã hoàn tất an toàn."
            : "Removal completed safely.";

    internal static string UninstallFinishSummary(
        UiLanguage lang,
        bool purgedMods,
        bool purgedPlayerData,
        string playerDataDir) =>
        lang == UiLanguage.Vietnamese
            ? $"Đã gỡ bỏ Carbon khỏi máy tính.\n• Mod cục bộ: {(purgedMods ? "Đã xóa" : "Đã giữ nguyên")}\n• Thế giới & dữ liệu người chơi: {(purgedPlayerData ? "Đã xóa" : $"Đã giữ nguyên tại {playerDataDir}")}"
            : $"Carbon has been uninstalled.\n• Local mods: {(purgedMods ? "Deleted" : "Preserved")}\n• Worlds & player data: {(purgedPlayerData ? "Deleted" : $"Preserved at {playerDataDir}")}";

    /// <summary>Formats an installer exception into a user-friendly localized message.</summary>
    public static string FormatError(Exception exception, UiLanguage lang)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is ReleaseNotFoundException)
        {
            return lang == UiLanguage.Vietnamese
                ? "Chưa tìm thấy gói cài đặt Windows công khai cho Carbon. Nếu bản phát hành đang ở trạng thái Draft, hãy đăng nhập GitHub CLI (gh auth login) hoặc truyền --github-token / GITHUB_TOKEN."
                : "No public Windows package was found for Carbon. If the release is still a Draft, sign in with GitHub CLI (gh auth login) or pass --github-token / GITHUB_TOKEN.";
        }

        if (exception is HttpRequestException httpEx)
        {
            if (httpEx.StatusCode == HttpStatusCode.NotFound)
            {
                return lang == UiLanguage.Vietnamese
                    ? "Không tìm thấy tệp phát hành trên máy chủ (HTTP 404)."
                    : "Release file was not found on the server (HTTP 404).";
            }

            if (httpEx.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                return lang == UiLanguage.Vietnamese
                    ? "Máy chủ GitHub tạm giới hạn yêu cầu tải xuống. Vui lòng thử lại sau ít phút."
                    : "GitHub temporarily rate-limited the download request. Please try again in a few minutes.";
            }

            return lang == UiLanguage.Vietnamese
                ? "Không thể kết nối tới máy chủ tải xuống. Vui lòng kiểm tra kết nối mạng."
                : "Could not connect to the download server. Please check your network connection.";
        }

        return exception.Message;
    }

    [LibraryImport("kernel32.dll")]
    private static partial ushort GetUserDefaultUILanguage();
}
