// SPDX-License-Identifier: Apache-2.0
// Copyright (C) 2026 ArchCracker contributors

using ArchCracker.Desktop.Services;

namespace ArchCracker.Desktop.ViewModels;

public sealed class MaskHelpViewModel
{
    private readonly ILocalizationService _localization;

    public MaskHelpViewModel(ILocalizationService localization)
    {
        _localization = localization;
    }

    public string TitleText => _localization["help.mask.title"];
    public string UsageText => _localization["help.mask.usage"];
    public string TokensTitle => _localization["help.mask.tokens.title"];
    public string TokensText => _localization["help.mask.tokens"];
    public string CustomTitle => _localization["help.mask.custom.title"];
    public string CustomText => _localization["help.mask.custom"];
    public string ExampleText => _localization["help.mask.example"];
    public string CloseLabel => _localization["view.close"];
}
