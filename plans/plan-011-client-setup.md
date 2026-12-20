# Plan 011 — Client setup

**Status:** Partial  
**Date:** December 19, 2026  
**Depends on:** plan-007, plan-008

`board setup <client>` previews user-level hook and MCP changes for one
client. Only `--apply` writes files.

## Behavior

- Show target paths and commands
- Use the published executable's absolute path
- Preserve unrelated settings, existing handlers, permissions, and hook trust
- Repeating setup does not add duplicate entries
- Stop on conflicting or invalid configuration, unsafe replacement, or a
  concurrent edit
- If a later write fails, restore earlier writes where safe
- Report any file that needs manual recovery
- Manual setup and removal remain documented in `docs/setup.md`, written
  from the requirements
- The client must start or resume in a new process to load changes
- Earlier activity cannot be recovered from hooks that were absent

Tomlyn is the TOML parser for client config files that use TOML.

## Done when

- Preview changes nothing
- Apply twice keeps existing hooks and the other MCP server, and adds Board
  once
- A conflicting config stops without writing
