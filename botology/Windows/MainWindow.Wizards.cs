using System.Numerics;
using AethertekUI;
using Dalamud.Bindings.ImGui;
using botology.Services;

namespace botology.Windows;

public sealed partial class MainWindow
{
    private const string WizardPopup = "##PluginSetupWizard";
    private string wizardSearch = "";
    private string? copiedWizardPlugin;
    private WizardPlugin? selectedWizard;
    private WizardSetup? selectedWizardSetup;

    private void DrawPluginWizards()
    {
        var scale = MaterialTheme.Metrics.Scale;
        using var controls = MaterialControls.Push(InstallerControls());
        using (UiText.Font(BotologyPresentation.Compact ? UiFontRole.CompactTitle : UiFontRole.Title))
            MaterialText.Text(UiText.T("Plugin wizards"));

        var searchChanged = MaterialTextField.SearchField("##WizardSearch", ref wizardSearch, BotologyPresentation.Field,
            UiText.T("Search wizards"), ImGui.GetContentRegionAvail().X / scale, maxLength: 256);
        var search = wizardSearch.Trim();
        WizardPlugin? clicked = null;
        ImGui.Separator();
        if (UiGui.BeginChild("##WizardList", new Vector2(0, 0), false))
        {
            if (searchChanged)
                ImGui.SetScrollY(0);
            var hasResults = false;
            foreach (var wizard in PluginWizards.Plugins)
            {
                if (!wizard.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    && !wizard.InternalName.Contains(search, StringComparison.OrdinalIgnoreCase))
                    continue;

                hasResults = true;
                if (DrawWizardRow(wizard, selectedWizard == wizard))
                    clicked = wizard;
            }

            if (!hasResults)
                MaterialText.TextDisabled(UiText.T("No plugins match the current filters."));
        }
        ImGui.EndChild();

        if (clicked is not null)
        {
            selectedWizard = clicked;
            selectedWizardSetup = PluginWizards.SetupFor(clicked, installerSnapshot);
            copiedWizardPlugin = null;
            ImGui.OpenPopup(WizardPopup);
        }
        if (selectedWizard is not null && selectedWizardSetup is not null)
            DrawWizardPopup(selectedWizard, selectedWizardSetup);
    }

    private bool DrawWizardRow(WizardPlugin wizard, bool selected)
    {
        var id = "wizard-" + wizard.InternalName;
        var pressed = MaterialNavigation.ListItem(id, "", selected);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        MeasureBounds?.Invoke(id, min, max);
        if (!ImGui.IsItemVisible())
            return pressed;

        var metrics = MaterialControls.Metrics;
        var colors = MaterialTheme.Current.Colors;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRect(min, max, MaterialCanvas.Color(selected ? colors.Primary : colors.Outline), metrics.Rounding);
        var labelHeight = MaterialText.Measure(wizard.Name).Y;
        var arrowX = max.X - metrics.Padding.X - metrics.IconSize;
        var label = FitSourceLabel(wizard.Name, Math.Max(1, arrowX - min.X - metrics.Padding.X - metrics.Gap));
        MaterialText.AddText(draw, new Vector2(min.X + metrics.Padding.X, (min.Y + max.Y - labelHeight) / 2),
            MaterialCanvas.Color(colors.OnSurface), label);
        MaterialIcons.Draw(MaterialIcon.ArrowRight, new Vector2(arrowX, (min.Y + max.Y - metrics.IconSize) / 2),
            metrics.IconSize, colors.OnSurface);
        return pressed;
    }

    private void DrawWizardPopup(WizardPlugin wizard, WizardSetup setup)
    {
        if (!ImGui.IsPopupOpen(WizardPopup))
            return;

        var scale = MaterialTheme.Metrics.Scale;
        var size = ImGui.GetWindowSize();
        var viewport = ImGui.GetWindowViewport();
        var popupSize = Vector2.Min(new Vector2(640, 520) * scale, Vector2.Min(size - new Vector2(24), viewport.WorkSize));
        ImGui.SetNextWindowSize(Vector2.Max(popupSize, new Vector2(1)));
        ImGui.SetNextWindowPos(ImGui.GetWindowPos() + size / 2, ImGuiCond.Appearing, new Vector2(.5f));
        bool visible;
        using (var backdrop = MaterialSkin.BackdropStyle(popup: true))
            visible = ImGui.BeginPopupModal(WizardPopup,
                ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoDocking);
        if (!visible)
            return;

        MaterialSkin.Backdrop();
        try
        {
            var title = UiText.F("{0} setup", wizard.Name);
            var closeSize = MaterialControls.Metrics.Height;
            var titleStart = ImGui.GetCursorPos();
            var titleWidth = ImGui.GetContentRegionAvail().X - closeSize - ImGui.GetStyle().ItemSpacing.X;
            using (UiText.Font(BotologyPresentation.Compact ? UiFontRole.CompactTitle : UiFontRole.Title))
                MaterialText.Text(FitSourceLabel(title, Math.Max(1, titleWidth)));
            var afterTitle = ImGui.GetCursorPosY();
            ImGui.SameLine(titleStart.X + titleWidth + ImGui.GetStyle().ItemSpacing.X);
            var close = MaterialButton.IconButton("wizard-close-title", MaterialIcon.Close, size: closeSize / scale);
            if (ImGui.IsItemHovered())
                MaterialText.SetTooltip(UiText.T("Close"));
            ImGui.SetCursorPosY(Math.Max(afterTitle, ImGui.GetCursorPosY()));

            if (setup.Description is { } description)
                MaterialText.TextDisabled(UiText.T(description));

            var footerHeight = MaterialControls.Metrics.Height + ImGui.GetStyle().ItemSpacing.Y;
            if (UiGui.BeginChild("##WizardDependencies", new Vector2(0, -footerHeight), false))
            {
                var required = PluginWizards.IsInstalled(installerSnapshot, wizard)
                    ? setup.Required
                    : new[] { wizard }.Concat(setup.Required).ToArray();
                DrawWizardDependencies("Required", required);
                DrawWizardDependencies("Recommended", setup.Recommended);
                if (required.Count == 0 && setup.Recommended.Count == 0)
                    MaterialText.TextDisabled(UiText.T("No additional plugins listed."));
            }
            ImGui.EndChild();

            var closeWidth = MaterialText.Measure(UiText.T("Close")).X + 2 * MaterialControls.Metrics.Padding.X;
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, ImGui.GetContentRegionAvail().X - closeWidth));
            if (InstallerButton("Close", "wizard-close", size: new Vector2(closeWidth / scale, closeSize / scale))
                || close || ImGui.IsKeyPressed(ImGuiKey.Escape, false))
                ImGui.CloseCurrentPopup();
        }
        finally { ImGui.EndPopup(); }
    }

    private void DrawWizardDependencies(string heading, IReadOnlyList<WizardPlugin> dependencies)
    {
        if (dependencies.Count == 0)
            return;

        using (UiText.Font(UiFontRole.BodyStrong))
            MaterialText.Text(UiText.T(heading));
        var padding = 2 * ImGui.GetStyle().CellPadding.X;
        var statusWidth = new[] { "Installed", "Missing", "Host not ready" }.Max(s => MaterialText.Measure(UiText.T(s)).X)
            + MaterialControls.Metrics.IconSize + MaterialControls.Metrics.Gap + padding;
        var copyWidth = Math.Max(MaterialText.Measure(UiText.T("Copy repo")).X, MaterialText.Measure(UiText.T("Copied")).X)
            + 2 * MaterialControls.Metrics.Padding.X;
        if (!ImGui.BeginTable("wizard-deps-" + heading, 3, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.BordersOuter | ImGuiTableFlags.BordersInnerH))
            return;

        try
        {
            ImGui.TableSetupColumn("##Plugin", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("##Status", ImGuiTableColumnFlags.WidthFixed, statusWidth);
            ImGui.TableSetupColumn("##Repository", ImGuiTableColumnFlags.WidthFixed, copyWidth + padding);
            foreach (var dependency in dependencies)
            {
                var installed = PluginWizards.IsInstalled(installerSnapshot, dependency);
                var missing = !installed && installerSnapshot.Ready;
                var repository = missing ? PluginWizards.Repository(installerSnapshot, dependency) : null;
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                MaterialText.TextWrapped(dependency.Name);
                if (repository is not null)
                {
                    MaterialText.TextDisabled(FitSourceLabel(repository, ImGui.GetContentRegionAvail().X));
                    if (ImGui.IsItemHovered())
                        MaterialText.SetTooltip(repository);
                }

                ImGui.TableSetColumnIndex(1);
                var colour = installed ? BotologyPresentation.GreenCounter
                    : missing ? BotologyPresentation.YellowCounter : MaterialTheme.Current.Colors.OnSurfaceVariant;
                var iconSize = MaterialControls.Metrics.IconSize;
                var iconPosition = ImGui.GetCursorScreenPos();
                if (installed)
                    MaterialIcons.Draw(MaterialIcon.Check, iconPosition, iconSize, colour);
                else
                    ImGui.GetWindowDrawList().AddCircleFilled(iconPosition + new Vector2(iconSize / 2), iconSize / 5, MaterialCanvas.Color(colour));
                ImGui.Dummy(new Vector2(iconSize));
                ImGui.SameLine();
                MaterialText.Text(UiText.T(installed ? "Installed" : missing ? "Missing" : "Host not ready"));
                if (repository is null)
                    continue;

                ImGui.TableSetColumnIndex(2);
                var caption = copiedWizardPlugin == dependency.InternalName ? "Copied" : "Copy repo";
                if (InstallerButton(caption, "wizard-copy-" + dependency.InternalName, primary: true,
                        size: new Vector2(copyWidth / MaterialTheme.Metrics.Scale, 0)))
                {
                    ImGui.SetClipboardText(repository);
                    copiedWizardPlugin = dependency.InternalName;
                }
            }
        }
        finally { ImGui.EndTable(); }
    }
}
