using AethertekUI;
using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace botology.Windows;

public sealed class ConfigWindow : PositionedWindow, IDisposable
{
    private readonly AethertekUI.Dalamud.MaterialSupportLog supportLog = new();
    private static readonly string[] DtrModes = { "Text only", "Icon + text", "Icon only" };
    private readonly IBotologyUi plugin;
    internal Action<string,Vector2,Vector2>? MeasureBounds { get; set; }

    public ConfigWindow(Plugin plugin) : this((IBotologyUi)plugin) { }

    internal ConfigWindow(IBotologyUi plugin)
        : base($"{PluginInfo.DisplayName} Settings##Config",ImGuiWindowFlags.HorizontalScrollbar)
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(700f, 520f),
            MaximumSize = new Vector2(1500f, 1300f),
        };
    }

    public void Dispose()
    {
    }

    public override void PostDraw()
    {
        base.PostDraw();
        UiGui.PaintTitleWithImageAndStatus(this, PluginInfo.DisplayName + " " + UiText.T("Settings"), status: plugin.TitlebarStatus);
    }

    public override void Draw()
    {
        DrawWindowChrome();
        UiGui.TitleWithButtons(PluginInfo.DisplayName+" Settings",PluginInfo.DisplayName+" "+UiText.T("Settings"), this);
        using var font=UiText.Font(UiFontRole.Body);
        using var controls=AethertekUI.MaterialControls.Push(BotologyPresentation.Controls(34));
        using var lcars=MaterialSkin.NativeButtonStyle();
        BotologyPresentation.LcarsHeader(UiText.T("Settings"));
        BotologyPresentation.LcarsOwnerFrame(1);
        var settingsRoot = ImGui.GetID("");
        using var tabs = MaterialTabs.Begin("BotologySettingsTabs", new[] { UiText.T("Settings"), UiText.T("Window appearance") }, ImGuiTabBarFlags.FittingPolicyScroll);
        if (tabs.Visible)
        {
            using (var general = UiGui.TabItem(UiText.T("Settings") + "###Settings", ImGuiTabItemFlags.NoPushId))
                if (general.Visible)
                {
                    ImGuiP.PushOverrideID(settingsRoot);
                    try { DrawGeneralSettings(); }
                    finally { ImGui.PopID(); }
                }
            using (var appearance = UiGui.TabItem(UiText.T("Window appearance") + "###WindowAppearance", ImGuiTabItemFlags.NoPushId))
            {
                MeasureBounds?.Invoke("appearance-tab",ImGui.GetItemRectMin(),ImGui.GetItemRectMax());
                if (appearance.Visible)
                {
                    ImGuiP.PushOverrideID(settingsRoot);
                    try { plugin.DrawWindowAppearanceSettings(); }
                    finally { ImGui.PopID(); }
                }
            }
        }
        FinalizePendingWindowPlacement();
    }

    private void DrawGeneralSettings()
    {
        if(MaterialTheme.Current.IsLcars || MaterialTheme.Current.IsCyberpunk)
            MaterialSkin.Heading(MaterialTheme.Current.IsCyberpunk ? UiText.T("Settings").ToUpper(UiText.Current.Culture) : UiText.T("Settings"),1);
        supportLog.Draw(Plugin.PluginInterface, key => UiText.T(key),
            path => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true }), ex => Plugin.Log.Error(ex, "Dalamud log export failed."), Plugin.CommandManager);
        var cfg = plugin.Configuration;

        var enabled = cfg.PluginEnabled;
        if (UiGui.Checkbox("Plugin enabled", ref enabled))
            plugin.SetPluginEnabled(enabled, printStatus: true);

        var dtr = cfg.DtrBarEnabled;
        if (UiGui.Checkbox("Show DTR bar entry", ref dtr))
        {
            cfg.DtrBarEnabled = dtr;
            cfg.Save();
            plugin.UpdateDtrBar();
        }

        var mode = cfg.DtrBarMode;
        if (UiGui.Combo("DTR mode", ref mode, DtrModes, DtrModes.Length))
        {
            cfg.DtrBarMode = mode;
            cfg.Save();
            plugin.UpdateDtrBar();
        }

        var onIcon = cfg.DtrIconEnabled;
        if (UiGui.InputText("DTR enabled glyph", ref onIcon, 8))
        {
            cfg.DtrIconEnabled = onIcon.Length <= 3 ? onIcon : onIcon[..3];
            cfg.Save();
            plugin.UpdateDtrBar();
        }

        var offIcon = cfg.DtrIconDisabled;
        if (UiGui.InputText("DTR disabled glyph", ref offIcon, 8))
        {
            cfg.DtrIconDisabled = offIcon.Length <= 3 ? offIcon : offIcon[..3];
            cfg.Save();
            plugin.UpdateDtrBar();
        }

        if (UiGui.SmallButton("DTR manager"))
            plugin.OpenDtrManagerUi();
        ImGui.SameLine();
        if (UiGui.SmallButton("XLSettings Server Info Bar"))
            plugin.OpenServerInfoBarSettings();

        var toastNotifications = cfg.ToastNotifications;
        if (UiGui.Checkbox("Toast warnings on changes", ref toastNotifications))
        {
            cfg.ToastNotifications = toastNotifications;
            cfg.Save();
        }

        var masterToastNotifications = cfg.ToastOnMasterCatalogChange;
        if (UiGui.Checkbox("Toast for catalog notes affecting installed plugins.", ref masterToastNotifications))
        {
            cfg.ToastOnMasterCatalogChange = masterToastNotifications;
            cfg.Save();
        }

        var disablePopups = cfg.DisablePopupWarnings;
        if (UiGui.Checkbox("Disable popup warnings", ref disablePopups))
        {
            cfg.DisablePopupWarnings = disablePopups;
            cfg.Save();
        }

        var popupNotifications = cfg.BlockingPopupNotifications;
        if (UiGui.Checkbox("Show popups for yellow warnings too###Popup box that requires OK", ref popupNotifications))
        {
            cfg.BlockingPopupNotifications = popupNotifications;
            cfg.Save();
        }

        var openWindow = cfg.OpenWindowOnAssessmentChange;
        if (UiGui.Checkbox("Open the plugin window on changes", ref openWindow))
        {
            cfg.OpenWindowOnAssessmentChange = openWindow;
            cfg.Save();
        }

        var openOnLoad = cfg.OpenMainWindowOnLoad;
        if (UiGui.Checkbox("Open main window on load", ref openOnLoad))
        {
            cfg.OpenMainWindowOnLoad = openOnLoad;
            cfg.Save();
        }

        var periodicChecks = cfg.EnablePeriodicMasterCatalogChecks;
        if (UiGui.Checkbox("Enable periodic master catalog checks", ref periodicChecks))
        {
            cfg.EnablePeriodicMasterCatalogChecks = periodicChecks;
            cfg.Save();
            plugin.RescheduleMasterCatalogCheck();
        }

        var intervalMinutes = Math.Max(1, cfg.MasterCatalogCheckIntervalMinutes);
        if (UiGui.InputInt("Master catalog check interval (minutes)", ref intervalMinutes))
        {
            cfg.MasterCatalogCheckIntervalMinutes = Math.Max(1, intervalMinutes);
            cfg.Save();
            plugin.RescheduleMasterCatalogCheck();
        }

        if (UiGui.SmallButton("Reload master now"))
            plugin.RefreshMasterCatalog(force: true, silent: false);
        ImGui.SameLine();
        if (UiGui.SmallButton("Open DATA editor"))
            plugin.OpenCatalogEditorUi();
        ImGui.SameLine();
        if (UiGui.SmallButton("Open DATA folder"))
            plugin.OpenCatalogFolder();

        ImGui.Separator();
        var refreshInfo = plugin.GetCatalogRefreshInfo();
        MaterialText.TextWrapped(UiText.T("The grid uses live installed, enabled, update-available, and DTR detection from Dalamud. Direct plugin DTR config is used first; live DTR entries use the same Server Info Bar visibility data as XLSettings."));
        MaterialText.TextWrapped(UiText.T("Ignore flags remove rows from alert calculations but keep them visible in the grid as blue rows."));
        MaterialText.TextWrapped(UiText.T("Special thanks to Canto who cooked most of the initial dataset and proposed categorizations. "));
        //MaterialText.TextWrapped($"Master source: {refreshInfo.SourceUrl ?? "Unknown"}");
        MaterialText.TextWrapped(UiText.F("Last master check: {0}",UiText.Date(refreshInfo.LastCheckedUtc)));
        MaterialText.TextWrapped(UiText.F("Last master update: {0}",UiText.Date(refreshInfo.LastUpdatedUtc)));

    }
}
