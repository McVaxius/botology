using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using AethertekUI;
using AethertekUI.Dalamud;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.Game.Gui.Dtr;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.IoC;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Utility;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using botology.Models;
using botology.Services;
using botology.Windows;

namespace botology;

public sealed partial class Plugin : IDalamudPlugin, IBotologyUi
{
    private const string ReviewScriptResourceName = "botology.review_catalog.py";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IDtrBar DtrBar { get; private set; } = null!;
    [PluginService] internal static IToastGui ToastGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;

    AethertekUI.MaterialTitlebarStatus? IBotologyUi.TitlebarStatus => TitlebarStatus;

    internal AethertekUI.MaterialTitlebarStatus? TitlebarStatus
        => Configuration.UiShowTitlebarStatus ? drawPassTitlebarStatus : null;

    private AethertekUI.MaterialTitlebarStatus? drawPassTitlebarStatus;

    private AethertekUI.MaterialTitlebarStatus BuildTitlebarStatus()
    {
        var rows = CaptureRows();
        var state = UiText.T(Configuration.PluginEnabled ? "Alerts on" : "Alerts off");
        var issues = rows.Count(row => row.IsAssessable && !row.Ignored && row.Assessment.Severity != AssessmentSeverity.Green);
        var issueText = UiText.F("{0} issues", issues);
        var loaded = UiText.F("{0} loaded", rows.Count(row => row.IsLoaded));
        var concise = state + " \u00b7 " + (issues > 0 ? issueText + " \u00b7 " : "") + loaded;
        var details = state + " \u00b7 " + (issues > 0 ? issueText + " \u00b7 " : "") + loaded;
        var tooltip = details + "\n" + UiText.Alert(rows);
        return new(Configuration.UiDetailedTitlebarStatus ? details : concise, concise, tooltip,
            issues > 0 ? AethertekUI.MaterialTheme.Current.Colors.Error : AethertekUI.MaterialTheme.Current.Colors.OnSurfaceVariant);
    }

    public Configuration Configuration { get; }
    public PluginManagerBridge PluginManagerBridge { get; }
    public DtrVisibilityBridge DtrVisibilityBridge { get; }
    public RepositoryMetadataService RepositoryMetadataService { get; }
    public CatalogChangelogService ChangelogService { get; }
    public WindowSystem WindowSystem { get; } = new(PluginInfo.InternalName);

    private readonly MainWindow mainWindow;
    private readonly ConfigWindow configWindow;
    private readonly DtrManagerWindow dtrManagerWindow;
    private readonly CatalogEditorWindow catalogEditorWindow;
    private MaterialTheme uiTheme = null!;
    private readonly MaterialUiSoundPlayer uiSoundPlayer = new();
    private readonly Dictionary<Dalamud.Interface.Windowing.Window, TitleBarButton> soundTitleButtons = new();
    private bool appliedUiSoundEnabled;
    private readonly Dictionary<Dalamud.Interface.Windowing.Window, AethertekUI.Dalamud.MaterialAppearanceTitleBar> appearanceTitleBars = new();
    private readonly MaterialWindowFold fontStatusFold = new();
    private readonly MaterialWindowDecorations fontStatusDecorations = new();
    private readonly Dictionary<string, MaterialWindowOpacity> windowOpacities = new();
    private BotologyFonts uiFonts = null!;
    private UiText uiText = null!;
    private MaterialTextHost? uiTextHost;
    private string appliedLanguage = "";
    private uint appliedAccent;
    private System.Numerics.Vector3 accentDraft;
    private MaterialColorSettings colorDraft = new();
    private MaterialColorSettings? appliedColors;
    private MaterialColorSettings? appliedSavedColors;
    private AethertekUI.MaterialOptions<string> languageOptions = null!;
    private int checkedFontGeneration=-1;
    private bool fontIssueLogged;

    private IDtrBarEntry? dtrEntry;
    private DateTime nextAssessmentCheckUtc = DateTime.MinValue;
    private DateTime nextMasterCatalogCheckUtc = DateTime.MinValue;
    private string lastAssessmentFingerprint = string.Empty;
    private string lastPopupAssessmentFingerprint = string.Empty;
    private string? pendingBlockingAlertMessage;
    private bool shouldOpenBlockingAlertPopup;

    public Plugin()
    {
        var savedConfiguration=PluginInterface.GetPluginConfig() as Configuration;
        Configuration = Configuration.FromSaved(savedConfiguration);
        if (Configuration.ApplyCompactDefaults() || savedConfiguration is null) Configuration.Save();
        ApplyAppearance();
        PluginManagerBridge = new PluginManagerBridge(PluginInterface, CommandManager, Log);
        DtrVisibilityBridge = new DtrVisibilityBridge(PluginInterface, DtrBar, Log);
        RepositoryMetadataService = new RepositoryMetadataService(Log);
        ChangelogService = new CatalogChangelogService(PluginInterface.GetPluginConfigDirectory(), Log);
        RepositoryLinkCatalog.Reload();

        mainWindow = new MainWindow(this);
        configWindow = new ConfigWindow(this);
        dtrManagerWindow = new DtrManagerWindow(this);
        catalogEditorWindow = new CatalogEditorWindow(this);

        WindowSystem.AddWindow(mainWindow);
        WindowSystem.AddWindow(configWindow);
        WindowSystem.AddWindow(dtrManagerWindow);
        WindowSystem.AddWindow(catalogEditorWindow);

        RegisterCommands();

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.ResizeBuffers += ReleaseGlassResources;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        Framework.Update += OnFrameworkUpdate;

        SetupDtrBar();
        UpdateDtrBar();
        RescheduleMasterCatalogCheck();

        if (Configuration.OpenMainWindowOnLoad)
            OpenMainUi();

        Log.Information("[botology] Plugin loaded.");
    }

    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.ResizeBuffers -= ReleaseGlassResources;
        ReleaseWindowResources();
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;

        UnregisterCommands();
        WindowSystem.RemoveAllWindows();
        dtrEntry?.Remove();

        RepositoryMetadataService.Dispose();
        ChangelogService.Dispose();
        catalogEditorWindow.Dispose();
        dtrManagerWindow.Dispose();
        configWindow.Dispose();
        mainWindow.Dispose();
        uiSoundPlayer.Dispose();
        uiText.Dispose();
    }

    private void DrawUiContent()
    {
        using var text = uiText.Enter();
        var textHost = uiTextHost!;
        using var shapedText = textHost.Push();
        if(!uiFonts.Ready)
        {
            if(!fontIssueLogged && uiFonts.LoadException is { } error) { Log.Error(error,"[botology] Required UI fonts failed to load.");fontIssueLogged=true; }
            // Do not silently present temporary host fonts as the finished UI.
            DrawFontStatus(uiFonts.LoadException is null);
            return;
        }
        if(checkedFontGeneration!=uiFonts.Generation)
        {
            try
            {
                var generation=uiFonts.Generation;
                foreach (var role in Enum.GetValues<UiFontRole>())
                    textHost.Renderer.CheckGlyphs(uiText.RequiredText, BotologyPresentation.AtlasHeight(role) * ImGuiHelpers.GlobalScale);
                uiFonts.CheckGlyphs(uiText.RequiredText.Select(MaterialText.NativeGlyphText));
                var hindiLabel = UiText.Languages.Single(l => l.Code == "hi").Name;
                var hindiAvailable = true;
                foreach (var size in Enum.GetValues<UiFontRole>())
                    hindiAvailable &= textHost.Renderer.TryCheckGlyphs([hindiLabel], BotologyPresentation.AtlasHeight(size) * ImGuiHelpers.GlobalScale, out _);
                languageOptions.Replace(UiText.Languages.Select(l => new MaterialOption<string>(l.Code, l.Code,
                    l.Code == "hi" && !hindiAvailable ? "Hindi (unavailable)" : l.Name,
                    l.Code == "hi" && !hindiAvailable)).ToArray());
                checkedFontGeneration=generation;
            }
            catch(Exception ex) { if(!fontIssueLogged) { Log.Error(ex,"[botology] Required UI glyph coverage failed.");fontIssueLogged=true; } DrawFontStatus(false);return; }
        }
        using var theme = MaterialTheme.Push(uiTheme, ImGuiHelpers.GlobalScale, Configuration.UiStylingEnabled ? MaterialStyleMode.ColorsOnly : MaterialStyleMode.Native);
        using var geometry=Configuration.UiStylingEnabled ? BotologyPresentation.PushHostGeometry(ImGuiHelpers.GlobalScale, Configuration.UiCompact) : default;
        using var chrome = MaterialWindowChrome.Push();
        PrepareAppearanceTitleBars(WindowSystem);
        try
        {
            drawPassTitlebarStatus = Configuration.UiShowTitlebarStatus ? BuildTitlebarStatus() : null;
            WindowSystem.Draw();
        }
        finally { drawPassTitlebarStatus = null; }
        foreach (var (owner, titlebar) in appearanceTitleBars)
        {
            PrepareWindowBackground(owner.WindowName);
            titlebar.DrawPopups();
        }
        foreach (var window in WindowSystem.Windows)
            if (window.IsOpen) ApplyWindowOpacity(window.WindowName);
    }

    private void DrawFontStatus(bool loading)
    {
        using var background = MaterialSkin.PushBackgroundRenderer(null, false, 0);
        using var statusPalette = MaterialTheme.Push(uiTheme, ImGuiHelpers.GlobalScale, Configuration.UiStylingEnabled ? MaterialStyleMode.ColorsOnly : MaterialStyleMode.Native);
        using var statusChrome = MaterialWindowChrome.Push();
        ImGui.SetNextWindowSize(new Vector2(460 * ImGuiHelpers.GlobalScale, 0), ImGuiCond.Always);
        fontStatusFold.PreDraw("Botology##FontStatus", null, null, reducedMotion: !Configuration.UiStylingEnabled,
            prepareDecorations: Configuration.UiStylingEnabled ? fontStatusDecorations.Prepare : null);
        bool statusVisible;
        var statusFlags = ImGuiWindowFlags.AlwaysAutoResize;
        if (Configuration.UiWindowsLocked) statusFlags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        using (var backdrop = MaterialSkin.BackdropStyle())
            statusVisible = ImGui.Begin("Botology##FontStatus", statusFlags);
        try
        {
            if (statusVisible)
            {
                if (Configuration.UiStylingEnabled) fontStatusDecorations.Paint();
                MaterialSkin.Backdrop();
                ImGui.TextWrapped(appliedLanguage == "hi" && !loading ? "Hindi UI fonts are unavailable. Use English to continue."
                    : loading ? "Loading UI fonts..." : "UI fonts failed to load. See the plugin log.");
                if (appliedLanguage == "hi" && !loading && (BotologyPresentation.IsMaterial
                        ? UiGui.Button("Use English", "Use English") : ImGui.Button("Use English")))
                {
                    Configuration.UiLanguage = "en";
                    Configuration.Save();
                }
            }
        }
        finally
        {
            ImGui.End();
            if (Configuration.UiStylingEnabled) fontStatusDecorations.Paint();
            fontStatusFold.PostDraw();
            ApplyWindowOpacity("Botology##FontStatus");
        }
    }

    private void ApplyAppearance()
    {
        var language=UiText.Languages.Any(l=>l.Code==Configuration.UiLanguage)?Configuration.UiLanguage:"en";
        if(language!=appliedLanguage)
        {
            uiFonts?.Dispose();
            uiFonts = null!;
            uiText?.Dispose();
            uiText = new(language, role => uiFonts.Push(role));
            languageOptions=new(UiText.Languages.Select(l=>new MaterialOption<string>(l.Code,l.Code,l.Name)).ToArray());
            appliedLanguage=language;
            checkedFontGeneration=-1;
            fontIssueLogged=false;
        }
        var savedColors = Configuration.UiColors ?? new MaterialColorSettings();
        if (savedColors != appliedSavedColors)
        {
            colorDraft = savedColors;
            appliedSavedColors = savedColors;
        }
        if(uiTheme is null || (Configuration.UiAccentRgb & 0xFFFFFF)!=appliedAccent || colorDraft != appliedColors)
        {
            appliedAccent=Configuration.UiAccentRgb & 0xFFFFFF;
            appliedColors = colorDraft;
            uiTheme=BotologyPresentation.Theme(appliedAccent, colorDraft);
            uiTheme.Feedback=PlayUiSound;
            var color=BotologyPresentation.Rgb(appliedAccent);
            accentDraft=new(color.X,color.Y,color.Z);
        }
        uiTheme.HighlightContrastPercent = Configuration.UiHighlightContrastPercent;
        uiTheme.Density = Configuration.UiCompact ? MaterialDensity.Compact : MaterialDensity.Standard;
        var soundEnabled=uiTheme.IsLcars && !Configuration.UiSoundsMuted;
        if(appliedUiSoundEnabled && !soundEnabled) uiSoundPlayer?.Stop();
        appliedUiSoundEnabled=soundEnabled;
    }

    private void PlayUiSound(MaterialUiSoundCue cue)
    {
        if(uiTheme.IsLcars && !Configuration.UiSoundsMuted) uiSoundPlayer?.TryPlay(cue);
    }

    internal void SetUiSoundsMuted(bool muted)
    {
        Configuration.UiSoundsMuted=muted;
        if(muted) uiSoundPlayer?.Stop();
        Configuration.Save();
    }

    public void DrawAppearanceSelector()
    {
        var language=appliedLanguage;
        using var controls=MaterialControls.Push(BotologyPresentation.Controls(28,18));
        var changed = new MaterialAppearanceChange(false,
            MaterialAppearanceSelector.DrawLanguage("appearance", ref language, languageOptions));
        if(changed.AccentChanged) Configuration.UiAccentRgb=((uint)Math.Clamp((int)MathF.Round(accentDraft.X*255),0,255)<<16)
            |((uint)Math.Clamp((int)MathF.Round(accentDraft.Y*255),0,255)<<8)|(uint)Math.Clamp((int)MathF.Round(accentDraft.Z*255),0,255);
        if(changed.LanguageChanged) Configuration.UiLanguage=language;
        if(changed.AccentChanged || changed.LanguageChanged) Configuration.Save();
    }

    public void OpenMainUi()
    {
        ReloadRepositoryLinks(silent: true);
        mainWindow.IsOpen = true;
        QueueRepositoryMetadataRefresh();
    }

    public void ToggleMainUi()
    {
        if (!mainWindow.IsOpen)
        {
            OpenMainUi();
            return;
        }

        mainWindow.Toggle();
    }

    public void OpenConfigUi()
    {
        ReloadRepositoryLinks(silent: true);
        configWindow.IsOpen = true;
        QueueRepositoryMetadataRefresh();
    }

    public void OpenDtrManagerUi()
    {
        dtrManagerWindow.IsOpen = true;
    }

    public void OpenCatalogEditorUi()
    {
        ReloadRepositoryLinks(silent: true);
        catalogEditorWindow.IsOpen = true;
    }

    public void ToggleConfigUi() => configWindow.Toggle();

    public void SetPluginEnabled(bool enabled, bool printStatus = false)
    {
        Configuration.PluginEnabled = enabled;
        Configuration.Save();
        UpdateDtrBar();

        if (printStatus)
            PrintStatus(enabled ? "Plugin enabled." : "Plugin disabled.");
    }

    public void ResetWindowPositions()
    {
        mainWindow.QueueResetToOrigin();
        configWindow.QueueResetToOrigin();
        catalogEditorWindow.QueueResetToOrigin();
        mainWindow.IsOpen = true;
        configWindow.IsOpen = true;
        catalogEditorWindow.IsOpen = true;
        PrintStatus("Queued all Botology windows to reset to 1,1.");
    }

    public void JumpWindows()
    {
        mainWindow.QueueRandomVisibleJump();
        configWindow.QueueRandomVisibleJump();
        catalogEditorWindow.QueueRandomVisibleJump();
        mainWindow.IsOpen = true;
        configWindow.IsOpen = true;
        catalogEditorWindow.IsOpen = true;
        PrintStatus("Queued a random visible jump for the Botology windows.");
    }

    public void OpenUrl(string url)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[botology] Failed to open URL.");
            PrintStatus($"Could not open link: {url}");
        }
    }

    public void PrintStatus(string message) => ChatGui.Print($"[{PluginInfo.DisplayName}] {message}");

    private string FormatAlertSummary(IEnumerable<PluginAssessmentRow> rows)
    {
        using var text = uiText.Enter();
        return UiText.Alert(rows);
    }

    public void RunTextCommand(string command)
    {
        if (!CommandManager.ProcessCommand(command))
            PrintStatus($"Could not run command: {command}");
    }

    public void ReloadRepositoryLinks(bool silent = false)
    {
        RepositoryLinkCatalog.Reload();
        RepositoryMetadataService.InvalidateRefreshThrottle();
        lastAssessmentFingerprint = string.Empty;
        nextAssessmentCheckUtc = DateTime.MinValue;
        QueueRepositoryMetadataRefresh();

        if (!silent)
            PrintStatus("Reloaded local master cache and overlay files.");
    }

    public IReadOnlyList<PluginAssessmentRow> CaptureRows()
    {
        var rows = CaptureBaseRows();
        return rows
            .Select(row => ApplyPatchCompatibilityAssessment(row with { Metadata = RepositoryMetadataService.GetCachedMetadata(row) }))
            .ToArray();
    }

    public IReadOnlyList<PluginCatalogEntry> CaptureCatalogEntries()
        => BotologyCatalog.Entries;

    public IReadOnlyList<PluginCatalogEntry> CaptureMasterCatalogEntries()
        => RepositoryLinkCatalog.GetMasterEntries(BotologyCatalog.FallbackEntries);

    public IReadOnlyList<PluginCatalogEntry> CaptureOverlayCatalogEntries()
        => RepositoryLinkCatalog.GetOverlayEntries(BotologyCatalog.FallbackEntries);

    public IReadOnlyList<string> CaptureDeletedCatalogIds()
        => RepositoryLinkCatalog.GetDeletedIds(BotologyCatalog.FallbackEntries);

    public IReadOnlyList<PluginCatalogEntry> CaptureCatalogEditorEntries()
        => CaptureCatalogEntries()
            .Concat(RepositoryLinkCatalog.GetHiddenMasterEntries(BotologyCatalog.FallbackEntries))
            .OrderBy(entry => entry.Category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public IReadOnlyList<string> GetKnownCatalogIds()
        => RepositoryLinkCatalog.GetKnownIds(BotologyCatalog.FallbackEntries);

    public PluginCatalogEntry? GetMasterCatalogEntry(string id)
        => RepositoryLinkCatalog.GetMasterEntry(id, BotologyCatalog.FallbackEntries);

    public PluginCatalogEntry? GetOverlayCatalogEntry(string id)
        => RepositoryLinkCatalog.GetOverlayEntry(id, BotologyCatalog.FallbackEntries);

    public CatalogRefreshInfo GetCatalogRefreshInfo()
        => RepositoryLinkCatalog.GetRefreshInfo();

    public IReadOnlyList<CatalogRelease> CaptureCatalogReleases()
        => ChangelogService.GetReleases();

    public void SaveCatalogEntry(PluginCatalogEntry entry)
    {
        RepositoryLinkCatalog.SaveOverlayEntry(entry, BotologyCatalog.FallbackEntries);
        RepositoryMetadataService.InvalidateRefreshThrottle();
        lastAssessmentFingerprint = string.Empty;
        nextAssessmentCheckUtc = DateTime.MinValue;
        QueueRepositoryMetadataRefresh();
        PrintStatus($"Saved local overlay row for {entry.DisplayName}.");
    }

    public bool ReplaceWithMasterData(string id)
    {
        var removed = RepositoryLinkCatalog.RemoveOverlayEntry(id, BotologyCatalog.FallbackEntries);
        if (removed)
        {
            RepositoryMetadataService.InvalidateRefreshThrottle();
            lastAssessmentFingerprint = string.Empty;
            nextAssessmentCheckUtc = DateTime.MinValue;
            QueueRepositoryMetadataRefresh();
        }

        return removed;
    }

    public bool HideMasterCatalogEntry(string id)
    {
        var hidden = RepositoryLinkCatalog.HideMasterEntry(id, BotologyCatalog.FallbackEntries);
        if (hidden)
        {
            RepositoryMetadataService.InvalidateRefreshThrottle();
            lastAssessmentFingerprint = string.Empty;
            nextAssessmentCheckUtc = DateTime.MinValue;
            QueueRepositoryMetadataRefresh();
        }

        return hidden;
    }

    public bool RestoreMasterCatalogEntry(string id)
    {
        var restored = RepositoryLinkCatalog.RestoreMasterEntry(id, BotologyCatalog.FallbackEntries);
        if (restored)
        {
            RepositoryMetadataService.InvalidateRefreshThrottle();
            lastAssessmentFingerprint = string.Empty;
            nextAssessmentCheckUtc = DateTime.MinValue;
            QueueRepositoryMetadataRefresh();
        }

        return restored;
    }

    public int DropAllLocalCatalogChanges()
    {
        var removedCount = RepositoryLinkCatalog.ClearOverlayEntries(BotologyCatalog.FallbackEntries);
        if (removedCount > 0)
        {
            RepositoryMetadataService.InvalidateRefreshThrottle();
            lastAssessmentFingerprint = string.Empty;
            nextAssessmentCheckUtc = DateTime.MinValue;
            QueueRepositoryMetadataRefresh();
            PrintStatus($"Dropped {removedCount} local catalog change rows.");
        }

        return removedCount;
    }

    public bool PrepareCatalogUploadPackage()
    {
        var overlayEntries = CaptureOverlayCatalogEntries();
        var deletedIds = CaptureDeletedCatalogIds();
        if (overlayEntries.Count == 0 && deletedIds.Count == 0)
        {
            PrintStatus("There are no local catalog changes to prepare for interactive review.");
            return false;
        }

        try
        {
            var scriptPath = EnsureReviewScriptInstalled();
            var refreshInfo = GetCatalogRefreshInfo();
            var outputDirectory = Path.Combine(RepositoryLinkCatalog.GetCatalogDirectory(), "upload-prep", DateTime.Now.ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(outputDirectory);

            var masterPath = Path.Combine(outputDirectory, "master.json");
            var localPath = Path.Combine(outputDirectory, "local.json");
            var uploadPath = Path.Combine(outputDirectory, "plugin-repository-links.json");
            var reportPath = Path.Combine(outputDirectory, "review-report.json");

            RepositoryLinkCatalog.ExportCatalogManifest(masterPath, CaptureMasterCatalogEntries(), writeToEntriesArray: false, sourceUrl: refreshInfo.SourceUrl);
            RepositoryLinkCatalog.ExportCatalogManifest(localPath, overlayEntries, writeToEntriesArray: true, deletedIds: deletedIds);
            RepositoryLinkCatalog.ExportCatalogManifest(uploadPath, CaptureCatalogEntries(), writeToEntriesArray: false, sourceUrl: refreshInfo.SourceUrl);

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/k py \"{scriptPath}\" \"{masterPath}\" \"{localPath}\" --output \"{reportPath}\"",
                WorkingDirectory = outputDirectory,
                UseShellExecute = true,
            });

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{outputDirectory}\"",
                UseShellExecute = true,
            });

            PrintStatus($"Prepared local upload-prep package in {outputDirectory}. No upload was sent; use the command window to approve or deny each changed row.");
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[botology] Failed to prepare the catalog upload package.");
            PrintStatus($"Could not prepare the catalog upload package: {ex.Message}");
            return false;
        }
    }

    public bool OpenCatalogScriptFolder()
    {
        try
        {
            var scriptPath = EnsureReviewScriptInstalled();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{scriptPath}\"",
                UseShellExecute = true,
            });

            PrintStatus("Opened the folder containing review_catalog.py.");
            return true;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[botology] Failed to open the review script folder.");
            PrintStatus($"Could not open the review script folder: {ex.Message}");
            return false;
        }
    }

    public void OpenCatalogFolder()
    {
        var folder = RepositoryLinkCatalog.GetCatalogDirectory();
        if (string.IsNullOrWhiteSpace(folder))
        {
            PrintStatus("Could not locate the catalog folder.");
            return;
        }

        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{folder}\"",
                UseShellExecute = true,
            });

            PrintStatus("Opened the Botology catalog folder.");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[botology] Failed to open catalog folder.");
            PrintStatus("Could not open the Botology catalog folder.");
        }
    }

    private string EnsureReviewScriptInstalled()
    {
        var toolsDirectory = Path.Combine(RepositoryLinkCatalog.GetCatalogDirectory(), "tools");
        Directory.CreateDirectory(toolsDirectory);

        var scriptPath = Path.Combine(toolsDirectory, "review_catalog.py");
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ReviewScriptResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ReviewScriptResourceName}' was not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: false);
        var scriptContents = reader.ReadToEnd();

        if (!File.Exists(scriptPath) || !string.Equals(File.ReadAllText(scriptPath), scriptContents, StringComparison.Ordinal))
            File.WriteAllText(scriptPath, scriptContents, Encoding.UTF8);

        return scriptPath;
    }

    public void RefreshMasterCatalog(bool force = false, bool silent = false)
        => _ = RefreshMasterCatalogAsync(force, silent);

    public void RescheduleMasterCatalogCheck()
    {
        if (!Configuration.EnablePeriodicMasterCatalogChecks)
        {
            nextMasterCatalogCheckUtc = DateTime.MaxValue;
            return;
        }

        var intervalMinutes = Math.Max(1, Configuration.MasterCatalogCheckIntervalMinutes);
        var nextCheck = RepositoryLinkCatalog.GetNextAutomaticCheckUtc(TimeSpan.FromMinutes(intervalMinutes)).UtcDateTime;
        nextMasterCatalogCheckUtc = nextCheck <= DateTime.UtcNow
            ? DateTime.UtcNow
            : nextCheck;
    }

    public void SetHideUninstalledPlugins(bool hide)
    {
        Configuration.HideUninstalledPlugins = hide;
        Configuration.Save();
    }

    public void SetGlobalDtrControlsEnabled(bool enabled)
    {
        Configuration.EnableGlobalDtrControls = enabled;
        Configuration.Save();
        PrintStatus("Global DTR controls are always available.");
    }

    public void SetIgnored(string id, bool ignored)
    {
        Configuration.IgnoredPluginIds.RemoveAll(existing => existing.Equals(id, StringComparison.OrdinalIgnoreCase));
        if (ignored)
            Configuration.IgnoredPluginIds.Add(id);

        Configuration.Save();
    }

    public void ToggleTrackedPlugin(PluginRuntimeState runtimeState)
    {
        var targetState = !runtimeState.IsLoaded;
        if (!PluginManagerBridge.TrySetPluginEnabled(runtimeState, targetState, out var error))
        {
            PrintStatus(error);
            return;
        }

        PrintStatus($"{runtimeState.DisplayName} {(targetState ? "enabled" : "disabled")}.");
        nextAssessmentCheckUtc = DateTime.MinValue;
    }

    public IReadOnlyList<DtrEntrySnapshot> CaptureDtrEntries()
        => DtrVisibilityBridge.CaptureEntries();

    public bool TryGetGlobalDtrEntry(PluginAssessmentRow row, out DtrEntrySnapshot? entry)
    {
        var entries = CaptureDtrEntries();
        return TryGetGlobalDtrEntry(row, entries, out entry);
    }

    public bool TryGetGlobalDtrEntry(
        PluginAssessmentRow row,
        IReadOnlyList<DtrEntrySnapshot> entries,
        out DtrEntrySnapshot? entry)
    {
        entry = null;
        if (row.RuntimeState == null)
            return false;

        entry = DtrVisibilityBridge.FindBestMatch(row.RuntimeState, row.Entry, entries);
        return entry != null;
    }

    public void SetGlobalDtrEntryVisible(string title, bool visible)
    {
        if (!DtrVisibilityBridge.TrySetUserVisible(title, visible, out var message))
        {
            PrintStatus(message);
            return;
        }

        PrintStatus(message);
    }

    public void MoveGlobalDtrEntry(string title, int delta)
    {
        if (!DtrVisibilityBridge.TryMove(title, delta, out var message))
        {
            PrintStatus(message);
            return;
        }

        PrintStatus(message);
    }

    public void OpenServerInfoBarSettings(string? searchText = null)
    {
        if (DtrVisibilityBridge.TryOpenServerInfoBarSettings(searchText, out _))
            return;

        RunTextCommand("/xlsettings");
    }

    public void ToggleTrackedPluginDtr(PluginRuntimeState runtimeState, bool enabled)
    {
        if (!PluginManagerBridge.TrySetDtrBarEnabled(runtimeState, enabled, out var error))
        {
            PrintStatus(error);
            return;
        }

        PrintStatus($"{runtimeState.DisplayName} DTR {(enabled ? "enabled" : "disabled")}.");
        nextAssessmentCheckUtc = DateTime.MinValue;
    }

    public bool TryGetBlockingAlert(out string message, out bool shouldOpenPopup)
    {
        message = pendingBlockingAlertMessage ?? string.Empty;
        shouldOpenPopup = !Configuration.DisablePopupWarnings && shouldOpenBlockingAlertPopup
            && !string.IsNullOrWhiteSpace(pendingBlockingAlertMessage);
        shouldOpenBlockingAlertPopup = false;
        return !string.IsNullOrWhiteSpace(pendingBlockingAlertMessage);
    }

    public void AcknowledgeBlockingAlert()
        => pendingBlockingAlertMessage = null;

    public void UpdateDtrBar()
    {
        if (dtrEntry == null)
            return;

        dtrEntry.Shown = Configuration.DtrBarEnabled;
        if (!Configuration.DtrBarEnabled)
            return;

        var glyph = Configuration.PluginEnabled ? Configuration.DtrIconEnabled : Configuration.DtrIconDisabled;
        var state = Configuration.PluginEnabled ? "On" : "Off";
        dtrEntry.Text = Configuration.DtrBarMode switch
        {
            1 => new SeString(new TextPayload($"{glyph} BOT")),
            2 => new SeString(new TextPayload(glyph)),
            _ => new SeString(new TextPayload($"BOT: {state}")),
        };
        dtrEntry.Tooltip = new SeString(new TextPayload($"{PluginInfo.DisplayName} {state}. Click to open the manager."));
    }

    private async Task RefreshMasterCatalogAsync(bool force, bool silent)
    {
        var masterRefreshTask = RepositoryLinkCatalog.RefreshMasterCatalogAsync(BotologyCatalog.FallbackEntries, force);
        var changelogRefreshTask = ChangelogService.RefreshAsync();
        await Task.WhenAll(masterRefreshTask, changelogRefreshTask).ConfigureAwait(false);

        var result = await masterRefreshTask.ConfigureAwait(false);
        var changelogResult = await changelogRefreshTask.ConfigureAwait(false);
        RepositoryMetadataService.InvalidateRefreshThrottle();
        lastAssessmentFingerprint = string.Empty;
        nextAssessmentCheckUtc = DateTime.MinValue;
        QueueRepositoryMetadataRefresh();
        RescheduleMasterCatalogCheck();

        if (changelogResult.HasValidRemoteData)
            ProcessCatalogReleaseNotifications();

        if (!silent || result.Changed)
            PrintStatus(result.Message);
    }

    private void ProcessCatalogReleaseNotifications()
    {
        var evaluation = CatalogChangelogService.EvaluateNotifications(
            CaptureCatalogReleases(),
            Configuration.LastProcessedCatalogReleaseId,
            CaptureMasterCatalogEntries(),
            PluginManagerBridge.CaptureSnapshot());
        if (!evaluation.HasNewRelease)
            return;

        if (Configuration.ToastOnMasterCatalogChange && evaluation.InstalledPluginNames.Count > 0)
            ShowOperatorToast(CatalogChangelogService.BuildNotificationMessage(evaluation.InstalledPluginNames));

        Configuration.LastProcessedCatalogReleaseId = evaluation.NewestReleaseId;
        Configuration.Save();
    }

    private IReadOnlyList<PluginAssessmentRow> CaptureBaseRows()
    {
        var ignoredIds = new HashSet<string>(Configuration.IgnoredPluginIds, StringComparer.OrdinalIgnoreCase);
        return BotologyCatalog.BuildRows(PluginManagerBridge.CaptureSnapshot(), ignoredIds);
    }

    internal static PluginAssessmentRow ApplyPatchCompatibilityAssessment(PluginAssessmentRow row)
    {
        if (!row.IsUnavailableForCurrentPatch)
            return row;

        var patchMessage =
            $"Unavailable for current Dalamud API {PluginAssessmentRow.CurrentDalamudApiLevel} (manifest API {row.Metadata!.DalamudApiLevel}).";
        var severity = row.Assessment.Severity == AssessmentSeverity.Green
            ? AssessmentSeverity.Yellow
            : row.Assessment.Severity;
        var summary = row.Assessment.Severity == AssessmentSeverity.Green
            ? patchMessage
            : $"{patchMessage} {row.Assessment.Summary}";
        var details = string.IsNullOrWhiteSpace(row.Assessment.Details)
            ? patchMessage
            : $"{patchMessage}{Environment.NewLine}{Environment.NewLine}{row.Assessment.Details}";

        return row with { Assessment = new AssessmentResult(severity, summary, details)
        {
            UiSummaryKey="Unavailable for current Dalamud API {0} (manifest API {1}).",
            UiSummaryArguments=[PluginAssessmentRow.CurrentDalamudApiLevel,row.Metadata!.DalamudApiLevel!.Value],
            UiUnderlyingAssessment=row.Assessment,
        } };
    }

    private void QueueRepositoryMetadataRefresh()
        => RepositoryMetadataService.QueueRefresh(CaptureBaseRows());

    private void RegisterCommands()
    {
        var helpMessage =
            "/botology: open or toggle the main window.\n" +
            "/botology config: open settings.\n" +
            "/botology dtr: open global DTR manager.\n" +
            "/bot dtron|dtroff: show or hide Botology's DTR entry.\n" +
            "/bot dtronall|dtroffall: show or hide your loaded BotologyUpdates plugins' DTR entries.\n" +
            "/botology ws: reset Botology windows to 1,1.\n" +
            "/botology j: randomize Botology window positions.\n" +
            "/botology status: print the current summary to chat.\n" +
            "/botology on|off: enable or disable the manager.";

        CommandManager.AddHandler(PluginInfo.Command, new CommandInfo(OnCommand) { HelpMessage = helpMessage });
        foreach (var alias in PluginInfo.CommandAliases)
            CommandManager.AddHandler(alias, new CommandInfo(OnCommand) { HelpMessage = helpMessage });
    }

    private void UnregisterCommands()
    {
        CommandManager.RemoveHandler(PluginInfo.Command);
        foreach (var alias in PluginInfo.CommandAliases)
            CommandManager.RemoveHandler(alias);
    }

    private void OnCommand(string command, string arguments)
    {
        var trimmed = arguments.Trim();
        if (trimmed.Equals("dtron", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("dtroff", StringComparison.OrdinalIgnoreCase))
        {
            Configuration.DtrBarEnabled = trimmed.Equals("dtron", StringComparison.OrdinalIgnoreCase);
            Configuration.Save();
            UpdateDtrBar();
            return;
        }

        if (trimmed.Equals("dtronall", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("dtroffall", StringComparison.OrdinalIgnoreCase))
        {
            SetCatalogDtrVisibility(trimmed.Equals("dtronall", StringComparison.OrdinalIgnoreCase));
            return;
        }
        if (trimmed.Equals("lock", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("unlock", StringComparison.OrdinalIgnoreCase))
        { Configuration.UiWindowsLocked = trimmed.Equals("lock", StringComparison.OrdinalIgnoreCase); Configuration.Save(); return; }
        if (trimmed.Equals("style on", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("styling on", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("style off", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("styling off", StringComparison.OrdinalIgnoreCase))
        { Configuration.UiStylingEnabled = trimmed.EndsWith(" on", StringComparison.OrdinalIgnoreCase); Configuration.Save(); return; }
        if (trimmed.Equals("style", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("styling", StringComparison.OrdinalIgnoreCase)) { ToggleUiStyling(); return; }
        if (trimmed.Equals("config", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Equals("settings", StringComparison.OrdinalIgnoreCase))
        {
            OpenConfigUi();
            return;
        }

        if (trimmed.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            SetPluginEnabled(true, printStatus: true);
            return;
        }

        if (trimmed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            SetPluginEnabled(false, printStatus: true);
            return;
        }

        if (trimmed.Equals("status", StringComparison.OrdinalIgnoreCase))
        {
            PrintStatus(FormatAlertSummary(CaptureRows()));
            return;
        }

        if (trimmed.Equals("dtr", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("dtr ", StringComparison.OrdinalIgnoreCase))
        {
            HandleDtrCommand(trimmed.Length == 3 ? string.Empty : trimmed[4..]);
            return;
        }

        if (trimmed.Equals("ws", StringComparison.OrdinalIgnoreCase))
        {
            ResetWindowPositions();
            return;
        }

        if (trimmed.Equals("j", StringComparison.OrdinalIgnoreCase))
        {
            JumpWindows();
            return;
        }

        ToggleMainUi();
    }

    private void SetCatalogDtrVisibility(bool visible)
    {
        var catalog = CaptureMasterCatalogEntries();
        var plugins = PluginManagerBridge.CaptureSnapshot().Plugins;
        var entries = CaptureDtrEntries();
        var appliedEntries = new List<string[]>();
        var failed = 0;

        foreach (var plugin in plugins)
        {
            if (!plugin.IsLoaded)
                continue;

            var internalName = PluginSnapshot.Normalize(plugin.InternalName);
            var ownedEntries = entries.Where(entry =>
                ReferenceEquals(entry.OwnerPluginHandle, plugin.LocalPluginHandle)
                || (entry.OwnerPluginHandle is null && internalName.Length > 0
                    && (internalName == PluginSnapshot.Normalize(entry.OwnerManifestInternalName)
                        || internalName == PluginSnapshot.Normalize(entry.OwnerInternalName)))).ToArray();
            if (ownedEntries.Length == 0)
                continue;

            if (!catalog.Any(candidate => MatchesBulkDtrCatalog(plugin, candidate)))
                continue;

            if (plugin.CanToggleDtr && plugin.DtrBarEnabled != visible
                && !PluginManagerBridge.TrySetDtrBarEnabled(plugin, visible, out var error))
            {
                Log.Warning("{DtrError}", error);
                failed++;
                continue;
            }

            var applied = true;
            foreach (var item in ownedEntries)
            {
                if ((visible ? item.UserHidden : !plugin.CanToggleDtr && !item.UserHidden)
                    && !DtrVisibilityBridge.TrySetUserVisible(item.Title, visible, out var message))
                {
                    Log.Warning("{DtrError}", message);
                    applied = false;
                }
            }

            if (applied)
                appliedEntries.Add(ownedEntries.Select(item => item.Title).ToArray());
            else
                failed++;
        }

        nextAssessmentCheckUtc = DateTime.MinValue;
        var updated = CaptureDtrEntries().ToDictionary(item => item.Title, item => item.EffectiveVisible, StringComparer.Ordinal);
        var verified = appliedEntries.Count(titles => titles.All(title =>
            updated.TryGetValue(title, out var shown) && shown == visible));
        var incomplete = appliedEntries.Count - verified + failed;
        PrintStatus($"DTR {(visible ? "on" : "off")} confirmed for {verified} loaded catalog plugin(s). Incomplete: {incomplete}.");
    }

    internal static bool MatchesBulkDtrCatalog(PluginRuntimeState plugin, PluginCatalogEntry entry)
    {
        if (!plugin.IsLoaded || entry.Id.Equals("bunny_farm_eureka", StringComparison.OrdinalIgnoreCase)
            || entry.RepoUrl?.StartsWith("https://github.com/McVaxius/", StringComparison.OrdinalIgnoreCase) != true)
            return false;

        var internalName = PluginSnapshot.Normalize(plugin.InternalName);
        return internalName.Length > 0
            && entry.MatchTokens.Any(token => PluginSnapshot.Normalize(token) == internalName)
            && (string.IsNullOrWhiteSpace(plugin.RepoUrl)
                || string.Equals(plugin.RepoUrl.TrimEnd('/'), entry.RepoUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
    }

    private void HandleDtrCommand(string arguments)
    {
        var trimmed = arguments.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            OpenDtrManagerUi();
            return;
        }

        var splitIndex = trimmed.IndexOf(' ');
        var verb = splitIndex < 0 ? trimmed : trimmed[..splitIndex];
        var rest = splitIndex < 0 ? string.Empty : trimmed[(splitIndex + 1)..].Trim();

        switch (verb.ToLowerInvariant())
        {
            case "list":
                PrintDtrListToChat();
                return;
            case "settings":
            case "xlsettings":
                OpenServerInfoBarSettings();
                return;
            case "enable":
            case "on":
                PrintStatus("Global DTR controls are always available.");
                OpenDtrManagerUi();
                return;
            case "disable":
            case "off":
                PrintStatus("Global DTR controls are always available.");
                return;
            case "hide":
                SetGlobalDtrEntryVisible(rest, false);
                return;
            case "show":
                SetGlobalDtrEntryVisible(rest, true);
                return;
            case "toggle":
                if (DtrVisibilityBridge.TryToggleUserVisible(rest, out var toggleMessage))
                    PrintStatus(toggleMessage);
                else
                    PrintStatus(toggleMessage);
                return;
            case "up":
                MoveGlobalDtrEntry(rest, -1);
                return;
            case "down":
                MoveGlobalDtrEntry(rest, 1);
                return;
            default:
                OpenDtrManagerUi();
                PrintStatus("DTR command usage: /botology dtr list|hide <title>|show <title>|toggle <title>|up <title>|down <title>|settings.");
                return;
        }
    }

    private void PrintDtrListToChat()
    {
        var entries = CaptureDtrEntries();
        if (entries.Count == 0)
        {
            PrintStatus("No live DTR entries.");
            return;
        }

        foreach (var entry in entries)
            PrintStatus($"{entry.Order + 1}. {entry.Title}: {entry.StateLabel}");
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        UpdateDtrBar();

        if (Configuration.EnablePeriodicMasterCatalogChecks && DateTime.UtcNow >= nextMasterCatalogCheckUtc)
        {
            nextMasterCatalogCheckUtc = DateTime.UtcNow.AddMinutes(Math.Max(1, Configuration.MasterCatalogCheckIntervalMinutes));
            RefreshMasterCatalog(force: false, silent: true);
        }

        if (DateTime.UtcNow < nextAssessmentCheckUtc)
            return;

        nextAssessmentCheckUtc = DateTime.UtcNow.AddSeconds(2);

        if (mainWindow.IsOpen || configWindow.IsOpen || catalogEditorWindow.IsOpen)
            QueueRepositoryMetadataRefresh();

        if (!Configuration.PluginEnabled)
            return;

        UpdateAssessmentNotifications(CaptureRows());
    }

    private void UpdateAssessmentNotifications(IReadOnlyList<PluginAssessmentRow> rows)
    {
        var alertRows = rows
            .Where(row => row.IsAssessable && !row.Ignored && row.Assessment.Severity != AssessmentSeverity.Green)
            .ToList();

        static string Fingerprint(IEnumerable<PluginAssessmentRow> alerts)
            => string.Join("|", alerts.Select(row => $"{row.Entry.Id}:{row.Assessment.Severity}:{row.Assessment.Summary}"));

        var fingerprint = Fingerprint(alertRows);
        if (fingerprint != lastAssessmentFingerprint)
        {
            lastAssessmentFingerprint = fingerprint;
            if (alertRows.Count > 0)
            {
                if (Configuration.ToastNotifications)
                    ToastGui.ShowNormal(new SeString(new TextPayload(FormatAlertSummary(alertRows))));
                if (Configuration.OpenWindowOnAssessmentChange)
                    mainWindow.IsOpen = true;
            }
        }

        if (Configuration.DisablePopupWarnings)
        {
            lastPopupAssessmentFingerprint = string.Empty;
            return;
        }

        var includeYellow = Configuration.BlockingPopupNotifications;
        var popupRows = includeYellow ? alertRows : alertRows.Where(row => row.Assessment.Severity == AssessmentSeverity.Red);
        var popupFingerprint = includeYellow ? fingerprint : Fingerprint(popupRows);
        if (popupFingerprint == lastPopupAssessmentFingerprint)
            return;

        lastPopupAssessmentFingerprint = popupFingerprint;
        if (popupFingerprint.Length == 0)
            return;

        pendingBlockingAlertMessage = FormatAlertSummary(popupRows.OrderByDescending(row => row.Assessment.Severity));
        shouldOpenBlockingAlertPopup = true;
        mainWindow.IsOpen = true;
    }

    private void SetupDtrBar()
    {
        dtrEntry = DtrBar.Get(PluginInfo.DisplayName);
        dtrEntry.OnClick = _ => OpenMainUi();
    }

    private void ShowOperatorToast(string message)
    {
        var payload = new SeString(new TextPayload(message));
        var showQuestMethod = ToastGui.GetType().GetMethod("ShowQuest", new[] { typeof(SeString) });
        if (showQuestMethod != null)
        {
            showQuestMethod.Invoke(ToastGui, new object[] { payload });
            return;
        }

        ToastGui.ShowNormal(payload);
    }

    private void ApplyWindowOpacity(string windowName)
    {
        if (!windowOpacities.TryGetValue(windowName, out var opacity))
            windowOpacities.Add(windowName, opacity = new MaterialWindowOpacity());
        opacity.Apply(windowName, Configuration.UiWindowOpacityPercent / 100f,
            Configuration.UiTransparencyEnabled, Configuration.UiAutoFade,
            Configuration.UiFadedOpacityPercent / 100f, Configuration.UiUnfocusedDelaySeconds);
    }

    internal void DrawTransparencyToggle()
    {
        var enabled = Configuration.UiTransparencyEnabled;
        if (UiGui.Checkbox("Transparency##MainWindow", ref enabled))
        { Configuration.UiTransparencyEnabled = enabled; Configuration.Save(); }
    }

    public void DrawWindowAppearanceSettings()
    {
        if (!MaterialText.CollapsingHeader(UiText.T("Window appearance") + "###UiWindowAppearance")) return;
        DrawUiWindowControls();
        if(uiTheme.IsLcars || uiTheme.IsCyberpunk)
            MaterialSkin.Heading(uiTheme.IsCyberpunk ? UiText.T("Window appearance").ToUpper(UiText.Current.Culture) : UiText.T("Window appearance"),2);
        var showTitlebarStatus = Configuration.UiShowTitlebarStatus;
        if (UiGui.Checkbox(UiText.T("Show titlebar status") + "###UiShowTitlebarStatus", ref showTitlebarStatus))
        { Configuration.UiShowTitlebarStatus = showTitlebarStatus; Configuration.Save(); }
        var detailedTitlebarStatus = Configuration.UiDetailedTitlebarStatus;
        if (UiGui.Checkbox(UiText.T("Detailed titlebar status") + "###UiDetailedTitlebarStatus", ref detailedTitlebarStatus))
        { Configuration.UiDetailedTitlebarStatus = detailedTitlebarStatus; Configuration.Save(); }
        var compact = Configuration.UiCompact;
        if (UiGui.Checkbox("Compact mode", ref compact))
        { Configuration.UiCompact = compact; Configuration.Save(); }
        using (MaterialControls.Push(BotologyPresentation.Controls(28, 18)))
        {
            DrawTitleBarColour();
        }
        DrawAppearanceSelector();
        var muted=Configuration.UiSoundsMuted;
        if(UiGui.Checkbox("Mute UI sounds", ref muted)) SetUiSoundsMuted(muted);
        if(!muted && uiSoundPlayer?.Error is { } soundError) MaterialText.TextWrapped(UiText.T(soundError));
        var compactVisible = Configuration.UiCompactVisibleOnMainWindow;
        if (UiGui.Checkbox("Compact visible on main window", ref compactVisible))
        { Configuration.UiCompactVisibleOnMainWindow = compactVisible; Configuration.Save(); }
        var transparencyVisible = Configuration.UiTransparencyVisibleOnMainWindow;
        if (UiGui.Checkbox("Transparency visible on main window", ref transparencyVisible))
        { Configuration.UiTransparencyVisibleOnMainWindow = transparencyVisible; Configuration.Save(); }
        var languageVisible = Configuration.UiLanguageVisibleOnMainWindow;
        if (UiGui.Checkbox("Language visible on main window", ref languageVisible))
        { Configuration.UiLanguageVisibleOnMainWindow = languageVisible; Configuration.Save(); }
        DrawTransparencySettings();
    }

    private void PrepareAppearanceTitleBars(Dalamud.Interface.Windowing.WindowSystem windows)
    {
        foreach (var window in windows.Windows.OfType<Dalamud.Interface.Windowing.Window>())
        {
            if ((window.Flags & ImGuiWindowFlags.NoTitleBar) != 0) continue;
            if (!appearanceTitleBars.ContainsKey(window))
            {
                appearanceTitleBars.Add(window, AethertekUI.Dalamud.MaterialAppearanceTitleBar.Register(window,
                    () => new(UiText.T("Language"), UiText.T("Compact mode"), UiText.T("Transparency"), UiText.T("Color")),
                    DrawAppearanceSelector,
                    () => { Configuration.UiCompact = !Configuration.UiCompact; Configuration.Save(); },
                    DrawTransparencySettings, DrawTitleBarColour,
                    () => window is global::botology.Windows.MainWindow
                        ? new(Configuration.UiLanguageVisibleOnMainWindow, Configuration.UiCompactVisibleOnMainWindow,
                            Configuration.UiTransparencyVisibleOnMainWindow, true)
                        : new(true, true, true, true)));
                appearanceTitleBars[window].RegisterWindowControls(ToggleUiStyling,
                    () => UiText.T(Configuration.UiStylingEnabled ? "Use native UI" : "Use styled UI"),
                    ToggleWindowLock, () => UiText.T(Configuration.UiWindowsLocked ? "Unlock windows" : "Lock windows"));
            }
            window.AllowBackgroundBlur = false;
            if (window is PositionedWindow positioned)
            {
                positioned.MovementLocked = Configuration.UiWindowsLocked;
                positioned.RenderBackground = Configuration.UiStylingEnabled && (colorDraft.HasBackgroundBlur(colorDraft.Mode)
                    || colorDraft.Mode == MaterialColorMode.Glassmorphism && colorDraft.GlassBackground == MaterialGlassBackground.Image);
                positioned.PrepareBackground = () => PrepareWindowBackground(window.WindowName);
            }
            appearanceTitleBars[window].SetLcarsIcons(uiTheme.IsLcars);
            appearanceTitleBars[window].RefreshVisibility();
            if(!soundTitleButtons.TryGetValue(window,out var sound))
            {
                sound=new()
                {
                    Priority=window.TitleBarButtons.Min(button=>button.Priority)-1,
                    IconOffset=new(2,1),
                    Click=button=> { if(button==ImGuiMouseButton.Left) SetUiSoundsMuted(!Configuration.UiSoundsMuted); },
                    ShowTooltip=()=>MaterialText.SetTooltip(UiText.T(Configuration.UiSoundsMuted ? "Unmute UI sounds" : "Mute UI sounds")),
                };
                soundTitleButtons.Add(window,sound);
            }
            sound.Icon=Configuration.UiSoundsMuted ? Dalamud.Interface.FontAwesomeIcon.VolumeMute : Dalamud.Interface.FontAwesomeIcon.VolumeUp;
            if(uiTheme.IsLcars) { if(!window.TitleBarButtons.Contains(sound)) window.TitleBarButtons.Add(sound); }
            else window.TitleBarButtons.Remove(sound);
        }
    }

    private void DrawTitleBarColour()
    {
        var contrast = Configuration.UiHighlightContrastPercent;
        MaterialText.Text(UiText.T("Highlight contrast"), System.Math.Max(1f, ImGui.GetContentRegionAvail().X));
        ImGui.SetNextItemWidth(MaterialLayout.FitNextItemWidth(280 * MaterialTheme.Metrics.Scale, 120 * MaterialTheme.Metrics.Scale));
        var changed = false;
        using (var field = MaterialSkin.NativeFieldStyle())
        {
            if (ImGui.SliderInt("##UiHighlightContrastPercent", ref contrast, 0, 100, "%d%%", ImGuiSliderFlags.AlwaysClamp))
                Configuration.UiHighlightContrastPercent = contrast;
            changed = ImGui.IsItemDeactivatedAfterEdit();
        }
        MaterialText.Text(UiText.T("Makes controls and selection states more distinct."), System.Math.Max(1f, ImGui.GetContentRegionAvail().X));
        ImGui.Spacing();
        changed |= MaterialAppearanceSelector.DrawColors("appearance", ref colorDraft, ref accentDraft,
                new(UiText.T("Color"), UiText.T("Language"), UiText.T("Teal"), UiText.T("Blue"), UiText.T("Pink"), UiText.T("Custom RGB")),
                new(UiText.T("Auto"), UiText.T("Picker"), UiText.T("Default"), UiText.T("Background, controls and text follow your theme."),
                    UiText.T("Theme colour"), UiText.T("Choose each colour independently."), UiText.T("Background"), UiText.T("Controls"),
                    UiText.T("Text"), UiText.T("Aa  Preview text"), UiText.T("Control"),
                    UiText.T("Switch to Picker to set each colour yourself."), UiText.T("Switch back to Auto to use the automatic theme."))
                {
                    Lcars=UiText.T("LCARS"), LcarsHelp=UiText.T("LCARS panels and outlined controls. Picker colours are retained."),
                    Glassmorphism=UiText.T("Glassmorphism"), Spatial=UiText.T("Spatial"), Cyberpunk=UiText.T("Cyberpunk"),
                    LcarsBar1=UiText.T("LCARS bar 1"), LcarsBar2=UiText.T("LCARS bar 2"), LcarsBar3=UiText.T("LCARS bar 3"),
                    Reset=UiText.T("Reset"), ResetColors=UiText.T("Reset colours"), Animation=UiText.T("Animation"),
                    AnimationSpeed=UiText.T("Animation speed (0.1–10x; default 1x)"), WaveColors=UiText.T("Wave colours"),
                    GlassWave1=UiText.T("Wave colour 1"), GlassWave2=UiText.T("Wave colour 2"), GlassWave3=UiText.T("Wave colour 3"),
                    ResetWaveColors=UiText.T("Reset wave colours"),
                    BackgroundMode=UiText.T("Background mode"), Waves=UiText.T("Waves"), Lights=UiText.T("Lights"), Image=UiText.T("Image"),
                    LightEffect=UiText.T("Light effect"), AmbientGlows=UiText.T("Ambient glows"), SweepingBeams=UiText.T("Sweeping beams"), PointerGlow=UiText.T("Mouse-following glow"),
                    ImageFile=UiText.T("Image file"), BrowseImage=UiText.T("Browse..."), LoadImage=UiText.T("Load image"),
                    ImageHelp=UiText.T("The image fills the window. Blur (%) applies to the image."),
                    LightColors=UiText.T("Light colours"), GlassLight1=UiText.T("Light colour 1"), GlassLight2=UiText.T("Light colour 2"), GlassLight3=UiText.T("Light colour 3"), ResetLightColors=UiText.T("Reset light colours"),
                    BackgroundBlur=UiText.T("Background blur"), BlurPercent=UiText.T("Blur (%)"),
                }, new MaterialColorSettings(), MaterialColorSettings.Rgb(BotologyPresentation.ReferenceAccent),
                BrowseBackgroundImage, Configuration.UiCompact ? 298 : 316);
        ImGui.PushID("ColourBackdrop");
        try { DrawGlassStatusAndScreenshots(); }
        finally { ImGui.PopID(); }
        if (!changed) return;
        Configuration.UiColors = colorDraft;
        Configuration.UiAccentRgb = MaterialColorSettings.ToRgb(accentDraft);
        Configuration.Save();
    }

    private void DrawTransparencySettings()
    {
        DrawBackgroundSettings();
        var enabled = Configuration.UiTransparencyEnabled;
        if (UiGui.Checkbox("Transparency", ref enabled))
        { Configuration.UiTransparencyEnabled = enabled; Configuration.Save(); }
        MaterialText.Text(UiText.T("Opacity (%)"));
        ImGui.SetNextItemWidth(MaterialLayout.FitNextItemWidth(160 * MaterialTheme.Metrics.Scale, 80 * MaterialTheme.Metrics.Scale));
        var normalOpacity = Configuration.UiWindowOpacityPercent;
        using (var field = MaterialSkin.NativeFieldStyle())
            if (ImGui.InputInt("##UiWindowOpacityPercent", ref normalOpacity))
            { Configuration.UiWindowOpacityPercent = normalOpacity; Configuration.Save(); }
        var autoFade = Configuration.UiAutoFade;
        if (UiGui.Checkbox("Auto-fade when unfocused", ref autoFade))
        { Configuration.UiAutoFade = autoFade; Configuration.Save(); }
        ImGui.BeginDisabled(!autoFade);
        MaterialText.Text(UiText.T("Unfocused opacity (%)"));
        ImGui.SetNextItemWidth(MaterialLayout.FitNextItemWidth(160 * MaterialTheme.Metrics.Scale, 80 * MaterialTheme.Metrics.Scale));
        var fadedOpacity = Configuration.UiFadedOpacityPercent;
        using (var field = MaterialSkin.NativeFieldStyle())
            if (ImGui.InputInt("##UiFadedOpacityPercent", ref fadedOpacity))
            { Configuration.UiFadedOpacityPercent = fadedOpacity; Configuration.Save(); }
        MaterialText.Text(UiText.T("Unfocused delay (seconds)"));
        ImGui.SetNextItemWidth(MaterialLayout.FitNextItemWidth(160 * MaterialTheme.Metrics.Scale, 80 * MaterialTheme.Metrics.Scale));
        var delay = Configuration.UiUnfocusedDelaySeconds;
        using (var field = MaterialSkin.NativeFieldStyle())
            if (ImGui.InputInt("##UiUnfocusedDelaySeconds", ref delay))
            { Configuration.UiUnfocusedDelaySeconds = delay; Configuration.Save(); }
        ImGui.EndDisabled();
    }
}
