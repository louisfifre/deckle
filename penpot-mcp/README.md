# penpot-mcp

Not validated by Louis yet.

An MCP server that drives the person's self-hosted Penpot (2.19.3) through its backend RPC API, with no browser tab. It shapes the work around the person's model: one file per application, a design system file linked as a library, and pages that run in sections (cover, references, work in progress, archives). Work happens on exploration pages, one per Anytype task; nothing is ever deleted. It runs in a container on deb-serv beside Penpot (deployment files will live in the homelab project).

## Tools

- `find_designs`: lists the applications, pages and boards whose names contain all the given words.
- `open_exploration`: opens the exploration page of an Anytype task at the end of work in progress, copied from a reference page or empty.
- `draw_shapes`: draws boards, rectangles, ellipses, texts, icons and design-system components on an exploration page (the manager profile may also redo a reference page). Colors take `#RRGGBB` or `#AARRGGBB`; fonts and icons need the font uploaded to the Penpot team. It also sets text alignment, drop shadows and linear gradients for fill and border. A component of a variant set is placed with `variant`, and `background_blur` optionally blurs what lies under a board, rectangle or ellipse.
- `make_component`: turns a board of a reference page into a main component of a file shared as a library (manager profile only, mounted with draw_shapes); with `variants`, a board of child boards becomes a variant set.
- `show_boards`: returns the image of a board, or of every board of a page, as Penpot draws it (mounted when a renderer token is set, see below).
- `put_in_reference`: copies an exploration page into references, in place of the reference page it replaces or as a new one, once the person agrees; the exploration and the former reference move to the top of archives.
- `new_application`: creates the file of a new application with its section pages, cover and library link.

## The renderer of show_boards

Penpot's render page is the only faithful image of a board (blur, team fonts, icons), and it needs a browser; no browser runs on deb-serv. `render/PenpotRender` is a small WebView2 program for a Windows machine (win-serv, in session 0, where agents work at night). It asks the MCP for a board (`GET /render/next`), opens the render page with Penpot's wasm engine, and sends the PNG back (`POST /render/{job}/result`). The page's API calls go to the MCP under the job (`/render/{job}/api/...`): the MCP adds the Penpot token and lets through only `get-team`, `get-font-variants` and `get-page` of the job's file while the job is held. So the renderer holds only its own token, which can ask for images and nothing else. It checks the certificate of Penpot's Caddy against the root it is given, and adds nothing to the machine's trust.

Set up, from the main desktop: put a random token in `render-token` beside the access token on deb-serv (owner uid 1654, mode 0400) and restart the service; copy the published renderer, `render/Start-Renderer.ps1` and `penpot-root-ca.crt` into one folder on win-serv; then

    ssh deb-serv 'sudo cat /srv/penpot/work-mcp/secrets/render-token' | ssh win-serv 'pwsh -NoProfile -File <folder>\Start-Renderer.ps1'

The token goes from deb-serv to the renderer's memory through the pipe, never to win-serv's disk; the renderer runs until win-serv restarts (`Start-Renderer.ps1 -Stop` stops it). One board takes 2 to 5 s.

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
| `PENPOT_MCP_RENDER_TOKEN_FILE` | file holding the renderer's bearer token; default `render-token` beside the access token file; when present, show_boards is mounted and `/render/*` answers |
| `Penpot__ExportThroughApi` | `true` also mounts show_boards (without a renderer it says where images come from); default false |
| `ASPNETCORE_URLS` | listening address; default `http://0.0.0.0:8080` (TLS is Caddy's job) |

`POST /mcp` (Streamable HTTP, stateless, bearer required) and `GET /health` (no auth).
