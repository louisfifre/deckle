# penpot-mcp

Not validated by Louis yet.

An MCP server that drives the person's self-hosted Penpot (2.19.3) through its backend RPC API, with no browser tab. It shapes the work around the person's model: one file per application, a design system file linked as a library, and pages that run in sections (cover, references, work in progress, archives). Work happens on exploration pages, one per Anytype task; nothing is ever deleted. It runs in a container on deb-serv beside Penpot (deployment files will live in the homelab project).

## Tools

- `find_designs`: lists the applications, pages and boards whose names contain all the given words.
- `open_exploration`: opens the exploration page of an Anytype task at the end of work in progress, copied from a reference page or empty.
- `draw_shapes`: draws boards, rectangles, ellipses, texts, icons and design-system components on an exploration page (the manager profile may also redo a reference page). Colors take `#RRGGBB` or `#AARRGGBB`; fonts and icons need the font uploaded to the Penpot team. It also sets text alignment, drop shadows and linear gradients for fill and border. A component of a variant set is placed with `variant`, and `background_blur` optionally blurs what lies under a board, rectangle or ellipse.
- `make_component`: turns a board of a reference page into a main component of a file shared as a library (manager profile only, mounted with draw_shapes); with `variants`, a board of child boards becomes a variant set.
- `show_boards`: exports a board, or every board of a page, as PNG (mounted only when `Penpot__ExportThroughApi` is true).
- `put_in_reference`: copies an exploration page into references, in place of the reference page it replaces or as a new one, once the person agrees; the exploration and the former reference move to the top of archives.
- `new_application`: creates the file of a new application with its section pages, cover and library link.

## Build and test

    dotnet test PenpotMcp.slnx -m:1

## Proofs

The proofs call the live Penpot and are run by the person, with an access token in a file:

    pwsh -NoProfile -File proofs\Proof1-Write.ps1 -TokenFile <path>
    pwsh -NoProfile -File proofs\Proof2-Draw.ps1 -TokenFile <path>
    pwsh -NoProfile -File proofs\Proof3-Export.ps1 -TokenFile <path>
    $env:PENPOT_ACCESS_TOKEN = '<token>'; pwsh -NoProfile -File proofs\Proof4-Draw-Components.ps1

Proof 4 runs this MCP locally against the live Penpot and tries every drawing feature; it creates a project "Essais MCP <stamp>" and deletes nothing.

Until proof 2 passes, `Penpot__DrawThroughApi` stays false (draw_shapes and the copy of open_exploration are unmounted); until proof 3 passes, `Penpot__ExportThroughApi` stays false.

## Environment variables

| Variable | Meaning |
| --- | --- |
| `PENPOT_BASE_URL` | Penpot address; default `http://penpot-frontend:8080` |
| `PENPOT_ACCESS_TOKEN_FILE` | file holding the Penpot access token |
| `PENPOT_MCP_SESSION_TOKEN_FILE` | file holding the bearer token of the `session` profile |
| `PENPOT_MCP_MANAGER_TOKEN_FILE` | file holding the bearer token of the `manager` profile |
| `Penpot__DrawThroughApi` | `true` mounts draw_shapes and the page copy; default false |
| `Penpot__ExportThroughApi` | `true` mounts show_boards; default false |
| `ASPNETCORE_URLS` | listening address; default `http://0.0.0.0:8080` (TLS is Caddy's job) |

`POST /mcp` (Streamable HTTP, stateless, bearer required) and `GET /health` (no auth).
