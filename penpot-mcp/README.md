# penpot-mcp

Not validated by Louis yet.

An MCP server that drives the person's self-hosted Penpot (2.19.3) through its backend RPC API, with no browser tab. It shapes the work around the person's model: one file per application, a design system file linked as a library, and pages that run in sections (cover, references, work in progress, archives). Work happens on exploration pages, one per Anytype task; nothing is ever deleted. It runs in a container on deb-serv beside Penpot (deployment files will live in the homelab project).

## Tools

- `find_designs`: lists the applications (with their design system), design systems, pages (with their section), boards (with size and place; a page's visible boards, then one line `N hidden boards (replaced or hidden); find_designs with hidden: true lists them`; `hidden: true` lists the hidden ones one by one, marked `(hidden)`) and components (with their variants, texts, icon and note) whose names contain all the given words; without words, everything; words that name a file list everything in it.
- `open_exploration`: opens the exploration page of an Anytype task at the end of work in progress, copied from a reference page (all of it, or only the top-level `boards` listed, with all they hold) or empty.
- `draw_shapes`: draws boards, rectangles, ellipses, texts, icons, paths and design-system components on an exploration page (the manager profile may also redo a reference page). Inside a board, x and y start from the board's corner; `inside` takes a board's name, or `Parent/Child` when several boards share it (a copy keeps the names of its inner boards), and a board drawn earlier in the same call wins a bare name. Colors take `#RRGGBB` or `#AARRGGBB`; a board, rectangle or ellipse with a `stroke` and no `fill` has no fill (the default fill, white for a board and grey for the others, only applies when neither is given); fonts and icons need the font uploaded to the Penpot team; a text without `font` takes Segoe UI when the team has it. It also sets text alignment, drop shadows, linear gradients, background blur and `stroke_align` (inner by default, center or outer; also on change_shapes). A `path` takes `d`, an SVG path with the absolute commands M, L, C, Q, A and Z (Q and A become cubic curves: Penpot 2.19.3 path content knows only move-to, line-to, curve-to and close-path), with `stroke`, `stroke_width`, `fill` and `stroke_cap` round or square; its size is the bounds of the path. A component is the design system's, or the file's own in a design-system file. A component of a variant set is placed with `variant`; `text`, `glyph`, `texts` and a larger `width` change its label, icon and named texts (`text: ""` hides the label); a component may omit `width` and `height` and keeps its own size, or take any size (every other shape gives both): what spans the component's width or height stretches, its label stretches across, any other shape keeps its distance to the nearest edge, and the reply says the size drawn when it is not the one asked (a component does not go below what keeps its shapes inside; `change_shapes` resizes an instance the same way). A shape whose name a visible shape of the same parent already has (drawn earlier, or in the same call, copies of `repeat` included) is refused as already drawn unless `replace` is set. `replace` hides and renames the board it replaces as `<name> (replaced 2026-12-04 17:20)`, Paris time. `repeat` `{count, dx, dy, rows, row_dx, row_dy}` (count 2 to 50, rows 1 to 50) on any shape draws it count times per row over rows rows, the i-th copy of a row shifted by i*dx and i*dy and each row by row_dx and row_dy, and named `Tile`, `Tile 2`, `Tile 3`... (a name that ends with a number continues it: `Site 1`, `Site 2`, `Site 3`); a repeated board takes along the shapes listed after it that sit inside it; it is expanded before the checks, so a faulty copy is named like any faulty shape. A shape drawn later sits on top; `behind` (the name of a sibling in the same board) inserts it just under that sibling. A text's glyphs sit by Penpot's own font metrics, so two fonts at the same y and height do not share a baseline: to center a text on a shape, give it the shape's y and height and `vertical_align` center, then check with show_boards. A text whose words may wrap to more lines than its box holds (an estimate: 0.53 of the font size per glyph, 0.6 for a monospace font, lines of 1.33 times the size) gets a line in the reply: `text « Name » may need about N lines (about H px); its box is h px high`; a text of auto grow type is left out. One faulty shape refuses the whole call: every faulty shape is named at once and nothing is drawn, so a long call is best split by board. `show` returns the images.
- `make_component`: turns a board of a reference page into a main component of a file shared as a library (manager profile only); with `variants`, a board of child boards becomes a variant set; `note` gives the component its note, also on a component already made.
- `change_shapes`: changes a shape already drawn, found by its board (a nested board too: its name when one visible board of the page has it, or `Parent/Child`) and its name, or `Parent/Shape` when the name is in several places (`Name*`, `*Name` or `On*glet` for every visible shape whose name matches, `*` standing for any characters or none, leaving out what a component instance holds and hidden shapes, except with `hidden: false`; a hidden twin of the same name is ignored when one visible shape has it, several visible ones are refused with at most 10 boards listed): its text, its font (`font_family`, `font_weight`, `font_size` for every run, `vertical_align`, or `runs` to rewrite the content as runs, as draw_shapes takes them, in place and keeping the shape's id, box, alignment and color), color, place (`x`, `y`, or `dx`, `dy`), size, corners, border, opacity, its stacking (`order` front or back, within its parent), its name (`name` renames it; refused when a visible sibling has it), or hides it; two changes of one call that find the same shape refuse the call, naming both positions. On a component instance: `variant` (the properties to change; the instance becomes the other variant in the same place and size, keeping the texts it had changed, and the former instance is hidden and renamed), `text` (its label; `""` hides the label, hidden and not deleted), `texts` (its named texts) and `glyph` (its icon), as draw_shapes takes them; `glyph` also replaces the glyph of a shape drawn as `icon`, keeping its font, size, color and place; an inner shape of an instance is reached by `Instance/Shape`, e.g. to set the width of a progress bar's fill; an instance nested in another (a toggle in a card) is reached the same way, `Card/Toggle`, and `variant` switches it as Penpot's own swap does: the new nested instance carries the swap slot of the former one, which is hidden, renamed and cut from its component.
- `show_boards`: returns the image of a board (a nested one too: its name, or `Parent/Child`), or of every visible top-level board of a page (saying how many hidden ones it left out), as Penpot draws it, with each visible shape of the board (and that same line for a text that may overflow): type, size, place from the corner of the board that holds it, font of a text, and the texts of an instance; for a whole page the lists stop at about 20 000 characters, and a board past it says "N shapes; call show_boards with board for the list", hidden shapes being only counted; `shapes: false` (default true) gives the images and one line per board (name, size, place) without the lists: for a large page, call with shapes false, then with `board` for one board's list (mounted when a renderer token is set, see below).
- `copy_board`: copies a board (a nested one too: its name when one visible board of the page has it, or `Parent/Child`) and all it holds under a new name (`name`) and place (`x`, `y`, `inside`), at the top level of the page or `inside` a board (x and y then from that board's corner), from the same page or another one, to start a variant of a screen from the screen itself; `replace` hides the board of that name.
- `put_in_reference`: copies an exploration page, or only the boards the person approved, into references, in place of the reference page it replaces or as a new one with the name given, once the person agrees; the exploration and the former reference move to the top of archives.
- `new_application`: creates the file of a new application with its section pages, cover and library link.

An application or page name that is not exact finds the one name that holds all the words given (case and accents ignored); several candidates are refused with their list.

Nothing is deleted: a board replaced or a shape removed is hidden. No text written into Penpot carries a long dash.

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
