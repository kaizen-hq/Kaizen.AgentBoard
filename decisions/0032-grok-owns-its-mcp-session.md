# ADR-0032: A Grok agent owns its MCP session

**Status:** Accepted  
**Date:** 2026-12-20

## Context

Board pairs an MCP report with the agent whose Board tool hook ran
within 2 seconds of it. If hooks from two agents ran in that window,
the report stayed unpaired. On December 20, 2 of the 32 reports from
one Grok agent matched a second agent by time. The 2 leftover reports
made an extra card, named with the raw MCP session ID.

Grok starts one `board mcp` process for each Grok process, for example
`grok` → `sh` → Grok runtime → `board mcp`. A Grok subagent runs in the
same process, so it uses the same MCP process. Codex is different: its
`board mcp` runs under the Codex app-server daemon, which can serve
several threads.

The requirements said that Board must never combine sessions by MCP
connection.

## Decision

- A report that matches exactly one agent by time goes to that agent,
  as before.
- An MCP session has an owner when all its exact matches belong to one
  Grok agent and that agent's subagents.
- A report from an owned MCP session that matches several agents goes to
  the candidate in the owner's family. A report with no hook in the
  window goes to the owner.
- A Codex or other agent never owns an MCP session.
- The requirements keep the rule against combining by MCP connection,
  with this one exception.

## Consequences

- The extra card goes away, and its reports join the Grok card. The
  change is in replay, so stored events stay as they are.
- A Grok MCP report that is far from any hook still goes to its agent.
