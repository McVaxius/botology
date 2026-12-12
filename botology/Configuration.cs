using Dalamud.Configuration;
using System;
using System.Collections.Generic;

namespace botology;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public string UiLanguage { get; set; } = "en";
    public uint UiAccentRgb { get; set; } = 0x1CC9E6;
    public AethertekUI.MaterialColorSettings UiColors { get; set; } = new();
    public bool UiStylingEnabled { get; set; } = true;
    private int uiHighlightContrastPercent = 50;
    public int UiHighlightContrastPercent
    {
        get => uiHighlightContrastPercent;
        set => uiHighlightContrastPercent = System.Math.Clamp(value, 0, 100);
    }
    public bool UiWindowsLocked { get; set; }
    public bool UiSoundsMuted { get; set; } = true;
    public bool UiCompact { get; set; } = true;
    public bool UiShowTitlebarStatus { get; set; } = true;
    public bool UiDetailedTitlebarStatus { get; set; } = true;
    public bool UiCompactVisibleOnMainWindow { get; set; }
    public bool UiTransparencyVisibleOnMainWindow { get; set; }
    public bool UiCompactDefaultsApplied { get; set; }
    [Newtonsoft.Json.JsonExtensionData]
    public System.Collections.Generic.Dictionary<string, Newtonsoft.Json.Linq.JToken>? AdditionalSettings { get; set; }

    internal bool ApplyCompactDefaults()
    {
        if (UiCompactDefaultsApplied) return false;
        UiCompact = true;
        UiCompactVisibleOnMainWindow = UiTransparencyVisibleOnMainWindow = false;
        UiCompactDefaultsApplied = true;
        return true;
    }
    public bool UiLanguageVisibleOnMainWindow { get; set; } = true;
    public bool UiTransparencyEnabled { get; set; } = true;
    private int uiWindowOpacityPercent = 100;
    public int UiWindowOpacityPercent { get => uiWindowOpacityPercent; set => uiWindowOpacityPercent = System.Math.Clamp(value, 10, 100); }
    public bool UiAutoFade { get; set; } = true;
    private int uiFadedOpacityPercent = 50;
    public int UiFadedOpacityPercent { get => uiFadedOpacityPercent; set => uiFadedOpacityPercent = System.Math.Clamp(value, 10, 100); }
    private int uiUnfocusedDelaySeconds = 10;
    public int UiUnfocusedDelaySeconds { get => uiUnfocusedDelaySeconds; set => uiUnfocusedDelaySeconds = System.Math.Clamp(value, 0, 3600); }
    public bool PluginEnabled { get; set; } = true;
    public bool DtrBarEnabled { get; set; } = true;
    public int DtrBarMode { get; set; } = 1;
    public string DtrIconEnabled { get; set; } = "\uE044";
    public string DtrIconDisabled { get; set; } = "\uE04C";
    public bool ToastNotifications { get; set; } = true;
    public bool ToastOnMasterCatalogChange { get; set; } = true;
    public bool DisablePopupWarnings { get; set; }
    public bool BlockingPopupNotifications { get; set; } = false;
    public bool OpenWindowOnAssessmentChange { get; set; } = false;
    public bool OpenMainWindowOnLoad { get; set; } = false;
    public bool EnablePeriodicMasterCatalogChecks { get; set; } = true;
    public bool EnableGlobalDtrControls { get; set; } = false;
    public int MasterCatalogCheckIntervalMinutes { get; set; } = 60;
    public bool HideUninstalledPlugins { get; set; } = false;
    public bool ShowOnlyGreenPlugins { get; set; } = false;
    public bool ShowOnlyYellowPlugins { get; set; } = false;
    public bool ShowOnlyRedPlugins { get; set; } = false;
    public bool ShowOnlyPluginsWithDtrEntry { get; set; } = false;
    public bool ShowInstalledColumn { get; set; } = true;
    public bool ShowUpdateColumn { get; set; } = true;
    public bool ShowRepoColumn { get; set; } = true;
    public bool ShowAiColumn { get; set; } = true;
    public bool ShowDtrColumn { get; set; } = true;
    public bool ShowNotesColumn { get; set; } = true;
    public bool ShowDetailedNotes { get; set; } = true;
    public bool ShowIgnoreColumn { get; set; } = true;
    public bool ShowDownloadsColumn { get; set; } = false;
    public bool ShowLastUpdateColumn { get; set; } = false;
    public bool ShowDalamudApiLevelColumn { get; set; } = false;
    public bool ShowAuthorColumn { get; set; } = false;
    public string LastProcessedCatalogReleaseId { get; set; } = string.Empty;
    public List<string> IgnoredPluginIds { get; set; } = new();
    public List<string> PinnedRepositories { get; set; } = new();
    public List<string> PinnedAuthors { get; set; } = new();

    internal static Configuration FromSaved(Configuration? saved)=>saved??new Configuration
        { PinnedRepositories=[Services.InstallerCatalog.DefaultPinnedRepository] };

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
