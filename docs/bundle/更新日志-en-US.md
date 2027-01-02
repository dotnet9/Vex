# Changelog (Vex)

## V3.0.3.4（2027-01-02）

- ✨[Added]-Open txt / html / docx files and convert them into Markdown in one step: the converted document and its image attachments land next to the source file, ready for typography and export; the CLI convert command accepts docx input too.
- ✨[Added]-Exports match the in-app rendering: typography themes, code highlighting, Mermaid diagrams and math formulas flow into EPUB, HTML and PDF, and EPUB table-of-contents entries jump to their sections.
- ✨[Added]-Menu shortcut labels refresh after rebinding, every editing chord joins conflict detection, and the settings shortcut list validates each row independently.
- 🐛[Fixed]-Overwriting an existing EPUB no longer fails; the version dialog announces when a diff exceeds 400 lines.
- 🐛[Fixed]-Wiki links no longer convert fenced code content, escaping or out-of-bounds targets give clear feedback, and unsaved changes are confirmed first.
- 🐛[Fixed]-GBK / GB2312 web pages import without mojibake, quick note drafts survive window closes, and opening a missing file shows a status instead of an error.
- ⚡[Optimized]-Upgraded the UI framework and dependencies (AwAUI 0.4.2 family) for the newer typography features.

## V3.0.3.3（2026-12-30）

- 🐛[Fixed]-The title bar drags again: fixed the dead title bar and the missing double-click maximize on Windows Server 2022 RDP; the whole bar is draggable, and dragging a maximized window restores it under the pointer and keeps following it.
- 🐛[Fixed]-"Upgrade now" starts the download right away: the save-location dialog is gone, the installer lands in the app updates folder with old setups pruned, and a verified download continues into the install, which restarts the app automatically.
- 🐛[Fixed]-Reading view scrolling: documents with tables no longer trigger constant re-layouts, the wheel works over the end-of-document blank area and the side gutters, and invalid scroll offsets are guarded.

## V3.0.3.0（2026-12-30）

- ✨[New]-The AI chat input was rebuilt in the ZCode style: the text box spans the full width while the permission level, model picker and send button live in a tools row below; Enter submits and Shift+Enter inserts a newline; the round send button dims when empty.
- ✨[New]-Four AI permission tiers: Plan mode, Confirm before changes, Autonomous and Full access, persisted in settings; Plan mode drafts a step-by-step plan first.
- ✨[New]-Preferences now open as a native single-instance window with header dragging and live theme and palette sync, no longer hidden behind the AI floating window.
- ✨[New]-Quick-add presets in the AI settings page: DeepSeek, GLM, Kimi, Qwen, OpenAI, Ollama and LM Studio pre-fill in one click, and a successful test connection activates the first enabled model.
- ✨[New]-The AI client can fetch the /models list with URL normalization.
- 🐛[Fixed]-Settings reads no longer silently wipe the configuration: transient failures retry, corrupt files are quarantined and a warning is logged.
- 🐛[Fixed]-Reading layout no longer collapses the file list; its visibility is fully user-controlled and persists.
- 🐛[Fixed]-AI model row switches now style correctly, the update pill no longer appears offline, and the unconfigured hint reflects the active model.
- ⚡[Improved]-The model dropdown is a rich menu with icon, name, provider description and check; theme intent words cover white/bright variants; context follows the selection automatically with a source label.

## V3.0.2.0（2026-12-29）

- ✨[New]-Windows 7 x64 compatibility restored: VC-LTL + YY-Thunks link-time injection, with a Win7 import table gate on published archives.
- 🐛[Fixed]-The Windows/Linux/macOS portable archives shipped .pdb/.dbg debug symbol files.
- 🐛[Fixed]-The first-level children of an expanded folder were flush with the folder row; they now follow the prototype indent.
- 🐛[Fixed]-On Windows 10/Server systems without DWM chrome the window had no visible border, and the title bar gained explicit drag and double-click fallbacks.
- 🐛[Fixed]-External change detection silently loads new content for unedited documents; the compare dialog only appears when unsaved edits exist.
- 🎨[Improved]-The Linux build base is aligned to Debian 11 (glibc 2.31), covering Ubuntu 20.04-era distros again.

## V3.0.1.0（2026-12-28）

- 🐛[Fixed]-Desktop strips along the top/left edges after maximizing, closing and relaunching (the restore path clamped an already maximized window back on screen).
- 🐛[Fixed]-Update checks failing with "download failed HTTP 403": the endpoint now follows the releases redirect instead of the anonymous-quota API, and failure copy no longer bleeds across states.
- 🐛[Fixed]-The About dialog close button rendered as a white pill.
- 🐛[Fixed]-Several toggles on the image/export preference pages rendered as "on/off" text buttons (the slider was missing).
- 🐛[Fixed]-Reading tables set their text smaller than the body; table text now matches the body size (Typora style), with the prototype adjusted the same way.
- 🐛[Fixed]-Changelogs parsed as empty (blank update list) when the checkout used CRLF line endings.
- 🐛[Fixed]-The About and license dialogs restore the AwAUI / AwA.Arc component naming, and the license list no longer renders raw keys.
- ✨[New]-Localized changelogs: Simplified Chinese, Traditional Chinese, English and Japanese now switch with the UI language; tag vocabularies live in language resources, so adding a language needs no code changes.
- 🎨[Improved]-The update window is now an in-app overlay (36px mini titlebar with a thin close button) and closing during a download no longer interrupts it.
- 🎨[Improved]-All seven preference tabs align with the prototype item by item: the paste-image segmented group, JSON-highlighted MCP config, dropdown text no longer clipped, plus the trimming discussed for each page.
- 🎨[Improved]-The Git title menu collapses to the prototype's 9 items; external editor detection now covers Trae CN/Qoder/Rider.
- 🎨[Improved]-The reading toolbar refresh button is gone; the action moved to the image block context menu and the command palette.
- 🎨[Improved]-The taskbar icon uses the official AwAUI Window.Icon API (replacing the Win32 P/Invoke, effective on every platform).
- 🎨[Improved]-Dependency updates: AwAUI 0.3.28, AwA.Arc 0.3.11, plus PdfPig/ReverseMarkdown and friends.

## V3.0.0.9（2026-12-27）

- ✨[New]-Block menu media actions completed: preview/zoom images, formulas and charts (Esc or click the scrim to close), replace image, edit description, edit link, expand source and preview.
- ✨[New]-Edit action dispatch: cut/copy/paste/select-all in the command palette and system menu act on the focused target (input boxes, source editor, reading selection) and hide automatically when no editable target has focus.
- ✨[New]-Preferences "editor font" three-way choice (system default/serif/monospace) now applies to the source editor; MCP access token uses masked input with reveal/hide and regenerate; new "open app data folder" button.
- ✨[New]-External editor auto-detection: scans PATH/vswhere/JetBrains Toolbox for VS Code, Trae, Visual Studio and IDEA and pre-fills the dropdown.
- ✨[New]-Toolbar "image" and command-palette image insert open a file picker, copy into the asset folder per preferences and insert a relative link.
- ✨[New]-The outline becomes an overlay on narrow windows (Esc or click the body to close); splitters support Ctrl+arrows/Home/End keyboard nudging persisted per layout; presentation mind-map zoom widened to 15%–300%.
- ✨[New]-Ctrl+Click opens links at the cursor in the source editor with hover hints; Git change rows gain "Add to .gitignore" in the context menu.
- ✨[New]-Custom palettes support a description note and a contrast audit report (issue list shown item by item, refreshed as you type).
- ✨[New]-Crash reporting improved: unhandled exceptions are written to the crash subfolder of the data directory (full exception/version/system/time, last 10 kept); non-fatal crashes surface a status-bar notice.
- ✨[New]-Reading and mind-map views can detach into a separate window sharing the same document with the main window (foundation, entries to follow); "open demo document" now opens in-app.
- 🐛[Fixed]-Math formula rendering baseline: inline formulas floating above the baseline and block formulas clipped at the top are fixed; formulas render identically to the preview across HTML/PNG/PDF/Word export (HTML embeds self-contained SVG).
- 🐛[Fixed]-The MCP client stdio config generated the wrong executable name on Linux/macOS; it now resolves the real per-platform path.
- 🎨[Improved]-Two rounds of prototype pixel alignment across 20 batches: every scene in the 41-scene × dual-theme matrix now scores ≥98.03 font-tolerance (light average 99.14, dark 99.01), covering reading tables and block rhythm, source pane, status bar, titlebar menus, the dialog family, appearance and mind-map popovers, instant editing, the file sidebar, the Git panel (commit box/diff coloring/branch dropdown) and small-window chrome.
- 🎨[Improved]-Reading-area link color, table-header background and task checkboxes follow the active palette; instant-edit hint line height matches the prototype.
- 🎨[Improved]-System menu check states and the recent-files list refresh in real time; switching languages applies instantly without a restart.
- 🎨[Improved]-Shortcut hints show ⌘/Ctrl per platform; the Help docs moved in MCP interface and CLI reference pages, and quick-start links all point to this repository.

## V3.0.0.8（2026-12-26）

- 🎨[Improved]-The Git menu stays permanently visible to match the prototype: it remains shown when no folder is open or no repository exists, repository actions gray out by state, the no-repository state links straight to remote settings, and menu actions still run while the panel is closed.

## V3.0.0.7（2026-12-19）

- ✨[New]-Export failure error dialog: the failure reason expands to show full details with one-click copy, making file-lock and permission issues easier to diagnose.
- ✨[New]-Document and save-state panel: clicking the document name in the title bar shows the current file, save location, save state, last save, and draft recovery.
- ✨[New]-Seamless upgrade from older versions: the in-app update source now points to the official repository, so 2.x (Avalonia edition) upgrades directly to 3.x; the settings file keeps the same name, format and path, and theme/language/typography/density/window/Git/MCP settings take effect automatically after the upgrade.
- ✨[New]-Recent files and recent folders are imported read-only once from the legacy data directory; old files stay untouched.
- 🐛[Fixed]-Legacy custom palettes and custom typography keep reading and writing their original format (11/9-field format), so custom themes survive the upgrade.
- 🎨[Improved]-The local data directory is unified under %LOCALAPPDATA%\Vex (settings/recents/drafts/logs/crash reports/templates/MCP audit) and no parallel directories are created; the single-instance pipe is renamed to isolate from the legacy version.
- 🎨[Improved]-File menu aligned with prototype entries: "Copy Markdown" moves from the menu to the command palette; the sidebar width returns to the prototype standard; the update notice sits closer to the prototype.
- ✨[New]-Cross-block drag selection in instant editing: in edit mode you can drag-select across blocks and copy contiguous Markdown; selection and per-block editing are mutually exclusive, and Esc clears the selection.
- ✨[New]-Six-act guided tour script: instant editing, outline and mind map, typography, Mermaid, presentation, save and share — each act advances on real user actions.
- 🎨[Improved]-About dialog and Help menu aligned with the prototype: logo, Chinese name, slogan, version badge (links to the release page), build time, license and links row, copyright footer; the Help menu gains Check for Updates, Official Website and Feedback.
- 🎨[Improved]-Find feedback: shows "No matches in the document" when nothing matches and "{0} matches" otherwise; reading and mind-map layouts no longer show the replace row.
- 🐛[Fixed]-Highlight refresh race caused by duplicate subscriptions from find-input debouncing.

## V3.0.0.6（2026-12-19）

- 🐛[Fixed]-Borderless windows regain edge resizing and title-bar double-click maximize/restore (the custom title bar now declares drag regions and uses extended client-area adornments).
- 🐛[Fixed]-Fixed a lost condition that collapsed the outline on any key press; now only Escape collapses it.
- 🐛[Fixed]-Window-level horizontal scrollbar and navigation-bar settings button clipping: context-menu coordinates clamp to the viewport, the Git diff menu re-anchors to the panel, and root-node overflow gets a fallback.
- ✨[New]-Link click system: web pages, local files, directories and relative paths are all clickable, with relative links resolved against the document directory; .md files open in-app, while directories and files can go to Explorer or an external editor.
- ✨[New]-Settings gains "link open preference" (in-app first/Explorer/external editor) and external editor auto-scanning (VS Code/Trae/Visual Studio/IntelliJ IDEA).
- ✨[New]-Export watermark: HTML/PNG/PDF exports tile rotated text per watermark preferences (Word not yet supported; a later version will follow).
- ✨[New]-PDF and Word import: per-page PDF extraction and docx heading styles mapped to Markdown headings.
- ✨[New]-Typography themes applied in reading view: heading colors and decorations plus quote accent bars from the 11 themes enter the Markdown render path.
- ✨[New]-File panel list/tree switch (list mode includes git badges, drag-and-drop and context menu); custom typography font selection persists.
- ✨[New]-Guided-tour live gating and spotlight cursor: "Next" unlocks after a step's interaction completes, and the session layout snapshot restores afterwards.
- 🎨[Improved]-Find matches auto-scroll into view in reading/preview mode.

## V3.0.0.5（2026-12-19）

- ✨[New]-The guided tour upgrades to story cards in four modes (intro/live/result/final), with step dots, Back, multi-segment spotlight masks and an indicator ring all in place.
- ✨[New]-Clicking the update pill pops an anchored changelog layer: entries are grouped and colored by New/Improved/Fixed/Removed, with the full changelog and an Update Now entry.
- ✨[New]-Menus completed to the full prototype set: New Window (Ctrl+Shift+N), sample documents, Import (HTML available), Reopen with Encoding, Show Word Count, UI motion, Full Screen (F11), Open File Location, Remove from Workspace.
- ✨[New]-Shortcuts aligned with the prototype: Ctrl+K inserts a link (auto-wraps the selection), Ctrl+Z/Y, five format keys for inline code/strikethrough/highlight/super/subscript, Alt+F/V/H menu accelerators, slash focuses file filtering, F11 full screen.
- ✨[New]-File panel sort menu (exclusive single choice with a check), 32px context-menu rows with accent hover, dashed drop-target highlight while dragging, and list/tree button slots.
- ✨[New]-Toolbar overflow menu: in narrow windows buttons collapse into 5/8 slots with a two-column popover and arrow-key roaming; the Mermaid picker becomes an anchored flyout and group tabs gain 110px live-rendered thumbnails.
- ✨[New]-The status bar becomes a floating chip with a bottom-right toast (auto-dismisses after 1900ms); switching to the narrow-window tier auto-collapses file navigation with a hint.
- 🐛[Fixed]-File tree hierarchical indent restored to 16px per level with root children flush-left, matching the prototype.
- 🐛[Fixed]-UTF-8 BOM files no longer mix front matter into the outline; relative-path svg/png in preview load correctly (root cause of the "failed" card removed); code blocks regain Monarch syntax highlighting.
- 🎨[Improved]-Default palette changed to teal; the 34px title bar aligned with the prototype (Git menu shows only in Git mode, dropdowns size to content, menu rows 32px/14px); the layout picker became a four-column thumbnail grid; the command palette shows groups and gestures; settings switches became 36×20 toggles with encoding/line endings filed under General and File; the template center gained pill grouping and row hover actions; typography panel cards and the 430px custom modal; plus pixel-by-pixel alignment for the status bar, breakpoints, watermark preview and more.

## V2.4.1.0（2026-12-13）

- ✨[New]-Block drag reorder supports Esc to cancel: pressing Esc during a drag ends it immediately and clears the indicator line, leaving document order unchanged. (V2.4.1.0)
- 🐛[Fixed]-Reading-mode selection triple fix: drag selection across list items dropped items, table box selection did nothing, and code-block line hits landed on the wrong segment; copy concatenation is fixed along the way. (V2.4.1.0)
- 🐛[Fixed]-Three roots behind tables still being unselectable on real machines: the virtualization decorator broke table detection, frame-split building missed selection registration, and lazy block rebuilding detached the registry. (V2.4.1.0)
- 🐛[Fixed]-The first press in the reading view shifted the whole viewport: the preview scroller's focus BringIntoView is disabled and drag landing points are accurate again. (V2.4.1.0)
- 🔧[Engineering]-Restored installer scripts hit by comment cleanup, synced snapshot checksums, and the installer contract tests pass again. (V2.4.1.0)
- 🔧[Engineering]-The library test project compiles again, with two overly tight assertions calibrated to actual behavior. (V2.4.1.0)
- 🔧[Engineering]-Comment cleaner coverage strengthened: Shell/T4 cleanup added, CSS, Astro and inline scripts supported, and Inno constants no longer caught in the crossfire. (V2.4.1.0)
- 🔧[Engineering]-Reading context-menu verification now accepts both old and new body controls, and the code-block copy menu is allowed by design. (V2.4.1.0)

## V2.4.0.0（2026-12-11）

- ✨[New]-The Mermaid chart family expands to 33 types (aligned with the full official Mermaid 12.1.0 set): a pure .NET in-house rendering layer adds nine types the Mermaider library does not cover and upstream has not scheduled — swimlane, use case, ZenUML sequence, Agent flow, fishbone, Wardley maps, Cynefin framework, event modeling and grid layout; the in-house family shares one pipeline with library charts — theme following, LRU cache, zoom viewer and WeChat copy-to-image all apply automatically; the gallery adds a "Structure & Flow Extensions" group, insert snippets and the command palette expand in sync, and all four languages are covered. (V2.4.0.0)
- 🐛[Fixed]-Seven items from the in-house family visual self-check: fishbone level conversion errors pushed every category onto the first spine; ZenUML standalone @return replies drew solid lines by mistake and nested method calls lacked call arrows; Agent flow lost the whole dashed and bold edge classes (the edge gate did not recognize -.->/==> notation), node-to-container reference edges were wrongly filtered out, and containers covered member edges; use-case actor labels carried syntax quotes and include/extend decorated edges disturbed layering, scattering use cases outside boundaries; event modeling left a large blank area at the canvas bottom; Cynefin migration edges covered entries inside domains; Wardley notes overlapped component labels. (V2.4.0.0)
- 📦[Dependencies]-Avalonia full set 12.2.1; Semi.Avalonia 12.2.0-beta2 (aligned with the Avalonia 12.2 line); TextMateSharp 3.0.1 goes stable; the three ModelContextProtocol packages 2.4.1; Svg.Skia 5.2.5 and Svg.Controls.Skia.Avalonia 12.2.0.1; Ursa.Themes.Semi 2.3.2; ReverseMarkdown 6.4.1, the December PdfPig alpha and three test-stack packages upgraded together; ImageSharp holds on the last 3.1 release (3.2 onward blocks on build-time license checks); SkiaSharp/HarfBuzzSharp stay on the Win7 compatibility freeze line. (V2.4.0.0)

## V2.2.2.5（2026-12-08）

- ✨[New]-The recents menu gains a "Recent Folders" section: opened folders (workspaces) are recorded automatically, capped at 5, deduplicated and pinned to top; clicking opens the whole directory as a workspace; vanished directories are removed automatically with a notice (four languages); "Clear Recent" clears files and folders together. (V2.2.2.5)
- 🐛[Fixed]-Clicking a link in preview opened two browser tabs at once: the open logic existed in both the paragraph control and the attach layer, so the same paragraph executed through two stacked paths; it is consolidated so only the owning paragraph control opens the link while the attach layer merely reports the host (phishing-confirm semantics unchanged); a real-mouse regression pin is added. (V2.2.2.5)
- 🐛[Fixed]-Preview did not refresh when an externally rewritten document image changed (it only refreshed after switching away and back): images now reload precisely by reference — external file changes match in-tree images by path, recompute the cache key (file size + write time) and decode again; workspace event streams (JIT events / AOT 10-second fingerprint polling) and single-file watching trigger both ways, while unreferenced instances cost nothing. (V2.2.2.5)
- ⚡[Improved]-Three file-watching robustness items: under AOT, single-file watching disables FileSystemWatcher event monitoring (previously still used; this app has a history of random stackless crashes and AOT offers no stack to inspect), replaced by 10-second periodic timestamp checks (same cadence as file-tree fingerprint polling, zero steady-state cost); on JIT the same polling backs up FSW silent death (it stops raising events after buffer overflow, confirmed bug dotnet/runtime#81226); all FSW event handlers gain guards (an unhandled exception in a callback terminates the process by design, #41737) while the Error auto-restart chain remains. (V2.2.2.5)
- ⚡[Improved]-Three CI stability fixes for the scroll-drag gate scenario: the probe opens a document before switching to reading layout (on a clean config new users default to instant editing and the preview panel does not exist, causing a guaranteed CI null reference), missing named controls now fail with evidence, and on failure the probe output is written line by line into the error annotation and step summary. (V2.2.2.5)

## V2.2.2.4（2026-12-06）

- 🐛[Fixed]-Four "dead on arrival" breaks in block drag reorder: the grip was orphaned by display-face switching (SetDisplay's Clear never restored the resident part — on hover IsVisible flipped true while the control floated outside the tree, so it never appeared); a ButtonBase-class handler marked PointerPressed as handled (default subscriptions never fired and the drag loop never started); the grip tooltip localization key was dead (all four language JSONs existed but the generated field was missing, so the code hardcoded Chinese); the insertion indicator never drew (AdornerLayer only arranges children with an AdornedElement, and after adding the declaration the offset updates stopped matching the arrangement — replaced with a container-owned Canvas overlay). A new record-reorder probe covers six real-mouse states and pins five invariants — "grip visible and in the tree / press shows the indicator / release removes it / drop reorders / undo restores byte-for-byte" — wired into release verification and CI (UiVerification, fourteen scenarios). (V2.2.2.4)
- 🐛[Fixed]-A huge blank placeholder remained after deleting an image in instant editing: image-bearing paragraphs are permanently in edit mode, and deleting the image syntax flipped HasImageSyntax to false, short-circuiting the inline image host's guard — it only ever injected and never removed, leaving an 828×518 Image sibling hanging over the visible edit layer, unclaimed. Injection became bidirectional (syntax judged from the editor's live text; when it disappears, presenter.ImageUrl clears and the overlay layer withdraws), and the guard loosened to "editing"; a new InlineImageDeleteReclaimTests regression pin is added. (V2.2.2.4)
- 🐛[Fixed]-WeChat Official Account copy styles aligned with the editor sandbox: quote blocks are no longer replaced by the platform's own teal quote component (a section now carries the left border and themed background instead); all backgrounds switch to long-form background-color (the platform strips background shorthand, which previously lost the table-header fill and dropped code blocks to the editor default); H2 underline follows the theme's per-level heading color (previously a fixed gray border color); tables align with reading view (bold header fill, body rows keep only horizontal rules instead of a full grid); semi-transparent theme colors composite to opaque 6-digit hex over white (the platform cannot parse 8-digit #AARRGGBB). (V2.2.2.4)
- 🐛[Fixed]-Three reading height-estimation fixes: footnote groups estimate height by "count × lines" (Markdig's footnote group SourceSpan covered the whole document, so source-length estimation produced 130k pixels, over 30% of the first-frame scrollbar height); cross-switch height caches accept only real measurements, bucketed by "block fingerprint + style signature + measured width bucket" (estimates and zero-width first-frame measurements were previously written back as measured, letting old heights leak into new typography after a theme switch); inline text width no longer uses Inline.ToString() (it returns the type's full name, so footnote backlinks measured as a string of type names). (V2.2.2.4)
- ⚡[Improved]-Per-type height estimation calibrated against per-block measured profiles: body text wraps by rendered text width (full-width 1em/ASCII 0.5em/space 0.25em), tables by row count plus cell character volume, headings by a font-size heuristic; total deviation for the remaining types moved −36%→−3.3%, the first-frame scrollbar height of a huge document now differs from the real value by 0.16% (previously 15%), and total-height wobble during fast dragging dropped from 33% to under 1%. (V2.2.2.4)
- ⚡[Improved]-Two new release-gate scenarios: scroll-drag (the scrollbar survives fast dragging — a huge document is dragged 20 large round trips by the thumb, pinning that the materialized set stays windowed throughout, no single step breaks the 5-second ceiling, the viewport is fully covered afterwards, and per-block estimation profiles land in artifacts) and record-reorder (five real-mouse invariants for the block drag grip). Both run with the release verification script and CI; UiVerification rises to fourteen scenarios. (V2.2.2.4)

## V2.2.2.3（2026-12-01）

- 🐛[Fixed]-Fence completion language pollution: typing ```csharp plus Enter now shows only the language name in the bottom-right language box (the core previously concatenated the whole line again, extracting the language as csharp```csharp``); languages containing backticks are judged illegal fences under CommonMark and no longer convert; backtick exits auto-pairing (the ``` typing flow wins, no fourth ` is inserted); committing an old paragraph on focus loss no longer writes the original text back into the code block body. (V2.2.2.3)
- 🐛[Fixed]-Instant editing font mismatch: plain-text paragraphs now have identical font family/size/line height in edit and rendered states (the custom paragraph control path always fell into the fallback branch, making text visibly jump when entering and leaving edit). (V2.2.2.3)
- ✨[New]-Block-leading todo markers: [] / [ ] / [x] at line start plus a space converts to a checkbox list item on the spot, the checked state follows the marker, and Enter continues the list. (V2.2.2.3)
- ✨[New]-The code block language box becomes read-only, showing the language name (Typora-style tinted float); editing requires a click, so accidental pastes no longer pollute the language. (V2.2.2.3)
- ⚡[Improved]-Switching documents force-exits the block being edited, so uncommitted edits no longer merge into the new document. (V2.2.2.3)
- 🐛[Fixed]-With auto-save enabled, switching files saves silently instead of popping a confirmation dialog that breaks the flow. (V2.2.2.3)
- 🐛[Fixed]-The file list switches to Explorer-style natural sort: 10- now sorts after 1- and 2-, with numeric segments compared by value. (V2.2.2.3)
- 🐛[Fixed]-Git badges discover the repository root upward: workspaces opened in a subdirectory show badges immediately, without needing to click the Git menu once first. (V2.2.2.3)

## V2.2.2.2（2026-11-30）

- ⚡[Improved]-Three first-load fixes for long code: oversized code blocks no longer tokenize twice (previously tokenized synchronously in full then discarded, tokenized again in the background with the first pass on the UI thread); dense code with few lines and many characters no longer highlights empty; highlight re-theming preserves selection and line-break state. (V2.2.2.2)
- ⚡[Improved]-Bucketed decoding for body images: downsample by display width (down only, never up), cutting steady-state memory for 4000px screenshots from about 48MB to 3MB; failed loads get a 30-second negative cache so scroll re-materialization stops re-issuing failed requests; remote image disk caching is enabled (no directory was configured before, so remote images re-downloaded every time) — reopening is instant and images remain viewable offline. (V2.2.2.2)
- ⚡[Improved]-A reference reverse index for incremental reading renders: adding or removing headings refreshes [TOC] instantly (stale TOC titles never updated before); local edits in long documents with footnotes/link references no longer trigger a full-document re-render (footnote documents previously always rendered in full). (V2.2.2.2)
- ✨[New]-Instant editing slash menu: typing / on an empty paragraph line pops a block-type menu (heading/list/todo/code block/quote/table/divider/image) with live filtering as you type, arrow keys + Enter to confirm, Esc to close. (V2.2.2.2)
- ✨[New]-Image file drag-and-drop in instant editing: drag images from Explorer into the editor to insert at the drop point, auto-copied into assets/. (V2.2.2.2)
- ✨[New]-Web paste to Markdown upgrade: paste cascade (image→HTML→text routed intelligently); conversion losses are reported as itemized details (e.g. "styles & scripts ×2, images ×1"); images missing src join the loss list. (V2.2.2.2)
- 📦[Dependencies]-PdfPig follows the new alpha, ReverseMarkdown 6.3.1; the central package list drops 3 dead zero-reference entries (DI ships with the framework; Xaml.Loader and System.Drawing.Common had no consumers). (V2.2.2.2)

## V2.2.2.0（2026-11-25）

- ⚡[Improved]-Reading view defaults to full layout: ordinary documents no longer use windowed virtualization — the whole document is measured and arranged, and the "blank bands while scrolling" caused by window-decision drift retire with the architecture; extra-long streaming documents can still enable virtualization explicitly, and the deferred block-build threshold becomes configurable (previously hardcoded at 200 blocks). (V2.2.2.0)
- 🐛[Fixed]-Three fixes for "clicking the body after drag-reading moves the viewport up": clicking side gutters or inter-block gaps no longer yanks the cursor and viewport to the document end (the Typora semantics of "clicking below the body lands at the last block" are preserved); reveal no longer scrolls the whole view to expose a block's bottom edge or align its top — the viewport stays put when the block top is visible; preview following the editor cursor becomes "follow without stealing the screen" — if the target line is inside the viewport nothing moves, and body changes like ticking a task checkbox while reading no longer drag the viewport toward the editor cursor. (V2.2.2.0)
- 🐛[Fixed]-The instant editing undo stack is unified and restores selections precisely; Esc atomically cancels editing without writing half-finished content back into the body, with Raw blocks fixed in sync. (V2.2.2.0)
- 🐛[Fixed]-Clear formatting parses by Markdown semantics and no longer damages inline syntax structure. (V2.2.2.0)
- 🐛[Fixed]-Code block write-back preserves fence markers and nesting context, so editing code no longer loses the ``` language annotation. (V2.2.2.0)
- 🐛[Fixed]-Line breaks inside table cells convert to HTML breaks without breaking table structure, and Tab / Shift+Tab grid navigation between cells is added. (V2.2.2.0)
- 🐛[Fixed]-Plain-text paste validates the document and selection while waiting, so slow pastes no longer land content in the wrong place. (V2.2.2.0)
- 🐛[Fixed]-Markdown pairing continuation corrected, lowering typing overhead in instant editing for long documents. (V2.2.2.0)
- 🐛[Fixed]-Source view search caching: repeated searches no longer rescan the whole document, all matches stay highlighted persistently, and highlights refresh to new offsets after replace. (V2.2.2.0)
- 🐛[Fixed]-Failed Mermaid chart renders can be retried, and retries are no longer disturbed by stale streaming-generation results. (V2.2.2.0)
- 🐛[Fixed]-Mind map node identity stabilized: layout drift of deep nodes and tooltip misalignment are fixed. (V2.2.2.0)
- ⚡[Improved]-Formulas join find highlighting and drag-select copy: find matches cover formula content, and cross-block selection copy no longer drops formulas. (V2.2.2.0)
- ⚡[Improved]-Image decoding moves to the background: large images no longer block body rendering; remote image cache invalidation gets a unified entry point. (V2.2.2.0)
- ⚡[Improved]-Long-document scroll positioning in reading switches to a prefix index + binary search, making scrollbar dragging more responsive. (V2.2.2.0)
- ⚡[Improved]-New users start in instant editing mode by default; source view usage preference is remembered independently, and the two modes no longer overwrite each other. (V2.2.2.0)
- ⚡[Improved]-Keyboard access and accessibility filled in: common operations gain keyboard paths and persistent hints, interactive controls gain automation names and focus feedback. (V2.2.2.0)
- 📦[Dependencies]-Avalonia 12.1.6→12.2.0; the in-house component library upgrades to 12.2.0.1 (version line moves to 12.2.0.x, first release); the Svg full set, Mermaider 0.18, ReactiveUI 28 and the latest SkiaSharp/HarfBuzzSharp previews upgrade along; Avalonia.Skia is pinned to match the main version, fixing a type-load crash caused by the SVG transitive dependency dragging the Skia adapter to an older version. (V2.2.2.0)
- 🔧[Engineering]-The Vex website moves into this repository under src/Web for same-repo maintenance — docs/changelog/design prototype changes publish as they land (deployment switches to manual upload); tiered commit/push gates land — pre-commit second-level static checks + incremental build, branch push build + three xunit suites, and the tag full release gate unchanged; UiVerification presentation-scenario assertions update with the reading default full layout (whole-document materialization replaces virtualization window counts). (V2.2.2.0)

## V2.2.1.0（2026-11-24）

- ✨[New]-File tree Git status badges (leading status slots, classic VS language): managed-and-clean shows a gray lock, modified/renamed a red check, added a green plus, untracked an empty slot (no glyph when not under control); folders aggregate change glyphs only. A resident collection service refreshes from four trigger sources — workspace snapshot, file monitoring, document save to disk, and Git change operations (panel commits and MCP git tools notify instantly, so badges clear immediately even when a commit changes nothing in the workspace). (V2.2.1.0)
- ⚡[Improved]-Git panel change rows: octicon icons + per-row add/delete stats (green/red +/− counts) + a colored status word column, replacing the old 18px outlined box with a 6px dot; the Conflicted mapping is added (FileStatus.Conflicted was previously swallowed). (V2.2.1.0)
- ✨[New]-Full branch management in the Git panel (aligned with GitHub Desktop): the top-bar sync button swaps actions by state — no remote "Publish repository…", ahead "Push origin ↑n", behind "Pull origin ↓n", in-sync "Fetch origin", clickable in the synced state instead of disabled; the repository dropdown switches between open directories and attached roots; the branch dropdown has filtering and three groups (Default/Recent/Other) with create (optional base branch) / switch / rename / copy branch name / delete (confirm popover) / merge into current branch; the title bar gains a Git app menu (shown only in Git mode); tag creation and tag push move to the history commit context menu. (V2.2.1.0)
- ⚡[Improved]-The reading-mode front matter metadata card becomes a GitHub-style key-value table: two-column key/value rows with separators and rounded tags/categories badges; all text is selectable and copyable, included in the Ctrl+C cascade. (V2.2.1.0)
- 🐛[Fixed]-The reading copy pipeline is rebuilt: the Ctrl+C cascade takes effect (native selection inside blocks previously failed silently); pressing the key with no selection no longer copies the whole document as a fallback; the default context menu retires (when the host opts in, only "Copy Selected Text"). (V2.2.1.0)
- 🐛[Fixed]-The instant editing scrollbar could not be dragged: the blank-click-to-place-cursor Tunnel handler now lets ScrollBar presses through, and the thumb drags again. (V2.2.1.0)
- 🐛[Fixed]-Cross-block edits were silently swallowed within the 650ms undo merge window: when the stack top cannot be extended an independent undo entry is pushed, so undo no longer loses edits; includes a stress test on large documents mixing block types. (V2.2.1.0)
- 🐛[Fixed]-Streaming Markdown core front matter freeze violation: a document-leading --- was frozen by the splitter as a thematic break, violating "prefix parse ≡ whole parse"; fixed by suspending the whole block until its closing line and freezing once (spec §3.2 F5). Streaming equivalence tests and benchmarks move into this repository in sync. (V2.2.1.0)
- 🐛[Fixed]-Double BOM in the library's embedded i18n JSON made whole-file parsing fail and fall back to raw key names; bad BOMs are stripped with write-time self-verification. (V2.2.1.0)
- 🐛[Fixed]-Win7 AOT file tree periodic refresh fallback: directory changes went unnoticed with FileSystemWatcher disabled; switched to directory fingerprint checks at zero steady-state cost. (V2.2.1.0)
- 🐛[Fixed]-Git network operations froze the UI: push/pull/fetch previously ran LibGit2Sharp transfers synchronously on the UI thread (anywhere from seconds to minutes); they move to a background thread — buttons return instantly and a toast confirms completion. (V2.2.1.0)
- 🐛[Fixed]-The Git panel did not follow opening/switching directories in Git mode: it kept showing the old repository context; it now subscribes to workspace-switch events and rebuilds — switching repository roots refreshes the panel, non-repository directories return to the initialization hero area, and attached roots only enter the repository dropdown. (V2.2.1.0)
- 🔧[Engineering]-Gates: changelog category assertions switch to wildcard shape validation (every entry must carry a [category] tag, so categories no longer need enumeration upkeep); the git-badges UI verification scenario and equivalence tests are checked in, with the full 333+ test suite green. (V2.2.1.0)
- 🔧[Engineering]-Gates and scenarios: the popup-layout scenario aligns with the title bar's "3 resident + Git only in Git mode" rule (the Git item collapses in file mode and takes no part in layout measuring or popover traversal); verify-release local artifact paths are corrected to the temp_files convention — the local release gate previously always failed outside CI (the artifact root remained in-repo artifacts). (V2.2.1.0)

## V2.2.0.0（2026-11-21）

- ✨[New]-Win7 x64 compatibility: the .NET 11 NativeAOT mainline build starts and runs on Windows 7 — VC-LTL 5.3.1 (CRT switches from UCRT api-sets to msvcrt.dll) + YY-Thunks 1.2.4-beta.2 (link-time thunks for Win8+ APIs) + a shim DLL `api-ms-win-core-synch-l1-2-0.dll` (105KB, emulating futex with SRWLock+CONDITION_VARIABLE, covering residual imports of the official libSkiaSharp/av_libglesv2 prebuilt binaries). The PE import table measures 0 api-ms residues; Win11 is unaffected (API Set schema takes priority), and a Win7 x64 real machine boots into the main interface. (V2.2.0.0)
- ❌[Removed]-The win7-archive branch officially retires and is deleted — the mainline now supports Win7, so the freeze branch is no longer needed. (V2.2.0.0)
- 🔧[Engineering]-Release gates: the pre-push hook enforces local verification — pushing a v* or lib-v* tag first runs local verification identical to CI (build + three xunit suites + UiVerification twelve scenarios + win-x64 AOT publish + the three AOT validators), and failure blocks the push. (V2.2.0.0)
- 🐛[Fixed]-Appearance menu density switching: controls in an already-open popover resize with density immediately (width moves to resource binding), fixing the "Already-open appearance controls update immediately" verification. (V2.2.0.0)
- 📄[Docs]-New "Blog_Win7 Compatibility": how the .NET 11 NativeAOT Win7 compatibility root cause was located and the three-layer solution. (V2.2.0.0)

- ⚡[Improved]-Instant editing per-keystroke hot path drops O(whole document): `MarkdownLiveTextBuffer` caches the full text and group ranges, and plain-text edits recompute only the edited group's fragments and splice them back (the old path ran a whole-document `Write` twice per keystroke — host selection read-back serialized it again). Library benchmark, 229KB/3000 blocks: **1.76 → 0.08 ms/keystroke (22×), allocations 303 → 22 MB (14×)**; at 22KB, allocations 68 → 4 MB. Two pre-existing write-back fidelity defects are fixed along the way: no blank line is inserted between canonical members of a group (editing a tight list no longer loosens it) and headings inside quotes keep their `##` level on write-back. (V2.2.0.0)
- ⚡[Improved]-Instant editing typography rebuild trimming: normal typing (no selection/no composition) skips per-span selection splitting, the display buffer switches to pooled arrays, and run parsing caches by source reference. Cost breakdown on record: a 9.7KB paragraph parses in 0.12ms vs 8.0ms for a full `TextLayout` reflow (98% of the cost) — line-by-line incremental typesetting (reflowing only the line containing the change point) would require a custom line-level layout engine and is scheduled as a dedicated first-phase train. (V2.2.0.0)
- ⚡[Improved]-Instant editing undo adopts the host's grouping strategy (650ms/32-character merging) and memory budget (dual caps of 200 entries + 8M characters, oldest dropped first): the undo stack no longer balloons to 200 full-document copies on long documents; external rewrites group by themselves and subsequent typing starts a new group. (V2.2.0.0)
- ✨[New]-Alignment-based replacement for external rewrites: `ApplyExternalEdit` matches by group canonical prefix/suffix, reusing models and views for unchanged groups and rebuilding only the affected middle segment; preview task-check write-backs were previously dropped silently in instant editing layout and are now forwarded too, preserving edit state, cursor and undo history. (V2.2.0.0)
- ✨[New]-Clipboard image paste: Ctrl+V detects clipboard images (Explorer file copies and system screenshot PNG bitmaps), saves them per image preferences as `assets/paste-<timestamp>.png` and inserts a Markdown link; misses fall back to default text paste. (V2.2.0.0)
- ✨[New]-Window position persistence: the last normal-state top-left corner (device pixels) is remembered; launches across screens or after resolution changes clamp back into the hosting screen's work area to keep the title bar reachable; with no record the first launch stays centered. (V2.2.0.0)
- 🐛[Fixed]-Three i18n gaps: command palette watermark and key hints, the floating toolbar's view badge (refreshes on culture switch), and six user-visible GitService exceptions (moved to stable error codes + code-based UI localization) — these screens previously stayed Chinese after switching to English/Japanese. (V2.2.0.0)
- 🐛[Fixed]-UI density drives popover geometry: settings card 675×700, settings left column 147, appearance menu 430, and the Mermaid gallery scroll area 375 now scale ±6% with the three density tiers (five new `VexUi*` tokens); one duplicated consecutive separator is removed from the toolbar. (V2.2.0.0)
- 🧹[Cleanup]-Dead code left over from the retired status bar is removed: ShellStatusViewModel (DI/constructor parameters/properties), the VexStatusBadge control, its control theme, and semantic keys used only by it (BorderBrush is kept as vex-switch reuses it). (V2.2.0.0)
- 📄[Docs]-The benchmark report logs two rounds of per-keystroke hot-path and typesetting cost breakdown data; the acceptance doc adds an "IME / DPI real-machine acceptance checklist" (including this round's window position persistence and clipboard image paste items) and corrects the outdated wording of the §7 UI density row. (V2.2.0.0)

- 🐛[Fixed]-The MCP settings "Test Connection" button was white-on-light and unreadable: `Button.primary` was defined twice with conflicting cascade results (WorkbenchStyles pinned white text + halo, the Shell theme set a solid background, and mcp-pill's light background with black text overwrote each other); per the prototype, `.vex-button.primary` in the highest-specificity selector now completes a solid accent background + accent border + on-accent text. (V2.2.0.0)
- ⚡[Improved]-Preview scroll fallback moves to block-level ratio: when the target block is not materialized it is estimated by "block index + in-block progress ÷ total blocks" (the old caretLine/lineCount ratio could be off by several screens when block heights differ greatly); rendered blocks still use exact landing. `PreviewScrollRatio` retires. (V2.2.0.0)
- ⚡[Improved]-Instant editing undo becomes operation-based: plain-text typing pushes block-level flip entries (memory O(blocks)), undo flips straight back to the block text and syncs that block's view without rebuilding the whole document; flip failures fall back to a whole-document snapshot; view switches keep granularity through the internal entry channel. (V2.2.0.0)
- ✨[Feature]-Code blocks stay in edit state: losing focus no longer flips back to rendered state (edit-state visuals match the preview, Typora-aligned); Esc still restores the pre-entry content and Ctrl+Enter still commits explicitly; Mermaid source overrides keep the flip behavior. (V2.2.0.0)
- ✨[Feature]-http images embed in edit state: remote images load asynchronously (disk cache/32MB cap/SVG rasterization/GIF first frame), reflow repaints when ready, failures cool down 30s; fixes the defect where an unavailable image's transparent placeholder made body content vanish — it falls back to showing the source. (V2.2.0.0)
- 📄[Docs]-New "Test Document" (docs/测试文档.md): 220 white-box manual test scenarios across 19 modules, each in a four-part precondition/steps/expected structure, with environment preparation, local substitute facilities (bare repository, MCP JSON-RPC scripts), the full shortcut table and a comparison of 18 known limitations. (V2.2.0.0)
- 📄[Docs]-The benchmark report logs the line-by-line typesetting evaluation (Avalonia master exposes TextRunCache in #21030; a small change plugs it in after upgrade; 12.0.2 lacks the API, so the custom line-level engine stays on hold) and the rope / token single-sourcing / instant-view find-replace conclusions. (V2.2.0.0)

- ⚡[Improved]-Instant editing typesetting adopts `TextRunCache` incremental reflow (TextLayout accepts it directly from Avalonia 12.1.6): appending at a paragraph end drops 13.27 → 4.48 ms/run (3×) with 4× fewer allocations; three invalidation rules (global shaping signature / overlay geometry changes invalidate fully, text changes fall back to the start of the dirty line, unchanged text skips invalidation); equivalence tests across five scenarios (append/middle insert/middle delete/inline code/image fallback) match character for character. Correcting the earlier assessment: Vex actually references 12.1.6 (which has this API) — the "pending upgrade" premise never existed. (V2.2.0.0)
- ✨[Feature]-Instant editor heading alignment follows the typography theme: the reading view already bound alignment resources via HeadingRenderer, but the edit box was always left-aligned — alignment now holds while typing according to the document's typography data (centered-heading themes such as SoftSage). (V2.2.0.0)
- 🛡[Data Protection]-Body saves become atomic writes: manual/auto/save-as all use "temp file + replace", so power loss no longer truncates documents; auto-save keeps its exclusive-read verification semantics (the tiny race window between verification and replace is backed by the external-modification flow), closing the "saving is not transactional" acceptance item. (V2.2.0.0)
- 🛡[Security]-MCP access tokens are encrypted at rest: Windows DPAPI (CurrentUser) with Base64 fallback on other platforms, a self-describing dpapi: prefix, and automatic migration of old plaintext; closes the Windows part of "token not stored in the system credential library". (V2.2.0.0)
- 🛡[Data Protection]-Config read-modify-write gains a cross-process mutex (Local\Vex.AppSettings.Write, degrading after a 2-second timeout): concurrent instances no longer lose keys, closing the "config only has an in-process lock" item. (V2.2.0.0)
- 🐛[Fixed]-The language menu width joins the density tokens (VexUiLanguageMenuWidth). (V2.2.0.0)

- 📦[Dependencies]-Full NuGet upgrade audit and upgrades: Semi.Avalonia(.ColorPicker) 12.1.0.2, SkiaSharp 4.159.0-rc/HarfBuzzSharp 15.0.0-rc (matched previews), CodeWF.Toolkit 1.1.10; Markdig/Ursa/Avalonia/AvaloniaEdit/Mermaid/Svg.Skia/PdfPig/ReverseMarkdown/LibGit2Sharp/MCP/AnimatedImage/CSharpMath/TextMateSharp 3.0.0-preview verified all current. ReactiveUI.Avalonia stays at 12.1.7 (14.7.1 is the old Avalonia 11 line: TFM net6/net7/ns2.0, depends on Avalonia 11 — do not upgrade); CodeWF.Avalonia.Controls rolls back to 12.1.6.5 due to a WindowedStackPanel width regression (a canary unit test pins width=0) until the library fixes it. AOT publish trimming warnings drop **156 → 135**, so the gate baseline can tighten. (V2.2.0.0)
- ✅[Verification]-After the upgrade all three NativeAOT validators PASS: UI assertions (64 renders across instant/source/reading with zero operation errors, outline navigation and reading chapters pass), layout verification (zero blank viewport bands during scroll storms), and runtime smoke (four languages/icons/samples/Mermaid 24); xunit 160+14+62 all green. (V2.2.0.0)

- 📦[Release]-The library package publishing pipeline is completed: after the migration the four libraries Markdown/Lite/Core/MindView lacked a NuGet publishing chain (the feed's latest was still 12.1.6.5/12.2.51 from the pre-migration library repos); a new publish-nuget.yml (triggered by lib-v* tags → pack the four libraries → nuget/login@v1 trusted publishing) is added; the four libraries unify at 12.1.6.9 and the lib-v12.1.6.9 release is live on nuget.org (Trusted Publishing is configured with a four-package policy for the Vex repository; Core is its first published version). CodeWF.Avalonia.Controls 12.1.6.9 is live and referenced; the erroneous 12.2 line can be unlisted via the libs repository unlist input. (V2.2.0.0)
- ✨[Feature]-Instant editing block drag reorder: a ⠿ grip appears at a block's top-right on hover, a 2px accent insertion line follows the drag, and releasing drops it in place (model move + whole-document rebuild, heading front decorations and quote groups refresh with order); the undo stack pushes a pre-drop snapshot so it can be undone. (V2.2.0.0)
- 🐛[Fixed]-The block drag grip tooltip uses in-library localization (a new EditorReorderGripToolTip key in four languages) instead of hardcoded Chinese. (V2.2.0.0)
- 🔧[Gating]-AOT trimming warning baseline 156 → 135 (measured lower after the upgrade, and the gate tightens accordingly). (V2.2.0.0)

## V2.1.0.1（2026-11-20）

- 📦[Release]-Migrated-library version line separation: the four library packages Markdown / Markdown.Lite / Markdown.Core / MindView keep the CodeWF.Avalonia 12.1.6.x line (12.1.6.6 this time), with versions overridden inside each library's csproj; the app itself keeps its independent version number 2.1.0.1. (V2.1.0.1)
- 📦[Release]-Library packages ship their own docs: Directory.Build.props adds PackageReadmeFile / PackageIcon, the three Markdown packages gain package-level READMEs, and the MindView README gets its version attribution fixed and ships in the package. (V2.1.0.1)
- 🐛[Fixed]-Update-pipeline regression green restored: the offscreen verification project links sources by file groups and picks up UpdateResumeMarker.cs, a new ShellUpdateViewModel dependency; all 51 update and installer handoff scenarios pass. (V2.1.0.1)
- 📄[Docs]-The Markdown streaming spec (流式规则.md) and performance baseline (基准报告.md) move into docs/ for maintenance along with the package. (V2.1.0.1)

## V2.1.0.0（2026-11-20）

- 🐛[Fixed]-Outline sidebar floating form removed: the 640/1400 width thresholds in narrow windows/three-view/zooming no longer turn the outline into a floating card; in source, reading, mind map, three-view and full screen it docks at the layout column width (Splitter drags 280–480) and the body column yields. (V2.1.0.0)
- 🐛[Fixed]-Large blank areas below the reading view viewport: the windowed virtual panel's window decision computed from cached pre-measurement heights, and deferred block builds/image loading made upper blocks taller so real positions shifted down — in-viewport entries missed materialization while "always materialized" heavy blocks drew further away (visible scrolling the 5.1C wide-inline-code long document). The window decision replays with real band heights after measuring and missed entries materialize in the same frame (capped at three rounds), closing the whole drift class within a single measurement; two new unit tests pin the "viewport coverage invariant". (V2.1.0.0)
- ✅[Verification]-The `--verify-layout` layout ground-truth probe goes live: three window tiers × four layouts assert outline docking and body flush-bottom, and reading chapter jumps/page-by-page/scroll storms during render/zooming window sizes assert zero blank viewport bands throughout, with full-window screenshots. (V2.1.0.0)

## V2.0.0.0（2026-11-19）

- 🔁[Refactored]-The five Markdown/MindView projects move into the main repo under src/ flat, unifying directory and project names to the full CodeWF.Avalonia.* names, with a /Tests/ virtual folder added to the slnx to group test projects; instant editing completes the route-one refactor on the muya/Typora model: split/merge/convert/indent semantics return to the Core pure-logic layer (107 unit tests), structural operations update incrementally (hot path eliminates whole-table rebuilds), and plain-text blocks stay single-surface permanently (no flip to rendered state on focus loss). (V2.0.0.0)
- ✨[New]-Inline image and math single-surface rendering in instant editing: `![alt](url)`/`$...$` embed as overlay paint after commit (CSharpMath vector typesetting), and the cursor entering the syntax range reveals the source; block-leading marker conversion family: `#`~`###### `→heading, `-/*/＋ `→unordered, `N./N)`→ordered (number follows input), `> `→quote (nesting deepens), ` ```lang `+Enter→fenced code block completion. (V2.0.0.0)
- ✨[New]-List Tab/Shift+Tab keyboard indent with fallback, Tab indent inside code blocks (multi-line selection indents as a whole), Ctrl+Click opens links; Mermaid gallery picker: 24 chart types in a grouped grid + popover with classic TabControl visuals. (V2.0.0.0)
- 🐛[Fixed]-Three-layer focus defects on blank documents: SetText focused before the host rebuilt (focus lost with ClearItems), switching layouts short-circuited on identical text without arming pending focus, and synchronous Focus silently failed before visibility propagation completed — real keyboard Enter/typing works across the full chain again. (V2.0.0.0)
- 🐛[Fixed]-Invisible cursor on empty documents: empty source render conversion produced an empty TextLayout (0-height cursor) + 0-width empty text edit box + collapsed block height — a transparent space stretches the line height with MinWidth and layer-height fallbacks. (V2.0.0.0)
- 🐛[Fixed]-Enter silently failed while a Chinese IME was active: with the IME on, keys arrive as Key.ImeProcessed; normalizing by PhysicalKey restores Enter/boundary navigation/merge. (V2.0.0.0)
- 🐛[Fixed]-Enter continuation inside a quote broke out into a separate quote box (Source not inherited); the list kept the old name after a file rename (RenamedFrom updates tree nodes in place); the rename dialog had a double close button and black main-button text; toolbar wide-band overflow misjudgment and selection floating-bar anchor offset. (V2.0.0.0)
- ✅[Verification]-107 unit tests (including muya spec translation and fence/marker conversion matrices); real keyboard (window.KeyPress focus routing pipeline) and IME shape probes join fix-regression; the full vex suite — 807 assertions + AOT smoke + real-machine PostMessage chain screenshot verification — is all green. (V2.0.0.0)

## V1.26.0.0（2026-11-17）

- ✨[New]-Command palette (F1): search and execution for all edit/insert/format/view/help commands — the all-commands entry after menu consolidation, with full ↑↓/Enter/Esc keyboard loop. (v1.26.0.0)
- ✨[New]-Mermaid gallery picker: 24 chart types in a semantically grouped grid with live-rendered thumbnails (Mermaider pipeline), dual entries from the toolbar and command palette. (v1.26.0.0)
- ✨[New]-Writing toolbar reworked into four groups: History (undo/redo) | Inline (bold/italic/strikethrough/highlight/inline code) | Paragraph structure (body + heading 1–6 level dropdown/quote/three list keys) | Insert objects (link/image/table/code/formula/gallery/divider/footnote) | three span keys. (v1.26.0.0)
- ✨[New]-Source-reference architecture: in-house libraries (CodeWF.Avalonia/CodeWF.Toolkit) compile via libs/ submodule source references and Vex no longer consumes their NuGet packages; the two CI build workflows check out the submodule; NuGet packing is demoted to a library release pipeline (for Vox and external consumers). (v1.26.0.0)
- ⚡[Improved]-Menus consolidate 6→3 (File/View/Help): Edit/Insert/Paragraph/Format/Tools retire — platform copy joins the "File→Export" submenu, auto-pairing moves to "View", aligning with the prototype's 1117 revision round. (v1.26.0.0)
- ⚡[Improved]-AOT publish enables size-optimization preference and identical-body method folding; layout anchor parity measurement goes live (prototype layout-anchors ±2px structural comparison, with pixel scores kept as a monitoring report). (v1.26.0.0)
- 🐛[Fixed]-The MSIX user package accidentally carried debug symbols: .pdb/.dbg are filtered when copying the publish directory, aligning with the installer and deb/dmg convention. (v1.26.0.0)
- 🐛[Fixed]-The `--git-run` four-argument form (repository+action+arguments) went unparsed: tag/push-tag actions were unreachable and fell through to launching the full GUI to wait indefinitely; after adding the pattern, the create/push channel probes all pass. (v1.26.0.0)
- ⚡[Improved]-AOT trimming warning baseline 135→156: source compilation exposed reflection-annotation gaps in library code (previously hidden behind package boundaries during package consumption); the next train adds annotations to converge. (v1.26.0.0)
- ✅[Verification]-The six-mode harness (vex/desktop-parity/elements/git-real/layout-parity/prototype-chrome) is all green; the AOT publish output passes --verify-runtime. (v1.26.0.0)

## V1.25.0.0（2026-11-16）

- ✨[New]-Git panel "Discard Changes" context-menu confirmation flow: tracked files revert, untracked files are removed, intercepted by the unified delete confirmation popover. (v1.25.0.0)
- ✨[New]-Preferences Git page supports configuring the commit identity (user name/email): when repository identity is missing, commits auto-configure repo-level user.name/email, no longer blocking a new user's first commit. (v1.25.0.0)
- ✨[New]-MCP gains the vex_git_pull tool (fast-forward pull reporting merged counts); vex_git_push/tag plug in stored PATs, making HTTPS private repository pushes work via MCP. (v1.25.0.0)
- ⚡[Improved]-Git panel visual hierarchy: top-bar section backgrounds form a header-body two-tier look, selected tabs get a pill background, status flags use same-hue tinted backgrounds distinguishable across four states, the commit button gets a check-line icon, diff deleted/context text de-emphasizes, hunk headers take accent color, and diff horizontal scrolling restores the prototype contract. (v1.25.0.0)
- ⚡[Improved]-The branch button restores the prototype's three-item dropdown (Create Tag…/Push Tag…/Branch Management), the tag form presets the "push too" checkbox; tag names get regex validation and no-commit interception. (v1.25.0.0)
- 🐛[Fixed]-The Git foundation's shared repository handle was wrongly disposed via using by HasCommits/HasIdentityGap/EnsureIdentity (LibGit2Sharp ObjectDisposedException, breaking GUI commits and the --git-run tag action); the --git-run tag action now waits for real completion and surfaces failures instead of unconditionally reporting success. (v1.25.0.0)
- 🐛[Fixed]-The prototype's deleted-status glyph was corrupted ("2" instead of a minus) and git-chip styles were missing (the title-bar status chip rendered as a bare span); the style source of truth is restored. (v1.25.0.0)
## V1.24.1.0（2026-11-16）

- ⚡[Improved]-AOT publish enables the size-optimization preference and identical method body folding: the main program drops 186.1MB→177.0MB (about -5%), trimming warnings hold flat at the 135 baseline, and gates plus runtime smoke are all green. (v1.24.1.0)
- 🐛[Fixed]-The MSIX user package accidentally carried debug symbols: .pdb/.dbg are filtered when copying the publish directory (same convention as the installer and deb/dmg), so the user package no longer drags along nearly 900MB of useless files. (v1.24.1.0)
- 🐛[Fixed]-The `--git-run` four-argument form (repository+action+arguments) went unparsed: tag/push-tag actions were unreachable and the four-argument call fell through to launching the full GUI, which stayed resident waiting; after adding the pattern, the create/push channel probes all pass. (v1.24.1.0)

## V1.24.0.0（2026-11-16）

- ✨[New]-Git management panel: GitHub Desktop-style Files/Git dual mode, Changes/History dual tabs, Unified/Split diff, checkbox commits, tag creation and push, scroll paging, context menu "Open Containing Directory", and line-level virtualized diff rendering. (v1.24.0.0)
- ✨[New]-MCP adds the four tools vex_git_status/commit/push/tag, plus the --git-run execution channel (the Vex program as the unified entry point for repository git operations). (v1.24.0.0)
- 🐛[Fixed]-NativeAOT release builds crashed randomly when browsing history/writing files: the LibGit2Sharp diff generation pipeline threw stackless NREs (fail-fast) under AOT; replaced with a managed Myers diff implementation and the repository handle switched to resident reuse. (v1.24.0.0)
- 🐛[Fixed]-FileSystemWatcher event pipeline random NRE under AOT: event monitoring is disabled in AOT publish builds; the file list relies on open-time scans and manual refresh. (v1.24.0.0)
- 🐛[Fixed]-Global unhandled exceptions write to %LocalAppData%/Vex/crash/ (AOT fail-fast leaves no managed stack in the event log; three hooks as a backstop). (v1.24.0.0)
- 🐛[Fixed]-Git panel details: Split view not showing, lag when clicking the changes list (LCS line-count degradation + background collection), list font aligned with the file list (12.5 not bold), draggable left/right divider, history scroll paging, and guide spotlight following the title bar. (v1.24.0.0)
- ⚡[Improved]-Test framework migrates to xunit.v3 4.0.3 (MTP executable runner, retiring Test.Sdk and the VSTest runner). (v1.24.0.0)
- ⚡[Improved]-Prototype sync for the branch dropdown and tag popover. (v1.24.0.0)
- ✅[Verification]-AOT dual scenarios (panel interaction / real repository commit-by-commit clicking) all green entering release. (v1.24.0.0)

## V1.23.1.0（2026-11-12）

- 🐛[Fixed]-Preferences navigation label font sizes re-attach to density tokens (the 11-03 refactor mistakenly deleted the 14/21 local values, dropping them back to inheritance; the three-tier density linkage is restored). (v1.23.1.0)
- 🐛[Fixed]-The zoom dialog auto-closes when switching documents/layouts and its scrim no longer lingers to block new content (with library 12.1.6.4). (v1.23.1.0)
- ⚡[Improved]-Dependency upgrades: the three .NET 11 GA pieces (Extensions DI/Logging, System.Drawing), SourceLink GA, TestSdk 18.12, CodeWF.Avalonia 12.1.6.4 (with Mermaider 0.16). (v1.23.1.0)

## V1.23.0.0（2026-11-11）

- ✨[New]-Reading view: clicking images and Mermaid charts pops a zoom dialog (Esc or clicking the scrim closes, follows the light/dark theme, and a card background fallback chain guarantees no see-through); in instant editing, clicking an image no longer disappears, and a source box expands above the image with live preview (Typora style; Enter or clicking outside commits, Esc cancels). (v1.23.0.0)
- ✨[New]-File tree context menu gains "Copy Path": both tree and list views copy the item's full absolute path with toast feedback. (v1.23.0.0)
- 🐛[Fixed]-MCP "Test Connection" HTTP 406: both Accept media types are sent (the official SDK enforces validation per the Streamable HTTP spec). (v1.23.0.0)
- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.6.3: unified text tooltip width/height determinism pinned (curing the first-open race where recent-files tooltips got hard-truncated to one line or showed only the drive letter); table cell font size/line height share the same source as body text; reading-state chart/media interactions are separated; Typora-style image source editing lands in the library. (v1.23.0.0)
- ⚡[Improved]-The App-side independent table font-size tier (BodySize×0.75) is removed, making typography tier switching consistent site-wide. (v1.23.0.0)

## V1.22.0.0（2026-11-11）

- ✨[New]-The MCP service protocol layer migrates to the official C# SDK (ModelContextProtocol.AspNetCore 2.4.0): in-process Kestrel hosts Streamable HTTP, with handshake, session assignment and protocol version negotiation handled by the official transport (stateful sessions + Bearer auth as before); tool/resource business dispatch, write confirmation and call auditing are unchanged; the stdio bridge upgrades to carry session and protocol version headers and supports SSE frame unwrapping. (v1.22.0.0)
- ⚡[Improved]-Upgrade to CodeWF.Avalonia 12.1.6.2: quadrant chart unification now runs before CSS variable inlining (fixing the 12.1.6.1 ordering defect); the AOT trimming warning baseline lowers 149→135. (v1.22.0.0)
- 🐛[Fixed]-The switch-stream cancel button gets an explicit 32 height/16 corner radius while exit keeps 36/18 (no longer depending on DataContext timing); quadrant chart assertions move to same-color-family tolerance; the harness keeps up with the reading sidebar-collapse behavior. (v1.22.0.0)

## V1.21.4.1（2026-11-10）

- ⚡[Improved]-Follow upstream Avalonia 12.1.6 and CodeWF.Avalonia 12.1.6.1 (Avalonia official full set synced; Prism and TreeDataGrid versions unchanged).
- ⚡[Improved]-The palette catalog regenerates in sync with library 12.1.6.1.

## V1.21.4.0（2026-11-10）

- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.5.11: quadrant chart unification color direction corrected — all four cells unify to a light accent background with accent outline (the previous version mistakenly used a neutral fill close to the background, looking nearly unfilled).
- ⚡[Improved]-The palette catalog regenerates in sync with library 12.1.5.11.

## V1.21.3.0（2026-11-10）

- 🐛[Fixed]-Recent-files hover tips show the full path with automatic wrapping and are no longer clipped by screen edges; menu items restore the "file name - parent directory" wording.
- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.5.10: mind map node/collapse-button tips switch to unified text tooltips (dark mode no longer clips single-line black backgrounds); quadrant chart rendering aligns with the prototype (same-color light fill for all four cells, clear outline, square corners); tip wrapping gets a local width cap as insurance.
- ⚡[Improved]-The prototype palette catalog regenerates in sync with library 12.1.5.10.

## V1.21.2.0（2026-11-10）

- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.5.9: the source editor "code word wrap" switch takes real effect — off = horizontal scrolling, on = soft wrap (AvaloniaEdit restoration previously hardcoded the horizontal-scroll baseline, so the switch never worked); mind map readable-fit follows vertically the section containing the edited line and no longer zooms out to the full map on first view.
- ⚡[Improved]-The mind map's initial view becomes readable-fit (75%~100%, root pinned left), with the "Fit Canvas" button kept for the full view; refitting on size changes keeps focus.
- 🐛[Fixed]-Preferences navigation selected-item text moves to text-level accent color (contrast ≥4.5:1), auto-solved across the nine palettes and light/dark themes.
- ⚡[Improved]-Prototype and implementation sync review finalized: long-line policy in source (horizontal scroll by default), dark-mode collapse-button/placeholder visibility, ghost click areas outside the canvas cleaned; the design navigation drops two unused gallery pages and all references are cleaned.
- ⚡[Improved]-Prototype i18n fully closed out (about 160 spots across preferences/update dialog/chapter and mind-map toolbars/layout switching/status word count), with two new gates: no Chinese residue in the en-US UI shell, and generated token contrast.

## V1.21.1.5（2026-11-10）

- ⚡[Improved]-The title-bar update pill downgrades to a ghost style (accent soft background, outline and dot) and no longer grabs primary-action focus with a solid background; the download progress state keeps a solid background with its readout.
- ⚡[Improved]-Entering reading mode auto-collapses the file navigation, and returning to editing or mind map restores it; reading is more focused and manual expansion is unaffected.
- ✨[New]-The mind map zoom dock gains a "Back to Center" button: it brings the root node back near the viewport center at the current zoom, so you no longer get lost after panning.
- ⚡[Improved]-Preferences "save after typing stops" disables in sync with the "auto save" switch, and encoding and line endings present under the "new document defaults" group.
- ✨[New]-Format shortcuts completed: Ctrl+K link, Ctrl+Shift+` inline code, Ctrl+Shift+5 strikethrough, Ctrl+Shift+H highlight, Ctrl+Shift+plus/minus for super/subscript.
- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.5.8: fixes an out-of-bounds container crash in the outline panel under rapid multi-window rebuilds; dark-mode quote block background darkens one step with clearer boundaries.
- 🐛[Fixed]-Rename and Save As unify on custom dialogs: rename joins the file menu and context menu, Save As drops the system input box; keyboard focus rings unify globally.

## V1.21.1.4（2026-11-09）

- ⚡[Improved]-The outline sidebar adopts the shared library MarkdownOutlinePanel, sharing one implementation with Vox; expand persistence and navigation behavior are unchanged and historical collapse settings keep working.
- 🐛[Fixed]-Recent-files hover tips show the full path: the tip width writes a local value that overrides the theme default, and overlong paths wrap automatically instead of being hard-clipped.
- ⚡[Improved]-Upgrade to CodeWF.Avalonia 12.1.5.6: the outline panel, section numbering and text-level extraction (including degenerate scanning) sink into the shared library; long-text tips, mind map fitting and the default teal palette are unified in sync.

## V1.21.1.3（2026-11-08）

- 🐛[Fixed]-Upgrade to CodeWF.Avalonia 12.1.5.4, fixing instant editing Ctrl+Enter being pre-empted by the text box's default line break, which broke paragraphs and inline styles.
- 🐛[Fixed]-Local images in tables in reading and instant editing regain normal measurement and display, with a regression added for a real article carrying two images.
- ⚡[Improved]-Title bar appearance and language icons shrink 2px while keeping the original click areas.

## V1.21.1.2（2026-11-08）

- 🐛[Fixed]-Regular title menus, cascading menus and body menus drop fixed widths and measure naturally by content while keeping screen-boundary constraints; multi-language titles stay on a single line.
- 🐛[Fixed]-Outline selection state separates from explicit navigation, fixing clicks on already-selected chapters doing nothing and off-screen heading positioning; same-named headings are distinguished by source line and support repeat activation with Enter / Space.
- ⚡[Improved]-Reading viewport changes sync the current-chapter highlight without triggering jumps in reverse or stealing body focus; the list does not move by itself while the user operates the outline.
- ⚡[Improved]-README, quick start and the full set of real-control screenshots update, adding four-view, outline reading-follow and appearance-switch GIFs, with offline docs GIF packaging completed.
- ✅[Verification]-Added coverage for menu layout, real outline clicks, repeated navigation, reading follow and NativeAOT window regressions, keeping nullable types and C# preview feature support.

## V1.21.1.1（2026-11-08）

- ⚡[Improved]-Upgrades to the in-house library and public NuGet dependencies, including SkiaSharp, HarfBuzzSharp and PdfPig preview versions.
- 🐛[Fixed]-Multi-root workspace verification fixtures completed, correcting nullable boundaries in editor templates, monitor info and optional typography keys.
- 🐛[Fixed]-Blog YAML headers display as a metadata card in reading and instant views with categories, tags, dates and the original separator intact; fixes a brush conversion exception in popover status color resources.
- 🐛[Fixed]-On first run with no draft directory yet, cleaning nonexistent drafts no longer falsely reports save failure; the native UI gate also checks for operation error prompts.
- ✅[Verification]-Nullable warnings become compile errors while keeping C# preview feature support; adds real NativeAOT window, document and four-language light/dark layout verification, with verification configuration isolated.

## V1.21.0.0（2026-11-05）

- ✨[New]-Title bar "Update" pill: a new version lives on the title bar once discovered, morphing by state into download progress and restart reminders, following palette switches in real time.
- ✨[New]-Changelog bubble: version, date, a [System Requirements] quote block and entries grouped by New/Improved/Fixed/Removed at a glance, with direct access to the full changelog or updating immediately.
- ✨[New]-The update window supports minimizing: downloads continue in the background, progress moves to the title-bar pill, and completion reminds you to restart and install.

## V1.20.2.0（2026-11-03）

- ⚡[Improved]-UI density drives the operating space of the sidebar, navigation, toolbar, find bar, menus, popovers, preferences and mind map tools; the normal tier keeps the prototype baseline, and independent font sizes for body, source and file lists stay effective.
- ⚡[Improved]-Density switching uses Avalonia's native bulk resource updates, notifying dynamic bindings once to avoid repeated refreshes from per-item resource writes.
- ⚡[Improved]-Light/dark modes use theme dictionaries and dynamic resource bindings, stopping repeated re-application of body typography; the nine palette cards and thirteen typography cards reuse content and update colors on switch.
- 🐛[Fixed]-Menus and popovers use the latest density when reopened; title menus keep their independent padding, and header blend color and accent shadow follow the palette automatically.
- 🐛[Fixed]-While downloading updates the progress bar overlapped branding and status text; check-update and download popovers unify branding and clamp dialog boundaries.
- ✅[Verification]-Added regression coverage for density linkage, single resource notification, zero theme resource rewrite, preview card reuse and palette/typography combinations, wired into GitHub Actions.

## V1.20.1.1（2026-11-03）

- ⚡[Improved]-The in-house library uniformly uses the stable CodeWF.Avalonia 12.2.48.1 NuGet package, removing candidate source pinning; shared library tests unify on xunit.v3.
- ⚡[Improved]-The PDF import dependency upgrades to PdfPig 0.1.17-alpha-202611030024-c46d2.
- ⚡[Improved]-Main branch releases build on .NET 11 RC and Avalonia 12.1.5 with centralized framework and dependency version management. (The win7-archive branch was deleted when mainline Win7 compatibility landed on 2026-11-21.)

## V1.20.1.0（2026-11-02）

- 🐛[Fixed]-Normal window size and maximized state are saved separately, fixing the issue where the window kept maximized dimensions after dragging the title bar following launch; mistakenly saved screen-size records from older versions are handled, and minimize/full-screen close no longer overwrite the normal size.
- 🐛[Fixed]-The 1px separator below the title bar is restored with the prototype's full border color, improving clarity in both light and dark palettes.

## V1.20.0.0（2026-11-02）

- ✨[New]-Sample documents are reorganized around C#, .NET and Avalonia, adding .NET history and the C#/.NET version relationship, covering Markdown elements and 24 Mermaid chart types (including Venn and TreeView).
- ⚡[Improved]-Source and instant editing share the library's selection floating bar and style panel, calibrating float position, text baseline and icons while preserving selection, focus and undo semantics.
- 🐛[Fixed]-Mixed font sizes clipping smaller text on the same line at the insertion cursor and during text selection, and unreadable foreground after selecting colored text.
- 🐛[Fixed]-In reading and instant editing a single click on a Mermaid chart edits the standalone source card above it; clicking the body auto-commits and collapses, consecutive chart switches keep modifications, and the reading position no longer jumps back to the top; the extra edit entry and operation hints are removed.
- ⚡[Improved]-Single-reading body max width extends to half the current monitor's width, computed with DPI and content zoom, shrinking automatically in narrow windows; combined layouts keep the original reading column specs.
- 🐛[Fixed]-Draft recovery distinguishes abnormal exit from normal close: drafts from this session are cleaned after a normal save or discard, and cancelling close keeps editing; drafts from abnormal exits can still be previewed and recovered.
- 🐛[Fixed]-Markdown type icons in the file list and tree view are restored, synced with the browser prototype.
- ⚡[Improved]-Calibrated sidebar collapsed state, title-bar unsaved marker, typography check, sliders, preferences popover shadow and instant table corner radius, with added context-menu mouse, wheel and keyboard regressions.
- ⚡[Improved]-All six in-house library dependencies upgrade to the stable CodeWF.Avalonia 12.2.48 NuGet package, removing candidate source pinning so official builds restore directly from public sources.

## V1.19.0.0（2026-11-02）

- ✨[New]-Tables and images adopt the in-house library's public models: table tools consume MarkdownTableData/MarkdownTableBlock directly and images follow the library's adaptive sizing strategy, retiring the temporary LayoutUpdated control-tree scanning; table previews adapt to the window and old toolbar residue is cleaned.
- ✨[New]-The instant editing menu is rebuilt on AXAML + ViewModel: library Semi standard menu item templates are reused, commands come from MarkdownElementMenuViewModel, and the context source line is supplied by library binding; source copy becomes a declarative command and duplicate shortcut handling is removed.
- ✨[New]-The selection floating bar follows text endpoints: cross-paragraph selection endpoints are precise, with regression coverage for reverse selection, scrolling and layout switching.
- ✨[New]-Seven sample documents rewritten: technical articles themed on C# and Avalonia with SVG illustrations, content drawn from official Microsoft documentation and the Avalonia website.
- ⚡[Improved]-Outline overlay layout lands per the prototype: 344px outline in an 800px window with 8px on all sides, and sidebar icons unify canvas and selected foreground.
- ⚡[Improved]-Appearance and typography fully aligned with measured prototype values: palette card symbols and hover foreground, font references and decorations across the thirteen typography previews, workbench typography cards, and code block corner radius and padding calibrated item by item.
- ⚡[Improved]-Preferences polish: solid slider knobs and tracks, window/motion category copy, in-window dialogs losing duplicated outer frames and outer shadows, and sub-pixel sampling fixes for focus rings.
- ⚡[Improved]-Menu keyboard semantics and visuals refined: context-menu sub-pixel overflow fixed, title-menu per-item rounding accumulation eliminated, format overflow menu text layout, plus menu keyboard navigation and input order regressions.
- ⚡[Improved]-Long-document full scrolling and eight-layout switching performance measurements join the regression suite (recorded measurements, not compliance claims).
- 🐛[Fixed]-Out-of-bounds block operations at the end of source view documents, with paragraph and table regressions covering LF/CRLF × with/without trailing newline.
- 🐛[Fixed]-Mind map preview ignored light/dark theme branch color tables; chart source expansion and post-virtualization click positioning fixed.
- 🐛[Fixed]-Navigation text regains natural line height and short Japanese labels no longer wrap.
- 🐛[Fixed]-The NuGet local source moves out of the repository, curing CI restore NU1301 (the true cause of the update pipeline staying red for days).
- ⚡[Improved]-Dependencies upgrade to in-house library 12.2.46 and Toolkit 1.1.2 stable packages (34 library revisions enter with the release, including the table tools model, instant menu preemption fix, source line number baseline alignment and six mind map appearances).

## V1.18.1.0（2026-10-30）

- 🐛[Fixed]-The status bar zoom dock moves to compiled bindings, eliminating 8 AOT trimming warnings (win-x64 had been blocked by the zero-regression gate).
- ⚡[Improved]-Panel spacing aligns with the prototype's flush tiling: the 4px gap retires in favor of a 1px hairline seam, with square panel corners and no outlined shadow.
- ⚡[Improved]-Chrome colors repositioned: title bar/left column/sidebar/outline/pane headers use Surface tokens tiered apart from the paper, with the notification bar base and zoom dock in sync.
- 🐛[Fixed]-The prototype three-view gains the vertical divider direction so rendering matches tree semantics (confirmed: the implemented two-row structure is authoritative).

## V1.18.0.0（2026-10-30）

- ✨[New]-Tab row moves to the top bar: three-view tabs (icon + text, active item in body color with a 2px bottom dash) and the edit-mode dropdown on the right land on a row below the title bar per the prototype.
- ✨[New]-File list five-key sort menu: mutually exclusive single choice with accent soft background on the selected item, popover specs aligned with the prototype's .files-sort-menu.
- ⚡[Improved]-Tooltip colors invert purely per the prototype: dark tooltips use ink background with paper text, flipping with theme and palette, fixing unreadable black-on-dark text.
- ⚡[Improved]-Reading/mind map zoom docks fold into the status bar zoom slot (prototype .statusbar-zoom); the in-pane floating docks retire, and the restore buttons reset body zoom and fit-to-canvas respectively.
- ⚡[Improved]-The appearance menu's palette check moves to the card's bottom-right corner, matching the prototype's ::after position.
- 🐛[Fixed]-Combined layout preview margins tier per the prototype (single pane 30/52/88, combined 24/32/56) instead of sharing one value.

## V1.17.0.0（2026-10-30）

- ✨[New]-Source view current-line duo: a color bar underlay and a bolded accent line-number column, with line height and numbers scaling with the writing size tier (13/15/17 × 1.75).
- ✨[New]-Source view syntax symbols tone down: hashes, fences, emphasis delimiters, link brackets, and list/table marks unify to gray tones while headings/quotes/code/links keep semantic colors — "symbols recede, content comes forward" (in-house library 12.2.31).
- ✨[New]-Typewriter mode cursor-line following: when enabled the cursor line stays vertically centered in the viewport, with scrolling past the document end (in-house library 12.2.31).
- ✨[New]-Mind map canvas drag cursors become hand/grabbing, matching the prototype in idle and dragging states (in-house library 12.2.31).
- ✨[New]-A window-level navigation bar (Files/Outline/Search/Settings) replaces block-corner collapse buttons; the rename dialog adopts the unified focus recipe and gains a path block face.
- ✨[New]-The find bar gains regex, match case, whole word toggles and a "Previous" button; the file list becomes Typora-style single-line rows with five-key sorting.
- ⚡[Improved]-UI skeleton refined for a round: title bar dedupe entries become pure icons, the sidebar gains panel headers with a unified two-column spec, the status bar becomes a 28px full-width placeholder row, pane headers a 36px tab row, and global scrollbars 9px with transparent track and 5px inset thumb.
- ⚡[Improved]-Interactive states completed: input family gains tiered focus rings per the prototype, keyboard focus a 2px accent outer ring, primary buttons a halo with icon hover/pressed states, and menus keyboard navigation semantics.
- ⚡[Improved]-Reading and editing padding aligns edge-by-edge with measured prototype values, and dark-theme selected text becomes readable again (selection background derives from the nine palettes).
- ⚡[Improved]-Notification bar danger state: the four kinds — save error/export error/draft error/read error — switch to danger coloring and upgrade to screen-reader alerts, while draft recovery and external versions stay neutral.
- ⚡[Improved]-The file empty state becomes horizontally arranged accent dots and load-failure retry an accent text button; the mind map tool row takes over narrow windows with single-line horizontal scrolling.
- 🐛[Fixed]-Deleted typography keys no longer crash startup; it falls back to the minimal typography.
- 🐛[Fixed]-Viewport avoidance and exact restoration when the mind map style popover covers the canvas, a startup crash from empty step labels, and a bottom-pinned button with independent scrolling for the changelog area.
- 🐛[Fixed]-Misalignment where line heights failed to follow the source editor font size after typography tier changes; dragging the long-code horizontal scrollbar no longer modifies the document by accident.
- ⚡[Improved]-Dependency upgrade to CodeWF.Avalonia 12.2.31: long-code block typesetting, selection value coordinates, block state storage, heading HeadingLevel accessibility, ToolTipHelper, and code block toolbar plus localization refresh fixes.

## V1.16.0.0（2026-10-29）

- ✨[New]-Body typography and mind map style popovers become "select and collapse": after applying they auto-collapse shortly to free the canvas for reviewing, the mind map trigger button echoes the current "structure · style" combination, and you don't need to reopen the popover afterwards.
- ✨[New]-The find bar gains regex, match case and whole word toggles, landing in prototype and implementation together.
- ✨[New]-Colorful mind map branch colors adopt the chart series eight-color board: light and dark sets share origin and family with Mermaid charts, fixing the colorful tier's overall blandness.
- ⚡[Improved]-Professional typography baseline: half-pixel font sizes zeroed out, weights consolidated to 400/600/700, and control heights snapped to the 4pt grid unified with the field tier (in sync with in-house library 12.2.26).
- ⚡[Improved]-Shape language discipline: all hand-written pill corner radii join the pill token and scale with "UI corner radius"; icons unify on 1.7 stroke width with smaller icons lightly scaled.
- ⚡[Improved]-Scrim derived ladder: dialog and tour scrim background intensity follows the theme, deeper and heavier in dark mode, fixing the single-value scrim being too light in dark theme.
- ⚡[Improved]-The default palette changes from indigo to teal, in the same family as the brand's green; users who chose other palettes are unaffected.
- 🐛[Fixed]-Seven preference appearance points aligned with the prototype: the asset folder input returns to square corners, "listen on 127.0.0.1 only" aligns left, MCP controls and the client button de-pill, dropdown arrows shrink to 12×12 and vertically center with text, appearance form row heights tighten, and mind map toolbar text loses its bold.
- 🐛[Fixed]-When the mind map style popover covers the canvas the viewport auto-avoids and restores exactly on close, so after choosing a structure the preview is no longer blocked by the popover.

## V1.15.1.0（2026-10-28）

- ✨[New]-The file tree roots at the workspace and gains file type icons; directories switch to on-demand loading with a new directory service layer and cache monitoring, so expanding large directories no longer lays out the whole tree at once.
- ✨[New]-The element menu completes the prototype's "Text Format" and "Insert" submenus, making the five inline actions reachable for the first time.
- ✨[New]-The find bar gains a "Previous" button, with action and toggle metrics tiered per the prototype.
- ✨[New]-The mind map style popover shows structure and style rows on screen together, style cards gain descriptions, and picking a structure lights up the next row.
- ✨[New]-The MCP operation audit table switches to CodeWF.Avalonia.DataGrid, with geometry pressed back to the prototype.
- ✨[New]-The check-for-update dialog's changelog becomes typed per the prototype: section headers gain four semantic pills, the brand logo goes on, the copy becomes "A new version is here + current version", and the log moves above the buttons and stays expanded.
- ⚡[Improved]-Reading zoom becomes whole-layout zoom, and the maximum tier no longer truncates paragraphs and charts.
- ⚡[Improved]-Toasts land at the window bottom per the prototype, wrapping long text and centering it.
- ⚡[Improved]-Entering three-view in narrow windows auto-collapses file navigation with a hint on how to reopen it.
- ⚡[Improved]-The custom theme editor popover gains H2 decoration tiers, with four tiers landing in render resources per the prototype.
- ⚡[Improved]-Dependency upgrade to CodeWF.Avalonia 12.2.24: Markdown, Lite and Lang upgrade in sync, with code highlighting pre-warmed at startup.
- 🐛[Fixed]-Exiting presentation no longer uses presentation-geometry sampling to cover the whole-document anchor; long documents return precisely to the chapter you were reading before the exit.
- 🐛[Fixed]-Chart data and fill palettes both take the prototype's series tokens; the palette generator canvas trio reads desaturated-temperature derived values, so dark canvases no longer lean blue or brown overall.
- 🐛[Fixed]-Export typography table lookups go through the Resolver, with size tiers judged by the three-tier semantics.
- 🐛[Fixed]-Custom palette and typography popover copy is closed out in four languages, fixing HEX write-back and validation.

## V1.13.0（2026-10-27）

- ✨[New]-With auto save on, the disk is the single source of truth: external modifications to the current file load in silently and automatically, pre-load content stays recoverable via undo, and blocking prompts like "External version detected · compare first" no longer appear; if keystrokes not yet flushed exist inside the stop-typing debounce window it also loads silently, with a toast noting that unsaved edits were discarded with the load.
- ✨[New]-The preferences appearance section gains "UI motion" and "UI corner radius" three-tier segmented controls, taking effect immediately on switch.
- ⚡[Improved]-Dependency upgrade to CodeWF.Avalonia 12.2.18: streaming new blocks fade in, snapshot-diff incremental refresh, and the AOT trimming warning gate converges in full.
- ⚡[Improved]-All segmented controls fold into the library's shared SegmentedPanel: track, indicator block, popover raised background and typography popover metrics align item by item with the prototype.
- 🐛[Fixed]-The reading typography popover collapses on a second click; the mind map style popover structure and colors align with the prototype; the presentation bottom progress bar renders in the true accent color.
- 🐛[Fixed]-The installer maintenance page no longer lists the install location repeatedly or leaves empty info cards when expanded, the embedded changelog syncs verbatim with the docs, and installer script line endings normalize.

## V1.12.0（2026-10-27）

- ✨[New]-Reading and mind map views gain a floating zoom dock: it shares the presentation mode's pure drag-bar control, dropping A−/A+ and the standing percentage — the percentage floats above the thumb as a bubble only while dragging, and zoom changed by wheel or pan writes back to the drag bar.
- ✨[New]-Bottom floating pieces share an axis: the left/right collapse buttons, the centered "Reading / Mind map" capsule and the bottom-right zoom dock's center lines are strictly collinear, independent of window density; presentation mode stays in sync.
- ✨[New]-Zoom persists across sessions: content zoom (50–200%), mind map scale (1–200%) and presentation scale (100–250%) each write their own key — changing one leaves the others alone, and a fresh instance re-reads them from disk to verify.
- ✨[New]-Presentation `+ / -` adjusts the scale step by step and the restore button returns to the size at entry; the presentation title bar shows only the file name, matching the prototype.
- ⚡[Improved]-Presentation view terminology unifies to "Reading / Mind map" across four languages; presentation chrome (title bar height, segmented capsule, outline collapse handle) aligns item by item with the prototype, re-verified pixel-by-pixel across ten scenes.
- ⚡[Improved]-Dependency upgrade to CodeWF.Avalonia 12.2.13: reading anchor Save/Restore positions by block index and in-block ratio, and the mind map zoom range is now owned by the host's MinZoom/MaxZoom.
- 🐛[Fixed]-After exiting presentation, long documents' reading position landed on an offset chapter: the block index is re-verified after layout settles once the anchor drops, repositioning if the offset has not converged, while off-screen blocks of long documents stay virtualized.

## V1.11.0（2026-10-25）

- ✨[New]-Releases add portable archives for each platform: zip for Windows and macOS, tar.gz for Linux, produced from the same artifacts as the corresponding installers with their own SHA-256 checksum files — users who prefer not to install can extract and run; Release assets therefore grow from five packages with five checksums to ten packages with ten checksums.
- ✨[New]-The installer maintenance page is rearranged per the prototype: the installed row reports only the local version and install date, the second row becomes the factual statement "Installer <version>" with the release date on the right and an emphasized "View changelog" entry — clicking widens the window and the right column unfolds the changelog shipped with the package, expanded to the latest section by default with earlier versions collapsible; "Open" is removed entirely, and the single action button in the bottom-right follows the radio in the install details to switch among "Upgrade / Repair / Uninstall" (uninstall demoted to a text button), with the page's accent color following the chosen operation.
- 🐛[Fixed]-The maintenance page's changelog column mangled Chinese entries — Inno's Pos counts non-ASCII characters as two units while substring takes them as one, so the date brackets and the hyphen after the tag landed off position; it now locates character by character and the split between the release date and the "[New]" marker plus body is clean again.
- 🐛[Fixed]-Launching the program directly no longer auto-loads the six sample documents shipped with the package — a parameter-less launch leaves a single blank document and the file list is up to what the user opens; sample documents remain available from "File → Sample Documents", and the workspace-restore switch behaves as before.

## V1.10.0（2026-10-25）

- ✨[New]-The window becomes a block layout: white title bar and a gray canvas for the body, with the file panel, editing view and outline each a rounded outlined block — 10px margins at the edges and 4px between blocks, making hierarchy obvious at a glance.
- ✨[New]-The bottom status bar retires into a rounded capsule floating below the body: the middle is a segmented direct picker for "Source / Reading / Mind map / Instant" with the word count at the right end; the layout gallery opens right above the capsule.
- ✨[New]-File and outline collapse buttons move to block corners (inside the block's lower corner when expanded, against the window edge when collapsed), tracking window width in real time.
- ✨[New]-View splits are draggable: between source/preview/mind map and for vertical splits, with ratios remembered per layout; the keyboard nudges 5% with arrow keys and hits boundaries with Home/End.
- ✨[New]-The "Tools" menu merges into "File": preferences, word count, platform copy and MCP expand directly in the file menu, cutting top-level menus from seven to six; the view menu drops switches duplicated by the bottom capsule.
- ✨[New]-The body typography popover becomes a 4×3 card grid with previews stripped of extra marks; description and quote each occupy fixed rows, so "New Typography" is visible without scrolling at all three UI densities.
- ✨[New]-The find bar becomes its own block, matching the view block's width; the file list's sort, refresh and collapse quick buttons move directly below the search box.
- ✨[New]-Dual entries for the element menu and a table structure engine: 20 table structure operations, paragraph conversion, block insert/delete, task checkbox toggling and paste as plain text, with the cursor returning to the original cell afterwards.
- ⚡[Improved]-Title bar window controls switch to bundled Lucide vector icons, and the outline collapse button gains hover feedback and an accessibility name.
- ⚡[Improved]-Dependency upgrade to CodeWF.Avalonia 12.2.9: typography catalog proportional scaling, mind map cards prototyped, and a window-level popover slot; Mermaid chart colors and density linkage align with the prototype.
- ⚡[Improved]-Three UI density tiers (Compact / Normal / Relaxed) enter preferences and the appearance menu; palette cards gain an outward accent ring, popup arrows unify, and tooltip text vertically centers.
- ⚡[Improved]-The right auxiliary panel consolidates into a single outline panel; article info moves to the properties dialog, and section detail hover returns to the mind map's top-right.
- ⚡[Improved]-The reading pane caption rearranges per the prototype (caption left, typography entry centered, pin button right), with table tools and preview rhythm aligned to measured prototype sizes.
- ⚡[Improved]-The typography gallery is rewritten: each card previews independently and arrow keys browse, and selecting no longer closes the panel; the mind map style popover becomes a 3-column grid.
- ⚡[Improved]-The unsaved-changes prompts for exiting and switching documents are redrawn like the system save dialog (Save + Discard / Cancel), other popover widths consolidate into 480 and 620 tiers, and popover backgrounds unify to white.
- ⚡[Improved]-Preferences divide into six categories per the prototype: a leaner editor page, asset folder and foreground color swatch selector, export page with margin dragging, MCP client and audit as segmented tabs with Test Connection and the stdio bridge added, and the audit as a three-column newest-first table.
- 🐛[Fixed]-After exiting presentation the reading view kept only the current chapter's body — now the exit moment unconditionally falls back to the full document and any later reveal renders the whole document.
- 🐛[Fixed]-The Native AOT build crashed at startup on libSkiaSharp — the mind map dot matrix switches to bitmap patches.
- 🐛[Fixed]-The find/replace bar's right side was clipped; the count badge, Aa, whole word and close button are fully visible again, and the mind map style popover opens again.
- 🐛[Fixed]-The changelog and thanks windows crashed cross-thread during single-instance forwarding.
- 🐛[Fixed]-Body scroll position not resetting after switching documents, and UI density and typography changes taking effect only at startup, among other issues.

## V1.9.0（2026-10-22）

- ✨[New]-The status bar's center gains a three-segment direct picker for "Source / Reading / Mind map", with "More" opening the full layout gallery.
- ✨[New]-The source, reading and mind map toolbars can be "pinned": pinned by default and resident, unpinning makes them float and auto-hide, and the state is remembered; during the guided tour they stay pinned automatically throughout.
- ✨[New]-Presentation font size becomes A− / drag bar / A+ with a percentage readout, scaling the body 1.0–2.5 in real time.
- ✨[New]-Guided tour: act 3 really expands the "Appearance" panel to hint at density and palette; act 4 waits until charts actually render before continuing; act 5 switches to light hints; tour cards gain dot progress with Back/Continue/Next.
- ✨[New]-Document watermark supports font size, foreground color, weight and a live sample, consistent across reading / instant / presentation / export.
- ✨[New]-UI palettes support adding / editing / deleting user palettes (4 colors per light-dark pair, the rest of the semantic keys derived automatically).
- ✨[New]-Mind map supports six layouts (one-sided tree / two-sided balanced / radial center / downward tree / directory tree / fishbone) and six styles (clean / colorful / wireframe / capsule / vein / monochrome), persisted with settings.
- ✨[New]-Reading view tables show "Copy Markdown / Download CSV / Preview Table" on hover; charts support double-click to enter source editing with live preview, and saving is undoable.
- ✨[New]-The typography gallery supports adding / deleting custom typography (derived from Minimal, used by rendering and export).
- ✨[New]-The file menu supports importing from HTML / Word / PDF as unsaved documents and gains a "Save All" entry.
- ✨[New]-Single-instance running: opening a file again routes to the existing window instead of starting another process; document saves take a per-path write lock.
- 🔨[Improved]-Preferences drop the "Settings saved / Done" footer — changes apply immediately; the appearance page concentrates motion and watermark parameters.
- 🔨[Improved]-The status bar word count entry opens an article statistics popover; reading and instant tables fill the body width.

## V1.8.0（2026-10-22）

- ✨[New]-The title bar gains an "Appearance" menu: light, dark and follow-system brightness tiers plus curated palettes swap on click, and the choice is remembered.
- ⚡[Improved]-UI palettes join the shared palette registry, sharing the same brand palette as the CodeWF component library for more stable text contrast in light/dark modes.
## V1.7.3（2026-10-21）

- ✨[New]-Open the writing, image-text, formula and chart samples bundled with the program from "File / Sample Documents" — readable and practicable offline. (v1.7.2)
- ✨[New]-A standalone Windows installer build script is provided, making it easy to build your own installer after code changes. (v1.7.1)
- ⚡[Improved]-The installer progress bar advances smoothly with less flashing white and stuttering; with system animations off it shows actual progress directly. (v1.7.2)
- ⚡[Improved]-The changelog is reorganized, grouped by date with changes explained in plainer words. (v1.7.2)
- ⚡[Improved]-The website entry unifies on vex.codewf.com, reachable from the help menu, about window and installer pages. (v1.7.2)
- ⚡[Improved]-Changelog and acknowledgements open in separate windows, editable like normal documents without interrupting your writing. (v1.7.2)
- ⚡[Improved]-Switching documents with many charts is faster, showing the chart being read first; charts scale fully to page width with no internal scrollbars anymore. (v1.7.2)
- ⚡[Improved]-Charts use light purple nodes and soft multi-color palettes, making pie, timeline and sankey diagrams easier to tell apart and legible in dark mode. (v1.7.2)
- ⚡[Improved]-Layout adjustments for the top menu, appearance and language selection, typography and view panels, plus the preferences, about and update windows. (v1.7.1)
- ⚡[Improved]-Menus and popups appear more naturally, and with animations off they respond to actions immediately. (v1.7.1)
- ⚡[Improved]-The file area, document structure and auxiliary panels are unified, with 16 palettes and 27 body typographies. (v1.7.0)
- ⚡[Improved]-Collapse states of folders and document structure, panel widths, sorting and tabs are remembered, restoring the original expansion after a search. (v1.7.0)
- ⚡[Improved]-On failed save, export or draft recovery the prompt stays for retry; external modifications and exiting protect unsaved content more clearly. (v1.7.0)
- ⚡[Improved]-The green brand icon and installer UI unify across platforms, with packages for Windows, Linux and macOS. (v1.7.0)
- 🐛[Fixed]-Text and numbers on both sides of sankey diagrams display completely, and longer labels no longer get clipped at the edges.
- 🐛[Fixed]-The installer correctly shows the version already installed on the machine instead of presenting it as the installer's new version. (v1.7.2)
- 🐛[Fixed]-The installer window's top-right border is completed and the jagged edges on rounded buttons like "Open" are smoothed. (v1.7.2)
- 🐛[Fixed]-Switching chapters back and forth during a presentation updates content promptly, and exiting returns long documents exactly to the original reading position. (v1.7.2)
- 🐛[Fixed]-Fixed the exception when switching languages and the reading position drift in long documents after exiting presentation. (v1.7.0)

## V1.6.5（2026-10-20）

- ✨[New]-Seven groups of desktop menus completed, plus footnote, super/subscript, highlight and various chart templates.
- ✨[New]-Preferences centrally manage workspace restore, auto save, drafts, fonts, images, watermark and export options.
- ⚡[Improved]-Auto save keeps the file's original encoding and checks for external modifications; same-named images with different content are saved separately.
- ⚡[Improved]-PDF export supports choosing paper, margins and a text watermark, with the file locatable after export.
- ⚡[Improved]-MCP settings divide into three tabs — service, client configuration and operation audit — for clearer connection info.
- ⚡[Improved]-The Windows installer window stays minimal by default, with install options and existing install details expandable as needed.
- 🐛[Fixed]-Fixed some encoding and line-ending options becoming empty after saving preferences.

## V1.6.4（2026-10-19）

- ✨[New]-File navigation and document structure sit on the left and right respectively, remembering the structure's visibility and layout.
- ⚡[Improved]-File sorting, collapsing and folder context-menu actions are completed, improving document display and workspace experience.

## V1.6.3（2026-10-17）

- ✨[New]-Body and mind map support presentation, entered with F6; exiting restores the original layout and reading position. (v1.6.0)
- ⚡[Improved]-Windows installs to the current user directory by default; upgrades keep settings, and migration cancel or failure stops the installation to avoid duplicate installs.
- ⚡[Improved]-Images in reading, instant editing and presentation scale with body width, tables distribute column widths automatically, and both light and dark modes read more easily.
- ⚡[Improved]-The help menu and about window share the check-for-updates entry; reopening after closing can resume download or install. (v1.6.1)
- ⚡[Improved]-Web tables read directly, preserving in-cell line breaks, lists and text formatting. (v1.6.0)
- ⚡[Improved]-Chinese fonts, heading line spacing, body whitespace and toolbar icons unify, with editing actions hidden in pure reading. (v1.6.0)
- 🐛[Fixed]-Improved the installer window's border, shadow and button appearance on light desktops. (v1.6.2)
- 🐛[Fixed]-Fixed some Windows installers failing to open. (v1.6.1)
- 🐛[Fixed]-When an update install fails, times out or is cancelled, the running Vex is kept with retry and install-file inspection available. (v1.6.1)
- 🐛[Fixed]-Fixed long documents jumping to another chapter after exiting presentation, and targets not entering the visible area after clicking document structure. (v1.6.0)
- 🐛[Fixed]-Improved cross-paragraph selection, copy and replace in instant editing, plus stutter when dragging the changelog scrollbar. (v1.6.0)
- ❌[Removed]-The portable ZIP is removed from release downloads, unifying on per-platform installers. (v1.6.0)

## V1.5.9（2026-10-16）

- ⚡[Improved]-The insert menu lists common commands directly, so smaller screens can see the full menu.
- ⚡[Improved]-Instant editing shows source only in the paragraph being edited while others keep their typography, reducing duplicated content.
- ⚡[Improved]-The widescreen body area expands, body/code/status bar font sizes adjust, and the file list tightens up.
- ⚡[Improved]-The installer lets you choose whether to add Vex to Markdown open-with; later launches never re-register on their own. (v1.5.8)
- ⚡[Improved]-Settings for view, mind map, auto pairing, motion, focus and typewriter modes are remembered; switching documents loads less redundantly. (v1.5.8)
- 🐛[Fixed]-Fixed blank areas and misplaced body after dragging the sidebar divider, plus MCP settings refusing to close.
- 🐛[Fixed]-Fixed code text being unclear on light backgrounds.
- 🐛[Fixed]-Fixed file path recognition errors on some systems and text becoming unclear after button hover. (v1.5.8)
- 🐛[Fixed]-After switching languages, the editor context menu and built-in windows update promptly too. (v1.5.6)
- ❌[Removed]-The then-duplicated source side-by-side preview entry is removed; source and reading each provide an independent view.

## V1.5.5（2026-10-15）

- ✨[New]-The mind map supports full text, collapse, zoom and locate, with adjustable paragraph summary length.
- ✨[New]-An interactive guided tour is provided, restoring the original document and settings after the walkthrough.
- ⚡[Improved]-The workspace organizes into editing, reading and mind map, with the editing area choosing instant editing or source.
- ⚡[Improved]-The title bar centralizes palette, light/dark mode and language selection, remembering each separately.
- ⚡[Improved]-Tables distribute column widths by content, trimming excess space on the right; instant editing supports cross-paragraph undo and redo.
- 🐛[Fixed]-Improved loading of languages and built-in help documents on macOS.

## V1.5.4（2026-10-14）

- ✨[New]-After a new version is found the installer downloads directly, with cancel, retry and download integrity checks.
- ⚡[Improved]-Simplified Chinese, Traditional Chinese, English and Japanese switch directly, with UI mode and palette saved separately.
- ⚡[Improved]-Tables distribute column widths by content, displaying properly in narrow windows and with long words.
- ⚡[Improved]-The installer offers a Markdown file icon and open-with candidates while keeping the user's existing default app.
- 🐛[Fixed]-Fixed excess space at the top of the main window, and about and unsaved prompts failing to open properly.

## V1.5.3（2026-10-08）

- ⚡[Improved]-The file tree becomes compact single-line rows with unified level indentation and icon-text alignment; long file names truncate, with full info available on hover.
- ⚡[Improved]-Spacing and colors adjusted for the title bar, sidebar tabs, file rows and status bar. (v1.5.2)
- 🐛[Fixed]-Fixed display anomalies that could occur when switching documents consecutively.
- 🐛[Fixed]-Fixed the sidebar showing without width, abnormal file row colors, and unmodified documents being misjudged as modified. (v1.5.2)

## V1.5.1（2026-10-07）

- ✨[New]-Typing paired symbols, quick document opening, image drag-in, copy as plain text, and clicking task checkboxes to change completion state. (v1.5.0)
- ✨[New]-Focus mode hides distracting areas, and typewriter mode keeps the current input line mid-view. (v1.5.0)
- ⚡[Improved]-Find, file rename, document properties and similar operations complete in in-app dialogs, reducing standalone windows. (v1.5.0)
- ⚡[Improved]-Renaming auto-selects the file name, with Enter to confirm and Esc to cancel. (v1.5.0)
- ⚡[Improved]-Theme, menus, sidebar and status bar coordinate better, and motion can be turned off globally. (v1.5.0)
- 🐛[Fixed]-Fixed the previous version's installer failing to build properly.

## V1.4.0（2026-10-06）

- ✨[New]-The body can display Mermaid flowcharts, sequence diagrams and other charts.
- ⚡[Improved]-Unsaved confirmation, error prompts and file rename display in-app uniformly.
- ⚡[Improved]-Save, export, copy and rename completion give brief toasts that don't interrupt continued writing.
- 🐛[Fixed]-Improved the white flash at startup in dark mode and inconsistent colors across some themes.

## V1.3.4（2026-10-04）

- ✨[New]-Five installers are provided: Windows x64, Linux x64/ARM64 and macOS Intel/Apple Silicon.
- ✨[New]-The about window can check for new versions and open the download page. (v1.3.1)
- ⚡[Improved]-Startup and memory usage improved on each platform, with clear notices for not-yet-supported operations. (v1.3.3)
- ⚡[Improved]-Settings and app data save to each system's standard directories, migrating old data on first launch with backups kept. (v1.3.2)

## V1.3.0（2026-10-02）

- ✨[New]-MCP supports find/replace, undo/redo, listing files and creating documents, with AI operations still undoable in the app.
- ✨[New]-MCP can read documents within the authorized scope, with connection instructions for common AI clients.
- ✨[New]-MCP operation audit survives restarts, and the status bar shows live whether the service is running.
- ✨[New]-The MCP local service connects AI clients to read and edit authorized documents, confirming important operations first. (v1.2.0)
- ✨[New]-Whole folders can be opened, with automatic refresh for added, deleted and renamed files and last workspace restore. (v1.2.0)
- 🐛[Fixed]-Improved settings persistence after Windows install, preventing preferences like theme from being lost after restart.
- 🐛[Fixed]-Fixed some menus being unclickable in release builds, plus unclear image captions, outline badges and code text. (v1.2.0)
- 🐛[Fixed]-With multiple windows in use, saving one window's settings no longer overwrites changes another window just made. (v1.2.0)
- 🐛[Fixed]-MCP confirms unsaved content before opening another document, and the changelog failing to open is fixed. (v1.2.0)

## V1.1.2.3（2026-06-08）

- ⚡[Improved]-The Vex icon is simplified and enlarged, easier to recognize at small taskbar sizes.
- ⚡[Improved]-The built-in Chinese help and docs entries unify, reducing duplicated content. (v1.1.2.2)
- 🐛[Fixed]-Document changes in folders refresh promptly, and MCP settings and operation prompts follow the UI language switch. (v1.1.2.2)

## V1.1.2.1（2026-06-02）

- ✨[New]-The app icon updates, improving display in the taskbar and windows.
- ⚡[Improved]-Menus, tabs, scrollbars and tooltips adjust, coordinating better in light and dark modes.
- ⚡[Improved]-Recent files show the full path on hover, making same-named files easier to tell apart.
- ⚡[Improved]-The about and acknowledgements windows are more compact, with website and docs links opening directly.

## V1.1.2（2026-05-27）

- ✨[New]-Content pasted from web pages can preferentially convert to Markdown.
- ✨[New]-Word document export is supported, with the file location openable after export. (v1.1.1)
- ⚡[Improved]-PDF body text is selectable and copyable, and PDF and Word keep images for convenient offline reading.
- ⚡[Improved]-Copying to WeChat Official Account, Zhihu and Juejin keeps the current typography, images and table styles. (v1.1.1)
- 🐛[Fixed]-Fixed bold, italic and strikethrough rendering incorrectly on the same line, and Chinese bold failing.
- 🐛[Fixed]-Overly long find-bar input is capped to avoid breaking the layout, and raw HTML appearing on web paste is fixed. (v1.1.1)

## V0.1.0（2026-05-22）

- ✨[New]-Markdown editing, preview, file list and document outline are provided.
- ✨[New]-Creating, opening, saving, saving as, renaming and deleting documents are supported.
- ✨[New]-Find/replace, match case, whole word and regex matching are supported.
- ✨[New]-Automatic list continuation and indentation, plus task lists, code highlighting and local images, are supported.
- ✨[New]-HTML, print preview, PNG, PDF and Word export, plus copying to common writing platforms, are supported.
- ✨[New]-Palette, body typography, line numbers, status bar and always-on-top window options are provided.
- ✨[New]-Guided tour, quick start, acknowledgements, plus Simplified Chinese, Traditional Chinese, English and Japanese interfaces are provided.
- ⚡[Improved]-External modifications refresh automatically, protecting current edits first when unsaved content exists.
- ⚡[Improved]-Statistics, document structure scanning, find and preview responsiveness improved for long documents.
