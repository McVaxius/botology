using AethertekUI;
using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using botology.Models;

namespace botology.Windows;

public sealed class DtrManagerWindow : PositionedWindow, IDisposable
{
    private readonly IBotologyUi plugin;
    internal Action<string, Vector2, Vector2>? MeasureBounds { get; set; }

    public DtrManagerWindow(Plugin plugin) : this((IBotologyUi)plugin) { }

    internal DtrManagerWindow(IBotologyUi plugin)
        : base($"{PluginInfo.DisplayName} DTR Manager##DtrManager")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(620f, 420f),
            MaximumSize = new Vector2(1200f, 1100f),
        };
    }

    public void Dispose()
    {
    }

    public override void PostDraw()
    {
        base.PostDraw();
        UiGui.PaintTitleWithImageAndStatus(this, PluginInfo.DisplayName + " " + UiText.T("DTR manager"), status: plugin.TitlebarStatus);
    }

    public override void Draw()
    {
        DrawWindowChrome();
        UiGui.TitleWithButtons(PluginInfo.DisplayName+" DTR Manager",PluginInfo.DisplayName+" "+UiText.T("DTR manager"), this);
        using var font=UiText.Font(UiFontRole.Body);
        using var controls=AethertekUI.MaterialControls.Push(BotologyPresentation.Controls(34));
        using var lcars=MaterialSkin.NativeButtonStyle();
        BotologyPresentation.LcarsHeader(UiText.T("DTR manager"));
        BotologyPresentation.LcarsOwnerFrame(2);
        var entries = plugin.CaptureDtrEntries();
        var available = ImGui.GetContentRegionAvail().X;
        var toolbarRight = ImGui.GetCursorScreenPos().X + available;
        var settingsWidth = MaterialText.Measure(UiText.T("XLSettings Server Info Bar")).X + 2 * ImGui.GetStyle().FramePadding.X;
        using (UiText.Font(UiFontRole.BodyStrong))
            MaterialText.Text(UiText.F("{0} live DTR entries", entries.Count));
        Measure("live-count");
        if (ImGui.GetItemRectMax().X + ImGui.GetStyle().ItemSpacing.X + settingsWidth <= toolbarRight)
        {
            ImGui.SameLine();
            ImGui.SetCursorScreenPos(new Vector2(toolbarRight - settingsWidth, ImGui.GetCursorScreenPos().Y));
        }
        if (UiGui.SmallButton("XLSettings Server Info Bar"))
            plugin.OpenServerInfoBarSettings();
        Measure("server-info");

        if (entries.Count == 0)
        {
            MaterialText.Text(UiText.T("No live DTR entries."));
            FinalizePendingWindowPlacement();
            return;
        }

        var tableFlags =
            ImGuiTableFlags.Borders |
            ImGuiTableFlags.RowBg |
            ImGuiTableFlags.Resizable |
            ImGuiTableFlags.ScrollY |
            ImGuiTableFlags.ScrollX |
            ImGuiTableFlags.SizingFixedFit;

        var scale = MaterialTheme.Metrics.Scale;
        var footer = UiText.T("Show controls Dalamud visibility. Plugin hidden entries remain hidden.");
        var footerHeight = MaterialText.Measure(footer, false, available).Y + ImGui.GetStyle().ItemSpacing.Y * 2;
        var minimumRowHeight = (BotologyPresentation.Compact ? 40 : 49) * scale;
        var stateWidth = Math.Max(115 * scale, new[] { "Visible", "Hidden", "Plugin hidden" }.Max(label => MaterialText.Measure(UiText.T(label)).X));
        var showWidth = Math.Max(52 * scale, MaterialText.Measure(UiText.T("Show")).X);
        var moveWidth = Math.Max(110 * scale, MaterialText.Measure(UiText.T("Up")).X + MaterialText.Measure(UiText.T("Down")).X
            + 4 * ImGui.GetStyle().FramePadding.X + ImGui.GetStyle().ItemSpacing.X);
        using var tightRows = BotologyPresentation.Compact ? MaterialTable.PushTightRows() : default;
        var innerWidth = 42 * scale + Math.Max(120 * scale, entries.Max(entry => MaterialText.Measure(entry.Title).X))
            + stateWidth + showWidth + moveWidth + 10 * ImGui.GetStyle().CellPadding.X;
        var tableHeight = Math.Min((entries.Count + 1) * minimumRowHeight + (innerWidth > available ? ImGui.GetStyle().ScrollbarSize : scale),
            Math.Max(minimumRowHeight * 2, ImGui.GetContentRegionAvail().Y - footerHeight));
        var tableWidth = Math.Max(innerWidth, available - ImGui.GetStyle().ScrollbarSize);
        if (ImGui.BeginTable("BotologyDtrEntries", 5, tableFlags, new Vector2(-1, tableHeight), tableWidth))
        {
            ImGui.TableSetupScrollFreeze(0, 1);
            ImGui.TableSetupColumn("#", ImGuiTableColumnFlags.WidthFixed, 42f*scale);
            ImGui.TableSetupColumn("DTR Entry", ImGuiTableColumnFlags.WidthStretch, 0f);
            ImGui.TableSetupColumn("State", ImGuiTableColumnFlags.WidthFixed, stateWidth);
            ImGui.TableSetupColumn("Show", ImGuiTableColumnFlags.WidthFixed, showWidth);
            ImGui.TableSetupColumn("Move", ImGuiTableColumnFlags.WidthFixed, moveWidth);
            UiGui.TableHeadersRow(minimumRowHeight);

            foreach (var entry in entries)
            {
                ImGui.TableNextRow(ImGuiTableRowFlags.None, minimumRowHeight);
                ImGui.PushID(entry.Title);

                ImGui.TableSetColumnIndex(0);
                MaterialText.Text((entry.Order + 1).ToString(UiText.Current.Culture));

                ImGui.TableSetColumnIndex(1);
                MaterialText.Text(entry.Title);
                if (!string.IsNullOrWhiteSpace(entry.Text) && ImGui.IsItemHovered())
                    MaterialText.SetTooltip(entry.Text);

                ImGui.TableSetColumnIndex(2);
                DrawState(entry);

                ImGui.TableSetColumnIndex(3);
                var userVisible = entry.UserVisible;
                if (UiGui.Checkbox("##DtrUserVisible", ref userVisible))
                    plugin.SetGlobalDtrEntryVisible(entry.Title, userVisible);
                Measure("dtr-show-" + entry.Order);
                if (ImGui.IsItemHovered())
                    MaterialText.SetTooltip(UiText.T(entry.PluginShown
                        ? "Toggles Dalamud Server Info Bar visibility."
                        : "Plugin currently sets Shown=false; showing here only clears Dalamud hidden state."));

                ImGui.TableSetColumnIndex(4);
                ImGui.BeginDisabled(entry.Order == 0);
                if (UiGui.SmallButton("Up"))
                    plugin.MoveGlobalDtrEntry(entry.Title, -1);
                Measure("dtr-up-" + entry.Order);
                ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.BeginDisabled(entry.Order == entries.Count - 1);
                if (UiGui.SmallButton("Down"))
                    plugin.MoveGlobalDtrEntry(entry.Title, 1);
                Measure("dtr-down-" + entry.Order);
                ImGui.EndDisabled();

                ImGui.PopID();
            }

            ImGui.EndTable();
        }

        MaterialText.TextWrapped(footer);
        Measure("visibility-note");
        FinalizePendingWindowPlacement();
    }

    private void Measure(string name)
        => MeasureBounds?.Invoke(name, ImGui.GetItemRectMin(), ImGui.GetItemRectMax());

    private static void DrawState(DtrEntrySnapshot entry)
    {
        var color = entry.EffectiveVisible
            ? new Vector4(0.45f, 0.95f, 0.45f, 1f)
            : entry.UserHidden
                ? new Vector4(1f, 0.75f, 0.35f, 1f)
                : new Vector4(0.58f, 0.58f, 0.58f, 1f);
        MaterialText.TextColored(color, UiText.T(entry.StateLabel));
    }
}
