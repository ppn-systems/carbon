// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Installer.Catalog;
using Carbon.Installer.Deployment;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Ui;

internal sealed partial class SetupWindow
{
    private readonly record struct SetupLayout(
        int Width,
        int Height,
        uint Dpi,
        int Pad,
        int HeaderBottom,
        int PillsTop,
        int ContentTop,
        int FooterTop,
        NativeMethods.RECT RadioViRect,
        NativeMethods.RECT RadioEnRect,
        NativeMethods.RECT ReleaseComboRect,
        NativeMethods.RECT BtnRefreshRect,
        NativeMethods.RECT LocationCardRect,
        NativeMethods.RECT CheckDesktopRect,
        NativeMethods.RECT CheckStartMenuRect,
        NativeMethods.RECT CheckLaunchNowRect,
        NativeMethods.RECT BtnBackRect,
        NativeMethods.RECT BtnNextRect,
        NativeMethods.RECT BtnCancelRect);

    private SetupLayout BuildLayout(nint hwnd)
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
        int pillsTop = headerBottom + NativeMethods.ScaleDpi(14, dpi);
        int contentTop = pillsTop + NativeMethods.ScaleDpi(42, dpi);
        int footerH = NativeMethods.ScaleDpi(60, dpi);
        int footerTop = height - footerH;

        int radioH = NativeMethods.ScaleDpi(62, dpi);
        int radioGap = NativeMethods.ScaleDpi(12, dpi);
        NativeMethods.RECT radioViRect = WizardPainter.Rect(pad, contentTop + NativeMethods.ScaleDpi(28, dpi), width - pad, contentTop + NativeMethods.ScaleDpi(28, dpi) + radioH);
        NativeMethods.RECT radioEnRect = WizardPainter.Rect(pad, radioViRect.bottom + radioGap, width - pad, radioViRect.bottom + radioGap + radioH);

        int releaseBoxTop = contentTop + NativeMethods.ScaleDpi(24, dpi);
        int refreshW = NativeMethods.ScaleDpi(92, dpi);
        int gap = NativeMethods.ScaleDpi(10, dpi);
        int comboH = NativeMethods.ScaleDpi(36, dpi);
        NativeMethods.RECT releaseComboRect = WizardPainter.Rect(pad, releaseBoxTop, width - pad - refreshW - gap, releaseBoxTop + comboH);
        NativeMethods.RECT btnRefreshRect = WizardPainter.Rect(width - pad - refreshW, releaseBoxTop, width - pad, releaseBoxTop + comboH);

        int locCardTop = releaseComboRect.bottom + NativeMethods.ScaleDpi(14, dpi);
        int locCardH = NativeMethods.ScaleDpi(94, dpi);
        NativeMethods.RECT locationCardRect = WizardPainter.Rect(pad, locCardTop, width - pad, locCardTop + locCardH);

        int checkTop = locationCardRect.bottom + NativeMethods.ScaleDpi(16, dpi);
        int checkH = NativeMethods.ScaleDpi(38, dpi);
        int checkGap = NativeMethods.ScaleDpi(8, dpi);
        NativeMethods.RECT checkDesktopRect = WizardPainter.Rect(pad, checkTop, width - pad, checkTop + checkH);
        NativeMethods.RECT checkStartMenuRect = WizardPainter.Rect(pad, checkDesktopRect.bottom + checkGap, width - pad, checkDesktopRect.bottom + checkGap + checkH);

        NativeMethods.RECT checkLaunchNowRect = WizardPainter.Rect(pad, contentTop + NativeMethods.ScaleDpi(152, dpi), width - pad, contentTop + NativeMethods.ScaleDpi(194, dpi));

        int btnW = NativeMethods.ScaleDpi(110, dpi);
        int btnH = NativeMethods.ScaleDpi(32, dpi);
        int btnY = footerTop + ((footerH - btnH) / 2);
        NativeMethods.RECT btnCancelRect = WizardPainter.Rect(width - pad - btnW, btnY, width - pad, btnY + btnH);
        NativeMethods.RECT btnNextRect = WizardPainter.Rect(btnCancelRect.left - gap - btnW, btnY, btnCancelRect.left - gap, btnY + btnH);
        NativeMethods.RECT btnBackRect = WizardPainter.Rect(btnNextRect.left - gap - btnW, btnY, btnNextRect.left - gap, btnY + btnH);

        return new SetupLayout(
            width,
            height,
            dpi,
            pad,
            headerBottom,
            pillsTop,
            contentTop,
            footerTop,
            radioViRect,
            radioEnRect,
            releaseComboRect,
            btnRefreshRect,
            locationCardRect,
            checkDesktopRect,
            checkStartMenuRect,
            checkLaunchNowRect,
            btnBackRect,
            btnNextRect,
            btnCancelRect);
    }

    private int HitTest(nint hwnd, int x, int y)
    {
        SetupLayout layout = this.BuildLayout(hwnd);

        if (_currentStep == StepLanguage)
        {
            if (WizardPainter.Contains(layout.RadioViRect, x, y))
            {
                return HitRadioVi;
            }

            if (WizardPainter.Contains(layout.RadioEnRect, x, y))
            {
                return HitRadioEn;
            }
        }
        else if (_currentStep == StepOptions)
        {
            if (!_isLoadingCatalog && _catalog.Count > 0 && WizardPainter.Contains(layout.ReleaseComboRect, x, y))
            {
                return HitComboRelease;
            }

            if (!_isLoadingCatalog && WizardPainter.Contains(layout.BtnRefreshRect, x, y))
            {
                return HitBtnRefresh;
            }

            if (WizardPainter.Contains(layout.CheckDesktopRect, x, y))
            {
                return HitCheckDesktop;
            }

            if (WizardPainter.Contains(layout.CheckStartMenuRect, x, y))
            {
                return HitCheckStartMenu;
            }
        }
        else if (_currentStep == StepFinish && WizardPainter.Contains(layout.CheckLaunchNowRect, x, y))
        {
            return HitCheckLaunchNow;
        }

        if (_currentStep == StepOptions && WizardPainter.Contains(layout.BtnBackRect, x, y))
        {
            return HitBtnBack;
        }

        if (_currentStep != StepInstalling && this.IsNextEnabled() && WizardPainter.Contains(layout.BtnNextRect, x, y))
        {
            return HitBtnNext;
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
        _monoFont = NativeMethods.CreateFontW(-NativeMethods.ScaleDpi(12, dpi), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Consolas");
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

            SetupLayout layout = this.BuildLayout(hwnd);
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
                StepLanguage => (LocalizedText.Step1Title(_language), LocalizedText.Step1Subtitle(_language)),
                StepOptions => (LocalizedText.Step2Title(_language), LocalizedText.Step2Subtitle(_language)),
                StepInstalling => (LocalizedText.Step3Title(_language), LocalizedText.Step3Subtitle(_language)),
                _ => (LocalizedText.Step4Title(_language), LocalizedText.Step4Subtitle(_language)),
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

            WizardPainter.DrawStepPills(
                memDc,
                layout.Width,
                layout.PillsTop,
                layout.Dpi,
                _smallFont,
                LocalizedText.SetupStepPills(_language),
                _currentStep,
                _theme);

            switch (_currentStep)
            {
                case StepLanguage:
                    this.PaintLanguageStep(memDc, layout);
                    break;
                case StepOptions:
                    this.PaintOptionsStep(memDc, layout);
                    break;
                case StepInstalling:
                    this.PaintInstallingStep(memDc, layout);
                    break;
                default:
                    this.PaintFinishStep(memDc, layout);
                    break;
            }

            WizardPainter.DrawFooter(memDc, layout.Width, layout.Height, layout.FooterTop, _theme);

            if (_currentStep == StepOptions)
            {
                WizardPainter.DrawButton(
                    memDc,
                    layout.BtnBackRect,
                    layout.Dpi,
                    _bodyFont,
                    LocalizedText.BackButton(_language),
                    isPrimary: false,
                    isDanger: false,
                    isEnabled: true,
                    isHovered: _hoveredId == HitBtnBack,
                    isPressed: _pressedId == HitBtnBack,
                    isFocused: _focusedId == HitBtnBack,
                    _theme);
            }

            if (_currentStep != StepInstalling)
            {
                string nextText = _currentStep switch
                {
                    StepOptions => LocalizedText.InstallButton(_language),
                    StepFinish => LocalizedText.FinishButton(_language),
                    _ => LocalizedText.NextButton(_language),
                };

                WizardPainter.DrawButton(
                    memDc,
                    layout.BtnNextRect,
                    layout.Dpi,
                    _boldFont,
                    nextText,
                    isPrimary: true,
                    isDanger: false,
                    isEnabled: this.IsNextEnabled(),
                    isHovered: _hoveredId == HitBtnNext,
                    isPressed: _pressedId == HitBtnNext,
                    isFocused: _focusedId == HitBtnNext,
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

    private void PaintLanguageStep(nint hdc, SetupLayout layout)
    {
        nint oldFont = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);

        NativeMethods.RECT promptRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.ContentTop + NativeMethods.ScaleDpi(22, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.LanguagePrompt(_language), -1, (nint)(&promptRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);

        WizardPainter.DrawRadioCard(
            hdc,
            layout.RadioViRect,
            layout.Dpi,
            _boldFont,
            _smallFont,
            LocalizedText.LanguageVietnameseOption,
            LocalizedText.LanguageVietnameseSub,
            isSelected: _language == UiLanguage.Vietnamese,
            isHovered: _hoveredId == HitRadioVi,
            isFocused: _focusedId == HitRadioVi,
            _theme);

        WizardPainter.DrawRadioCard(
            hdc,
            layout.RadioEnRect,
            layout.Dpi,
            _boldFont,
            _smallFont,
            LocalizedText.LanguageEnglishOption,
            LocalizedText.LanguageEnglishSub,
            isSelected: _language == UiLanguage.English,
            isHovered: _hoveredId == HitRadioEn,
            isFocused: _focusedId == HitRadioEn,
            _theme);
    }

    private void PaintOptionsStep(nint hdc, SetupLayout layout)
    {
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);
        nint oldFont = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);
        NativeMethods.RECT verLblRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.ContentTop + NativeMethods.ScaleDpi(20, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.VersionLabel(_language), -1, (nint)(&verLblRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine);
        }

        IReadOnlyList<ReleaseEntry> items;
        lock (_stateLock)
        {
            items = _catalog;
        }

        string releaseText;
        if (_isLoadingCatalog)
        {
            releaseText = LocalizedText.LoadingVersions(_language);
        }
        else if (items.Count > 0)
        {
            int idx = Math.Clamp(_selectedReleaseIndex, 0, items.Count - 1);
            releaseText = items[idx].FormatLabel(_language, isRecommended: idx == 0);
        }
        else
        {
            releaseText = _catalogError ?? LocalizedText.FormatError(new ReleaseNotFoundException("empty"), _language);
        }

        uint comboFill = _hoveredId == HitComboRelease ? _theme.CardHover : _theme.Card;
        uint comboBorder = _focusedId == HitComboRelease ? _theme.Accent : _theme.CardBorder;
        WizardPainter.DrawRoundedBox(hdc, layout.ReleaseComboRect, NativeMethods.ScaleDpi(8, layout.Dpi), comboFill, comboBorder, _focusedId == HitComboRelease ? 2 : 1);

        _ = NativeMethods.SelectObject(hdc, _bodyFont);
        _ = NativeMethods.SetTextColor(hdc, items.Count > 0 || _isLoadingCatalog ? _theme.Ink : _theme.Danger);
        int textInset = NativeMethods.ScaleDpi(14, layout.Dpi);
        int chevronW = NativeMethods.ScaleDpi(28, layout.Dpi);
        NativeMethods.RECT comboTextRect = WizardPainter.Rect(
            layout.ReleaseComboRect.left + textInset,
            layout.ReleaseComboRect.top,
            layout.ReleaseComboRect.right - chevronW,
            layout.ReleaseComboRect.bottom);
        unsafe
        {
            _ = NativeMethods.DrawTextW(
                hdc,
                releaseText,
                -1,
                (nint)(&comboTextRect),
                NativeMethods.DtLeft | NativeMethods.DtVCenter | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);
        NativeMethods.RECT chevronRect = WizardPainter.Rect(
            layout.ReleaseComboRect.right - chevronW,
            layout.ReleaseComboRect.top,
            layout.ReleaseComboRect.right - NativeMethods.ScaleDpi(8, layout.Dpi),
            layout.ReleaseComboRect.bottom);
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, "▾", -1, (nint)(&chevronRect), NativeMethods.DtCenter | NativeMethods.DtVCenter | NativeMethods.DtSingleLine);
        }

        WizardPainter.DrawButton(
            hdc,
            layout.BtnRefreshRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.RefreshButton(_language),
            isPrimary: false,
            isDanger: false,
            isEnabled: !_isLoadingCatalog,
            isHovered: _hoveredId == HitBtnRefresh,
            isPressed: _pressedId == HitBtnRefresh,
            isFocused: _focusedId == HitBtnRefresh,
            _theme);

        WizardPainter.DrawRoundedBox(
            hdc,
            layout.LocationCardRect,
            NativeMethods.ScaleDpi(10, layout.Dpi),
            _theme.Card,
            _theme.CardBorder);

        int innerPad = NativeMethods.ScaleDpi(16, layout.Dpi);
        int cardLeft = layout.LocationCardRect.left + innerPad;
        int cardRight = layout.LocationCardRect.right - innerPad;

        _ = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);
        NativeMethods.RECT locTitleRect = WizardPainter.Rect(cardLeft, layout.LocationCardRect.top + NativeMethods.ScaleDpi(10, layout.Dpi), cardRight, layout.LocationCardRect.top + NativeMethods.ScaleDpi(30, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.CanonicalLocationLabel(_language), -1, (nint)(&locTitleRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine);
        }

        _ = NativeMethods.SelectObject(hdc, _monoFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Accent);
        NativeMethods.RECT pathRect = WizardPainter.Rect(cardLeft, layout.LocationCardRect.top + NativeMethods.ScaleDpi(32, layout.Dpi), cardRight, layout.LocationCardRect.top + NativeMethods.ScaleDpi(52, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, _canonicalInstallDir, -1, (nint)(&pathRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        double reqMb = items.Count > 0
            ? items[Math.Clamp(_selectedReleaseIndex, 0, items.Count - 1)].Archive.SizeBytes / (1024d * 1024d)
            : 0d;
        _ = Deployment.VolumeSpace.TryGetFreeBytes(_canonicalInstallDir, out ulong freeBytes);
        string diskText = items.Count > 0
            ? LocalizedText.DiskSpaceSummary(_language, reqMb, freeBytes)
            : LocalizedText.CanonicalLocationNote(_language);

        _ = NativeMethods.SelectObject(hdc, _smallFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);
        NativeMethods.RECT diskRect = WizardPainter.Rect(cardLeft, layout.LocationCardRect.top + NativeMethods.ScaleDpi(55, layout.Dpi), cardRight, layout.LocationCardRect.top + NativeMethods.ScaleDpi(73, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, diskText, -1, (nint)(&diskRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtNoPrefix | NativeMethods.DtEndEllipsis);
        }

        NativeMethods.RECT noteRect = WizardPainter.Rect(cardLeft, layout.LocationCardRect.top + NativeMethods.ScaleDpi(73, layout.Dpi), cardRight, layout.LocationCardRect.bottom - NativeMethods.ScaleDpi(6, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.CanonicalLocationNote(_language), -1, (nint)(&noteRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtNoPrefix | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);

        WizardPainter.DrawCheckboxRow(
            hdc,
            layout.CheckDesktopRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.DesktopShortcutCheckbox(_language),
            isChecked: _createDesktopShortcut,
            isHovered: _hoveredId == HitCheckDesktop,
            isDanger: false,
            isFocused: _focusedId == HitCheckDesktop,
            _theme);

        WizardPainter.DrawCheckboxRow(
            hdc,
            layout.CheckStartMenuRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.StartMenuShortcutCheckbox(_language),
            isChecked: _createStartMenuShortcut,
            isHovered: _hoveredId == HitCheckStartMenu,
            isDanger: false,
            isFocused: _focusedId == HitCheckStartMenu,
            _theme);
    }

    private void PaintInstallingStep(nint hdc, SetupLayout layout)
    {
        DeploymentStage stage;
        string status;
        string detail;
        double progress;
        lock (_stateLock)
        {
            stage = _installStage;
            status = _installStatus;
            detail = _installDetail;
            progress = _installProgress;
        }

        NativeMethods.RECT cardRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.FooterTop - NativeMethods.ScaleDpi(18, layout.Dpi));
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

        _ = NativeMethods.SelectObject(hdc, _smallFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);
        NativeMethods.RECT detailRect = WizardPainter.Rect(left, barBottom + NativeMethods.ScaleDpi(10, layout.Dpi), right, barBottom + NativeMethods.ScaleDpi(30, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, detail, -1, (nint)(&detailRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        string[] stages = LocalizedText.SetupStageChecklist(_language);
        int activeIdx = stage switch
        {
            DeploymentStage.Preparing => 0,
            DeploymentStage.Downloading => 1,
            DeploymentStage.Applying => 2,
            DeploymentStage.Registering => 3,
            DeploymentStage.Completed => 4,
            _ => 4,
        };

        int rowTop = barBottom + NativeMethods.ScaleDpi(42, layout.Dpi);
        int rowH = NativeMethods.ScaleDpi(30, layout.Dpi);
        for (int i = 0; i < stages.Length; i++)
        {
            int state = i < activeIdx ? 2 : (i == activeIdx ? 1 : 0);
            WizardPainter.DrawChecklistRow(hdc, left, rowTop + (i * rowH), right, rowTop + ((i + 1) * rowH), layout.Dpi, _bodyFont, stages[i], state, _theme);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);
    }

    private void PaintFinishStep(nint hdc, SetupLayout layout)
    {
        NativeMethods.RECT cardRect = WizardPainter.Rect(layout.Pad, layout.ContentTop, layout.Width - layout.Pad, layout.ContentTop + NativeMethods.ScaleDpi(136, layout.Dpi));
        WizardPainter.DrawRoundedBox(hdc, cardRect, NativeMethods.ScaleDpi(12, layout.Dpi), _theme.Card, _theme.CardBorder);

        int innerPad = NativeMethods.ScaleDpi(20, layout.Dpi);
        int emblemSize = NativeMethods.ScaleDpi(36, layout.Dpi);
        int ex = cardRect.left + innerPad;
        int ey = cardRect.top + NativeMethods.ScaleDpi(22, layout.Dpi);

        nint pen = NativeMethods.CreatePen(0, 1, _theme.Accent);
        nint brush = NativeMethods.CreateSolidBrush(_theme.Accent);
        nint oldPen = NativeMethods.SelectObject(hdc, pen);
        nint oldBrush = NativeMethods.SelectObject(hdc, brush);
        _ = NativeMethods.Ellipse(hdc, ex, ey, ex + emblemSize, ey + emblemSize);
        _ = NativeMethods.SelectObject(hdc, oldPen);
        _ = NativeMethods.SelectObject(hdc, oldBrush);
        _ = NativeMethods.DeleteObject(pen);
        _ = NativeMethods.DeleteObject(brush);

        nint checkPen = NativeMethods.CreatePen(0, Math.Max(2, NativeMethods.ScaleDpi(3, layout.Dpi)), _theme.AccentInk);
        oldPen = NativeMethods.SelectObject(hdc, checkPen);
        _ = NativeMethods.MoveToEx(hdc, ex + NativeMethods.ScaleDpi(9, layout.Dpi), ey + NativeMethods.ScaleDpi(19, layout.Dpi), 0);
        _ = NativeMethods.LineTo(hdc, ex + NativeMethods.ScaleDpi(16, layout.Dpi), ey + NativeMethods.ScaleDpi(26, layout.Dpi));
        _ = NativeMethods.LineTo(hdc, ex + NativeMethods.ScaleDpi(27, layout.Dpi), ey + NativeMethods.ScaleDpi(12, layout.Dpi));
        _ = NativeMethods.SelectObject(hdc, oldPen);
        _ = NativeMethods.DeleteObject(checkPen);

        int textLeft = ex + emblemSize + NativeMethods.ScaleDpi(16, layout.Dpi);
        int textRight = cardRect.right - innerPad;
        _ = NativeMethods.SetBkMode(hdc, NativeMethods.TransparentBkMode);

        nint oldFont = NativeMethods.SelectObject(hdc, _boldFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.Ink);
        NativeMethods.RECT headRect = WizardPainter.Rect(textLeft, cardRect.top + NativeMethods.ScaleDpi(22, layout.Dpi), textRight, cardRect.top + NativeMethods.ScaleDpi(46, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.FinishSummaryHeadline(_language, _installedVersion), -1, (nint)(&headRect), NativeMethods.DtLeft | NativeMethods.DtSingleLine | NativeMethods.DtEndEllipsis);
        }

        _ = NativeMethods.SelectObject(hdc, _smallFont);
        _ = NativeMethods.SetTextColor(hdc, _theme.MutedInk);
        NativeMethods.RECT bodyRect = WizardPainter.Rect(textLeft, cardRect.top + NativeMethods.ScaleDpi(50, layout.Dpi), textRight, cardRect.bottom - NativeMethods.ScaleDpi(16, layout.Dpi));
        unsafe
        {
            _ = NativeMethods.DrawTextW(hdc, LocalizedText.FinishSummaryDetail(_language, _canonicalInstallDir), -1, (nint)(&bodyRect), NativeMethods.DtLeft | NativeMethods.DtWordBreak);
        }

        _ = NativeMethods.SelectObject(hdc, oldFont);

        WizardPainter.DrawCheckboxRow(
            hdc,
            layout.CheckLaunchNowRect,
            layout.Dpi,
            _bodyFont,
            LocalizedText.LaunchNowCheckbox(_language),
            isChecked: _launchAfter,
            isHovered: _hoveredId == HitCheckLaunchNow,
            isDanger: false,
            isFocused: _focusedId == HitCheckLaunchNow,
            _theme);
    }
}
