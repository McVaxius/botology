# Botology
---

**Help fund my AI overlords' coffee addiction so they can keep generating more plugins instead of taking over the world**

[☕ Support development on Ko-fi](https://ko-fi.com/mcvaxius)

[XA and I have created some Plugins and Guides here at -> aethertek.io](https://aethertek.io/)
### Repo URL:
```
https://aethertek.io/x.json
```

---

[Join the Discord](https://discord.gg/ac6gjDvR8R)

Scroll down to "The Dumpster Fire" channel to discuss issues / suggestions for specific plugins.

## Current Status

The current source opens a plugin installer with Discover cards, a table view, Installed, Updates and repository management. Search is case-insensitive and retains phrases spanning plugin details and tags. Known unadded sources remain searchable; review a source and explicitly add it before installing. Repository and author favourites use the existing configuration, with a folding side panel. Invalid favourites stay hidden without deleting saved choices. The Compatibility tab retains the existing grid, DTR and catalog tools.

Open **Wizards** and select an Aethertek plugin to see the required and recommended plugins for the setup shown. Use **Copy repo** on a missing plugin to copy its repository URL for Dalamud.

Compatibility alerts include the assessment reason and missing dependency names in the selected UI language. Ignored, absent and disabled plugins stay outside active alerts; the summary keeps its four-entry limit. Hover over a plugin's info control for a wrapped description that disappears when the pointer leaves and preserves keyboard focus. Runtime matching uses the host's installed-plugin identity and loaded state; an old directory alone does not establish that a plugin is loaded.

Red compatibility assessments open an acknowledgement popup when detected. Select **Disable popup warnings** in the popup to turn off future popups. Open **Settings** from the main window and clear the same checkbox to turn them back on. **Show popups for yellow warnings too** includes yellow assessments.

Plugin profiles load supplied screenshots on demand. GIF previews start with Play, stop when leaving the page, and use Windows' built-in decoder with no bundled codec or helper executable. WebM is deferred. Local checks use fabricated host data; live installation and Wine playback require separate acceptance. Compatibility feedback and description-hover verification used build `3.0.0.1`; release and live acceptance remain separate.

Catalog entries can include an optional plugin-specific Discord HTTPS URL. Set it in the existing catalog editor; the supplied link appears beside that entry's repository actions. Local overrides preserve the URL across reloads, older entries need no change, and invalid supplied links stay disabled. Botology opens a link only when you click it.

Hindi uses installed shaping fonts. The source now leaves other languages usable when the Hindi menu caption is unavailable, showing a disabled ASCII `Hindi (unavailable)` option. Required text for a selected Hindi UI still requires full validation; on failure, the readable status offers **Use English**, saving English only after an explicit press. Native verification and Linux/Wine acceptance remain pending for this change.

Use Settings for shared colour, UI language, compact spacing and window transparency/fade; titlebar appearance actions change the same saved preferences. Main branding and expanded/collapsed titles use the packaged Botology icon in its original colours. Botology's Enabled switch controls assessment alerts; the grid's per-plugin enable and DTR actions remain separate controls for the selected installed plugin.

Colour offers Auto, Picker, LCARS, Glassmorphism, Spatial and Cyberpunk. Each new material retains its own Background, Controls and Text colours; LCARS exposes Background and three bar colours. Individual and current-palette resets retain the other palettes. UI tones start muted; Appearance and each LCARS titlebar speaker change the same saved preference. Local native rendering does not establish game/GPU or audible-device acceptance.

Glass animation starts enabled, with speed from 0.1 to 10x (default 1x) and three independently editable wave colours. Pausing motion keeps the wave editors available. Palette resets preserve wave colours; the separate wave reset preserves the palette. Preferences use the existing appearance configuration.

Botology is public and released as `v2.0.0.1` on 2026-10-07. [Build and Release #34](https://github.com/McVaxius/botology/actions/runs/37602867929) succeeded for commit `7c662c2` and published the package. The plugin provides a functional compatibility grid: installed state, update availability, repo link, enable toggle, best-effort DTR toggle, ignore flags, rule detail popups, category/plugin/author filters, AI attribution, cached catalog patch notes, and a growing `plugin-repository-links.json` catalog for tracked plugins.

- Solution: `Z:\botology\botology.sln`
- Project: `Z:\botology\botology\botology.csproj`
- Commands: `/botology`, `/bottist`, `/botologist`
- Repository target: `Public`

The main window follows the approved AethertekUI mockup with native table sorting,
captured installed versions, catalog source badges, DTR visibility switches, and
assessment badges in Notes / Warnings. Saved optional columns remain available;
the grid scrolls horizontally when they exceed the window width.

The top colour/language selector and Settings share `UiAccentRgb` (default
`0x1CC9E6`) and `UiLanguage` (default `en`) through the existing configuration
save path. Custom accents retint surfaces, fields, borders and text using relative
OKLCH colours while preserving the measured light/dark hierarchy. Default teal
keeps the reference colours; status and provenance colours retain their meanings.
English, German, French, Spanish, Italian, Russian, Japanese, Korean,
and Simplified Chinese resources are embedded in the plugin. UI formatting uses
the selected locale; catalog content, plugin names, command tokens and logs
remain original. Content uses managed Segoe UI regular/semibold/bold handles
with host-managed CJK and game-symbol coverage. Font loading or glyph failures
are explicit; Windows fonts are never distributed with the plugin.

The main window maps to `Z:\!prebuild\Botology-main-v1.png`, retaining native
Dalamud chrome and adding the selectors. Settings, Catalog Editor and DTR
Manager retain their layouts with shared fonts/theme and overflow corrections.
Columns, patch notes, blocking alert, rule-info and appearance popups retain
native interaction and identity; descriptions use hover tooltips. The measured 1440 × 942 content
uses 72/52/64/115/44/74/52-pixel header/actions/counters/filters/table-header/
minimum-row/footer roles and 38/20/22/18/16-pixel em typography at 100%.

The existing feature harness renders supplied snapshots without constructing
the plugin or starting game services. It checks nine-language windows/popups,
size/scale/accent/state cases, font coverage, configuration compatibility and
native behavior. PNG regression baselines use channel tolerance 2; initial
reference geometry/colours are checked independently within ±2 logical pixels
and ±6 RGB. Baselines are reviewed diagnostic renders, not GPU evidence.
Game visual acceptance remains pending until mcvaxius supplies a screenshot using
the reference column set and a stated scale, and accepts the reviewed result.

Local builds require the sibling checkout at `Z:\aethertekUI`. From that folder,
run the following child process to reuse its local SDK/NuGet environment without
creating release packages:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -Command ". .\eng\Enter-RepoEnv.ps1; dotnet build Z:\botology\botology\botology.csproj -c Debug -p:Platform=x64 -p:Use_DalamudPackager=false --disable-build-servers"
```

`AethertekUI.dll` copies beside `botology.dll`; Dalamud assemblies remain host-owned.
The release workflow checks out Botology and `McVaxius/aethertekUI` into sibling
`botology` and `aethertekUI` directories, with AethertekUI pinned to revision
`0c1b0e488183b51507b2715eff8dc5b957d4829a`. It builds Botology, uploads the package
artifacts, and creates the GitHub release.

Run the existing feature/visual harness after a packaging-disabled build using
the same repository environment:

```powershell
dotnet build Z:\botology\tests\Botology.FeatureTests -c Debug -p:Use_DalamudPackager=false
dotnet run --project Z:\botology\tests\Botology.FeatureTests -c Debug --no-build
```

Pass `--lcars` to the existing feature harness for the LCARS locale, native action,
appearance persistence and supporting-window checks without replacing baselines.

Normal runs never replace baselines. Set `AETHERTEKUI_CANDIDATE_DIR` to a separate
ignored artifact directory only when generating candidates, inspect the images
against the design, and deliberately adopt reviewed PNGs as a Git change.
Candidate runs retain native checks while leaving the initial design and PNG
comparisons to normal baseline runs and explicit image review.

## Plugin Concept

- Track the plugins that can overlap or fight each other.
- Default toward red when a hard conflict is present.
- Keep alerting configurable so warnings can be a toast, a popup, or a forced window open.

## Catalog notes and AI attribution

- The default-visible `AI` column marks rows whose code was identified as likely AI-written by Aetherfeed contributor and coding-pattern attribution. It is an attribution signal, not a definitive authorship finding; an unmarked row is not proven human-only.
- Attribution is frozen from Aetherfeed's `https://raw.githubusercontent.com/Aetherfeed/aetherfeed.github.io/main/public/data/plugins.json` snapshot dated 2026-07-22, SHA-256 `28e98ec13f5c2feabd9166c8a4cd3749ee42b81b6a9638175106da97ec27f7f5`. Botology does not continuously synchronize this field.
- `Patch Notes` shows the newest-first catalog release history from the last valid remote response or local cache. A failed or invalid notes fetch keeps the previous cache and does not block catalog refresh.
- The compatible `ToastOnMasterCatalogChange` setting is shown as “Toast for catalog notes affecting installed plugins.” A release is evaluated once and only produces a toast when one of its affected catalog rows matches an installed plugin; disabled plugins still count as installed.

Compact mode defaults on. The main Compact and Transparency controls start hidden; Settings keeps density, transparency and independent main-control visibility choices. The one-time migration preserves opacity and unrelated preferences, and later loads retain your choices. Body text remains readable; optional columns and saved widths are preserved.

## Support logs

Use **Copy / ZIP Dalamud log** in Settings > Settings to create a local ZIP and open its folder. At 100 MiB or above, the first click warns that logging may have stopped and recent activity may be missing; click **Export capped log anyway** only if you still want that snapshot. Share the ZIP manually and remove exports when no longer needed. **Open Export Folder** reopens the completed export’s folder.

When XA Slave is loaded, **Open XA Slave log tools** opens its **Utility > XA Mods** panel, which contains Dalamud Log Cleaner. The existing **Copy / ZIP Dalamud log** action remains separate. Opening the panel does not run cleanup or change XA Slave settings.
