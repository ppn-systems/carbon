// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Ui;

internal sealed partial class UninstallWindow
{
    private readonly record struct UninstallLayout(
        int Width,
        int Height,
        uint Dpi,
        int Pad,
        int HeaderBottom,
        int ContentTop,
        int FooterTop,
        NativeMethods.RECT InfoCardRect,
        NativeMethods.RECT CheckPurgeModsRect,
        NativeMethods.RECT CheckPurgePlayerRect,
        NativeMethods.RECT BtnLangRect,
        NativeMethods.RECT BtnUninstallRect,
        NativeMethods.RECT BtnCancelRect);

    private UninstallLayout BuildLayout(nint hwnd)
    {
        NativeMethods.RECT client;
        unsafe
        {
            _ = NativeMethods.GetClientRect(hwnd, (nint)(&client));
        }

        uint dpi = NativeMethods.GetDpiForWindow(hwnd);
        if (dpi == 0)
        {
            dpi = 96;
        }

        int width = Math.Max(1, client.right - client.left);
        int height = Math.Max(1, client.bottom - client.top);
        int pad = NativeMethods.ScaleDpi(28, dpi);
        int headerBottom = NativeMethods.ScaleDpi(74, dpi);
        int contentTop = headerBottom + NativeMethods.ScaleDpi(22, dpi);
        int footerH = NativeMethods.ScaleDpi(60, dpi);
        int footerTop = height - footerH;

        NativeMethods.RECT infoCardRect = WizardPainter.Rect(pad, contentTop, width - pad, contentTop + NativeMethods.ScaleDpi(136, dpi));

        int checkTop = infoCardRect.bottom + NativeMethods.ScaleDpi(16, dpi);
        int checkH = NativeMethods.ScaleDpi(42, dpi);
        int checkGap = NativeMethods.ScaleDpi(10, dpi);
        NativeMethods.RECT checkPurgeModsRect = WizardPainter.Rect(pad, checkTop, width - pad, checkTop + checkH);
        NativeMethods.RECT checkPurgePlayerRect = WizardPainter.Rect(pad, checkPurgeModsRect.bottom + checkGap, width - pad, checkPurgeModsRect.bottom + checkGap + checkH);

        int btnW = NativeMethods.ScaleDpi(116, dpi);
        int btnH = NativeMethods.ScaleDpi(32, dpi);
        int btnY = footerTop + ((footerH - btnH) / 2);
        int gap = NativeMethods.ScaleDpi(10, dpi);

        NativeMethods.RECT btnLangRect = WizardPainter.Rect(pad, btnY, pad + NativeMethods.ScaleDpi(98, dpi), btnY + btnH);
        NativeMethods.RECT btnCancelRect = WizardPainter.Rect(width - pad - btnW, btnY, width - pad, btnY + btnH);
        NativeMethods.RECT btnUninstallRect = WizardPainter.Rect(btnCancelRect.left - gap - btnW, btnY, btnCancelRect.left - gap, btnY + btnH);

        return new UninstallLayout(
            width,
            height,
            dpi,
            pad,
            headerBottom,
            contentTop,
            footerTop,
            infoCardRect,
            checkPurgeModsRect,
            checkPurgePlayerRect,
            btnLangRect,
            btnUninstallRect,
            btnCancelRect);
    }

    private int HitTest(nint hwnd, int x, int y)
    {
        UninstallLayout layout = this.BuildLayout(hwnd);

        if (_currentStep == StepConfirm)
        {
            if (WizardPainter.Contains(layout.CheckPurgeModsRect, x, y))
            {
                return HitCheckPurgeMods;
            }

            if (WizardPainter.Contains(layout.CheckPurgePlayerRect, x, y))
            {
                return HitCheckPurgePlayerData;
            }

            if (WizardPainter.Contains(layout.BtnLangRect, x, y))
            {
                return HitBtnLang;
            }
        }

        if (_currentStep != StepUninstalling && WizardPainter.Contains(layout.BtnUninstallRect, x, y))
        {
            return HitBtnUninstall;
        }

        if (_currentStep != StepFinish && WizardPainter.Contains(layout.BtnCancelRect, x, y))
        {
            return HitBtnCancel;
        }

        return HitNone;
    }

    private void EnsureFonts(uint dpi)
    {
        if (_fontDpi == dpi && _titleFont != 0)
        {
            return;
        }

        this.DestroyFonts();
        _fontDpi = dpi;
        _titleFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(19, dpi), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        _subtitleFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(12, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        _bodyFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(13, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        _boldFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(13, dpi), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        _smallFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(12, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
    }

    private void PaintWizard(nint hwnd)
    {
        unsafe
        {
            NativeMethods.PAINTSTRUCT ps;
            nint hdc = NativeMethods.BeginPaint(hwnd, (nint)(&ps));
            if (hdc == 0)
            {
                return;
            }

            UninstallLayout layout = this.BuildLayout(hwnd);
            this.EnsureFonts(layout.Dpi);

            nint memDc = NativeMethods.CreateCompatibleDC(hdc);
            nint memBmp = NativeMethods.CreateCompatibleBitmap(hdc, layout.Width, layout.Height);
            nint oldBmp = NativeMethods.SelectObject(memDc, memBmp);

            NativeMethods.RECT fullClient = WizardPainter.Rect(0, 0, layout.Width, layout.Height);
            nint bgBrush = NativeMethods.CreateSolidBrush(_theme.Surface);
            _ = NativeMethods.FillRect(memDc, (nint)(&fullClient), bgBrush);
            _ = NativeMethods.DeleteObject(bgBrush);

            (string title, string subtitle) = _currentStep switch
            {
                StepConfirm => (LocalizedText.UninstallStep1Title(_language), LocalizedText.UninstallStep1Subtitle(_language)),
                StepUninstalling => (LocalizedText.UninstallStep2Title(_language), LocalizedText.UninstallStep2Subtitle(_language)),
                _ => (LocalizedText.UninstallStep3Title(_language), LocalizedText.UninstallStep3Subtitle(_language)),
            };

            WizardPainter.DrawHeader(
                memDc,
                layout.Width,
                layout.HeaderBottom,
                layout.Dpi,
                _brandIcon,
                _titleFont,
                _subtitleFont,
                title,
                subtitle,
                _theme);

            switch (_currentStep)
            {
                case StepConfirm:
                    this.PaintConfirmStep(memDc, layout);
                    break;
                case StepUninstalling:
                    this.PaintProgressStep(memDc, layout);
                    break;
                default:
                    this.PaintFinishStep(memDc, layout);
                    break;
            }

            WizardPainter.DrawFooter(memDc, layout.Width, layout.Height, layout.FooterTop, _theme);

            if (_currentStep == StepConfirm)
            {
                WizardPainter.DrawButton(
                    memDc,
                    layout.BtnLangRect,
                    layout.Dpi,
                    _bodyFont,
                    LocalizedText.SwitchLanguageButton(_language),
                    isPrimary: false,
                    isDanger: false,
                    isEnabled: true,
                    isHovered: _hoveredId == HitBtnLang,
                    isPressed: _pressedId == HitBtnLang,
                    isFocused: _focusedId == HitBtnLang,
                    _theme);
            }

            if (_currentStep != StepUninstalling)
            {
                bool isConfirm = _currentStep == StepConfirm;
                WizardPainter.DrawButton(
                    memDc,
                    layout.BtnUninstallRect,
                    layout.Dpi,
                    _boldFont,
                    isConfirm ? LocalizedText.UninstallButton(_language) : LocalizedText.CloseButton(_language),
                    isPrimary: !isConfirm,
                    isDanger: isConfirm,
                    isEnabled: true,
                    isHovered: _hoveredId == HitBtnUninstall,
                    isPressed: _pressedId == HitBtnUninstall,
                    isFocused: _focusedId == HitBtnUninstall,
                    _theme);
            }

            if (_currentStep != StepFinish)
            {
                WizardPainter.DrawButton(
                    memDc,
                    layout.BtnCancelRect,
                    layout.Dpi,
                    _bodyFont,
                    LocalizedText.CancelButton(_language),
                    isPrimary: false,
                    isDanger: false,
                    isEnabled: true,
                    isHovered: _hoveredId == HitBtnCancel,
                    isPressed: _pressedId == HitBtnCancel,
                    isFocused: _focusedId == HitBtnCancel,
                    _theme);
            }

            _ = NativeMethods.BitBlt(hdc, 0, 0, layout.Width, layout.Height, memDc, 0, 0, NativeMethods.SrcCopy);
            _ = NativeMethods.SelectObject(memDc, oldBmp);
            _ = NativeMethods.DeleteObject(memBmp);
            _ = NativeMethods.DeleteDC(memDc);
            _ = NativeMethods.EndPaint(hwnd, (nint)(&ps));
        }
    }

    private void PaintConfirmStep(nint hdc, UninstallLayout layout)
    {
        WizardPainter.DrawRoundedBox(hdc, layout.InfoCardRect, NativeMethods.ScaleDpi(10, layout.Dpi), _theme.Card, _theme.CardBorder);

        int innerPad = NativeMethods.ScaleDpi(18, layout.Dpi);
        int left = layout.InfoCardRect.left + innerPad;
        int right = layout.InfoCardRect.right - innerPad;

        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        nint oldFont = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);
        NativeMethods.RECT titleRect = WizardPainter.Rect(left, layout.InfoCardRect.top + NativeMethods.ScaleDpi(14, layout.Dpi), right, layout.InfoCardRect.top + NativeMethods.ScaleDpi(36, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.UninstallLocationTitle(_language), -1, (nint)(&titleRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine);
        }

        _ = NativeMethods.SelectObject(hdc, _smallFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);
        string body = LocalizedText.UninstallLocationBody(_language, _initialArgs.InstallDir, InstallPaths.PlayerDataDirectory());
        NativeMethods.RECT bodyRect = WizardPainter.Rect(left, layout.InfoCardRect.top + NativeMethods.ScaleDpi(40, layout.Dpi), right, layout.InfoCardRect.bottom - NativeMethods.ScaleDpi(12, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, body, -1, (nint)(&bodyRect), NativeMethods.DtLeft | NativeMethods.DtWordBreak | NativeMethods.DtNoPrefix);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);

        WizardPainter.DrawCheckboxRow(
            hdc,
            layout.CheckPurgeModsRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.PurgeModsCheckbox(_language),
            isChecked: _purgeMods,
            isHovered: _hoveredId == HitCheckPurgeMods,
            isDanger: false,
            isFocused: _focusedId == HitCheckPurgeMods,
            _theme);

        WizardPainter.DrawCheckboxRow(
            hdc,
            layout.CheckPurgePlayerRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.PurgePlayerDataCheckbox(_language),
            isChecked: _purgePlayerData,
            isHovered: _hoveredId == HitCheckPurgePlayerData,
            isDanger: true,
            isFocused: _focusedId == HitCheckPurgePlayerData,
            _theme);
    }

    private void PaintProgressStep(nint hdc, UninstallLayout layout)
    {
        DeploymentStage stage;
        string status;
        double progress;
        lock (_stateLock)
        {
            stage = _stage;
            status = _statusText;
            progress = _progress;
        }

        NativeMethods.RECT cardRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.FooterTop - NativeMethods.ScaleDpi(20, layout.Dpi));
        WizardPainter.DrawRoundedBox(hdc, cardRect, NativeMethods.ScaleDpi(12, layout.Dpi), _theme.Card, _theme.CardBorder);

        int innerPad = NativeMethods.ScaleDpi(22, layout.Dpi);
        int left = cardRect.left + innerPad;
        int right = cardRect.right - innerPad;

        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        nint oldFont = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);
        NativeMethods.RECT statusRect = WizardPainter.Rect(left, cardRect.top + NativeMethods.ScaleDpi(18, layout.Dpi), right - NativeMethods.ScaleDpi(60, layout.Dpi), cardRect.top + NativeMethods.ScaleDpi(42, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, status, -1, (nint)(&statusRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        string pctText = string.Create(CultureInfo.InvariantCulture, $"{(int)Math.Round(Math.Clamp(progress, 0d, 1d) * 100d)}%");
        _ = NativeMethods.SetTextColor(hdc, _theme.Accent);
        NativeMethods.RECT pctRect = WizardPainter.Rect(right - NativeMethods.ScaleDpi(56, layout.Dpi), cardRect.top + NativeMethods.ScaleDpi(18, layout.Dpi), right, cardRect.top + NativeMethods.ScaleDpi(42, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, pctText, -1, (nint)(&pctRect), NativeMethods.DtRight | NativeMethods.DtSingleLine);
        }

        int barTop = cardRect.top + NativeMethods.ScaleDpi(52, layout.Dpi);
        int barBottom = barTop + NativeMethods.ScaleDpi(12, layout.Dpi);
        WizardPainter.DrawProgressBar(hdc, left, barTop, right, barBottom, progress, _theme);

        string[] stages = LocalizedText.UninstallStageChecklist(_language);
        int activeIdx = stage switch
        {
            DeploymentStage.Preparing => 0,
            DeploymentStage.Downloading => 0,
            DeploymentStage.Registering => 1,
            DeploymentStage.Applying => 2,
            DeploymentStage.Completed => 3,
            _ => 3,
        };

        int rowTop = barBottom + NativeMethods.ScaleDpi(32, layout.Dpi);
        int rowH = NativeMethods.ScaleDpi(34, layout.Dpi);
        for (int i = 0; i < stages.Length; i++)
        {
            int state = i < activeIdx ? 2 : (i == activeIdx ? 1 : 0);
            WizardPainter.DrawChecklistRow(hdc, left, rowTop + (i * rowH), right, rowTop + ((i + 1) * rowH), layout.Dpi, _bodyFont, stages[i], state, _theme);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    private void PaintFinishStep(nint hdc, UninstallLayout layout)
    {
        NativeMethods.RECT cardRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.ContentTop + NativeMethods.ScaleDpi(148, layout.Dpi));
        WizardPainter.DrawRoundedBox(hdc, cardRect, NativeMethods.ScaleDpi(12, layout.Dpi), _theme.Card, _theme.CardBorder);

        int innerPad = NativeMethods.ScaleDpi(22, layout.Dpi);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        nint oldFont = NativeMethods.SelectObject(hdc, _bodyFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);

        string summary = LocalizedText.UninstallFinishSummary(
            _language,
            _purgeMods,
            _purgePlayerData,
            InstallPaths.PlayerDataDirectory());
        NativeMethods.RECT summaryRect = WizardPainter.Rect(
            cardRect.left + innerPad,
            cardRect.top + NativeMethods.ScaleDpi(22, layout.Dpi),
            cardRect.right - innerPad,
            cardRect.bottom - NativeMethods.ScaleDpi(18, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, summary, -1, (nint)(&summaryRect), NativeMethods.DtLeft | NativeMethods.DtWordBreak);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }
}
