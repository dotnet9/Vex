---
name: vex-automation
description: Drive Vex, a local-first Markdown workspace, from an agent. Covers the vex CLI (git, convert, export, wechat, new, open) and the built-in local MCP server for reading, editing and saving the document open in the Vex window. Use when an agent needs to automate document editing, Markdown conversion or Git operations through Vex.
---

# Vex automation

Vex (维刻) is a single-document Markdown workspace for Windows, Linux and macOS.
Two machine-facing surfaces exist: a CLI (`vex`) shipped in the `cli` directory of
the release package, and a built-in local MCP server inside the desktop app.
Full contracts: `docs/CLI.md` and `docs/MCP接口.md` in this repository.

## CLI

The main executable accepts the same commands; `vex new` and `vex open` forward to
a running Vex instance.

- `vex git [-C <repo>] status|log [-n N]|diff [path]|commit -m <msg> (--all|<paths>)|push [branch]|pull|branch|tag|push-tag`
- `vex convert <in.md|html> <out.html|docx|png|pdf|md> [--force]` — Markdown ⇄ HTML and Markdown → docx/png/pdf
- `vex export <in.md> [-f html|pdf|docx|png] [-o out] [--force]`
- `vex wechat <in.md> [-o out.html] [--target wechat|zhihu|juejin] [--theme <key>]`
- `vex new [file.md]` / `vex open <path>`

Machine-readable output: `VEX-OUTPUT <path>` for convert/new, `GIT-STATUS`,
`GIT-CHANGE`, `GIT-DIFF`, `GIT-COMMIT`, `GIT-EXEC` lines for git. Exit codes:
0 success, 1 failure (stderr prefixed `VEX-ERROR` / `GIT-ERROR`), 2 usage.
Existing outputs require `--force` (`VEX-EXISTS`). HTTPS push/pull uses the
`VEX_GIT_PAT` environment variable as the access token.

## MCP (document open in the Vex window)

Enabled in app settings → MCP. Endpoint `http://127.0.0.1:<port>/mcp/` (default
17891), loopback only, HTTP POST JSON-RPC, header `Authorization: Bearer <token>`
(token generated in settings; shown in the clients tab, which also emits ready
stdio-bridge configs using `Vex --mcp-bridge <port>` with `VEX_MCP_TOKEN`).
34 whitelisted tools, grouped:

- git: `vex_git_status|commit|push|tag|pull` (current document's repo)
- read: `vex_get_current_document`, `vex_get_document_outline`, `vex_list_files`, `vex_get_selection`, `vex_get_rendered_html`, `vex_get_app_status`
- edit: `vex_replace_current_document`, `vex_apply_text_edit`, `vex_insert_text`, `vex_replace_selection`, `vex_replace_text`, `vex_undo`, `vex_redo`, `vex_open_document`, `vex_create_document`, `vex_save_current_document`
- ui: `vex_ui_set_theme|typography|language|layout`, `vex_ui_open_panel`, `vex_ui_apply_editor_command`, `vex_ui_export_current_document`, `vex_ui_copy_rendered_html`, …

Edit actions pop a confirmation dialog in the app unless the user disables
confirmations; `vex_undo`/`vex_redo` revert them. Restricting scope to workspace
roots limits tools to read-only git/file access. An audit JSONL log records every
call. Start with read-only tools, then enable writes.

## Sequences

1. Edit the open document: MCP `vex_get_current_document` → compose edit →
   `vex_apply_text_edit` (or `vex_replace_current_document`) → confirm in app.
2. Convert/transform a file on disk without the app: CLI `vex convert` /
   `vex export` / `vex wechat`.
3. Version the current document: MCP `vex_git_status` → CLI or MCP
   `vex_git_commit -m <msg>` → `vex_git_push`.
