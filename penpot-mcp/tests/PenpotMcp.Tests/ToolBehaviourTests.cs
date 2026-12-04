using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;
using PenpotMcp.Work;
using Xunit;

namespace PenpotMcp.Tests;

[Trait("Category", "unit")]
public class ToolBehaviourTests
{
    private const string TaskId = "bafyreitask1";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class World
    {
        public FakePenpot Fake { get; } = new();
        public Guid Project { get; }
        public FakePenpot.FakeFile App { get; }
        public FakePenpot.FakeFile Design { get; }
        public FakePenpot.FakePage Launcher { get; }
        public PenpotApi Api => Fake.Api();

        public World()
        {
            Project = Fake.AddProject("Deckle");
            App = Fake.AddApplication(Project, "Outpost Tools");
            Launcher = Fake.AddPageAfter(App, PageNames.References, "Launcher");
            var board = Fake.AddBoard(App, Launcher, "Main window", new Rect(0, 0, 800, 600));
            Fake.AddRectangle(Launcher, "Sidebar", new Rect(0, 0, 200, 600), board);
            Design = Fake.AddFile(Project, "Design System", shared: true);
            Fake.AddComponent(Design, "Button", new Rect(1000, 1000, 120, 40));
            App.Libraries.Add(Design.Id);
        }
    }

    [Fact]
    public async Task Find_designs_finds_application_page_with_section_and_board_without_accents_or_case()
    {
        var w = new World();
        var text = await new FindDesigns(w.Api).RunAsync("OUTPOST", Ct);
        Assert.Contains("application « Outpost Tools » · design system « Design System » · project « Deckle »", text);

        text = await new FindDesigns(w.Api).RunAsync("launcher", Ct);
        Assert.Contains("page « Launcher » · references · « Outpost Tools »", text);

        text = await new FindDesigns(w.Api).RunAsync("MAIN Window", Ct);
        Assert.Contains("board « Main window » · 800×600 at 0,0 · page « Launcher » · references · « Outpost Tools »", text);
    }

    [Fact]
    public async Task Find_designs_folds_accents()
    {
        var w = new World();
        var text = await new FindDesigns(w.Api).RunAsync("couverture", Ct);
        Assert.Contains($"· {Workspace.SectionWords(Section.Cover)} · « Outpost Tools »", text);
        text = await new FindDesigns(w.Api).RunAsync("COUVERTURE", Ct);
        Assert.DoesNotContain("Nothing is named", text);
    }

    [Fact]
    public async Task Find_designs_says_what_exists_when_nothing_matches()
    {
        var w = new World();
        var text = await new FindDesigns(w.Api).RunAsync("zzz", Ct);
        Assert.Equal("Nothing is named like « zzz ». Applications: « Outpost Tools », « Design System ». Call find_designs without words to list everything.", text);
    }

    [Fact]
    public async Task Find_designs_without_words_lists_everything_and_names_the_components()
    {
        var w = new World();
        var text = await new FindDesigns(w.Api).RunAsync(null, Ct);
        Assert.Contains("application « Outpost Tools » · design system « Design System » · project « Deckle »", text);
        Assert.Contains("design system « Design System » · project « Deckle »", text);
        Assert.Contains("board « Main window » · 800×600 at 0,0 · page « Launcher » · references · « Outpost Tools »", text);
        Assert.Contains("component « Button » · no note · « Design System »", text);
        var lines = text.Split('\n');
        Assert.Equal(lines.Length, lines.Distinct().Count());
        Assert.Contains("component « Button »", await new FindDesigns(w.Api).RunAsync("button", Ct));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("task-123")]
    public async Task Open_exploration_refuses_an_empty_or_non_anytype_task_id(string id)
    {
        var w = new World();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new OpenExploration(w.Api, true).RunAsync("Outpost Tools", id, "Task", null, Ct));
        Assert.Equal(0, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Open_exploration_puts_the_page_at_the_end_of_work_in_progress_and_copies_the_reference()
    {
        var w = new World();
        var first = w.Fake.AddPageAfter(w.App, PageNames.WorkInProgress, "Older task");
        var text = await new OpenExploration(w.Api, true).RunAsync("outpost tools", TaskId, "New task", "Launcher", Ct);

        Assert.Equal(
            ["page « New task » · work in progress · « Outpost Tools »", "copied from « Launcher »: 2 shapes",
             "board « Main window » · 800×600 at 0,0", "first free x to the right of them: 800; draw new boards at x 800 or more"],
            text.Split('\n'));
        var names = w.Fake.PageList(w.App).ToList();
        var wip = names.IndexOf(PageNames.WorkInProgress);
        Assert.Equal(["Older task", "New task", PageNames.Separator, PageNames.Archives], names.Skip(wip + 1).ToArray());
        var page = w.Fake.PageNamed(w.App, "New task");
        Assert.Equal(["Main window", "Sidebar"], w.Fake.ObjectNames(page).Order().ToArray());
        Assert.NotNull(first);
    }

    [Fact]
    public async Task Nothing_written_into_penpot_carries_a_long_dash_and_a_long_dash_still_finds_the_page()
    {
        var w = new World();
        var open = new OpenExploration(w.Api, true);
        await open.RunAsync("Outpost Tools", TaskId, "Mail — Tri – lignes", null, Ct);
        await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Mail — Tri – lignes",
            [new ShapeSpec("board", "Fenêtre — large", 0, 0, 400, 300),
             new ShapeSpec("text", "Titre", 10, 10, 300, 40) { Text = "Tri — boîte de réception", Inside = "Fenêtre — large" }], Ct);
        var updates = w.Fake.UpdateCount;

        var again = await open.RunAsync("Outpost Tools", TaskId, "Mail — Tri – lignes", null, Ct);

        Assert.Contains("Mail - Tri - lignes", w.Fake.PageList(w.App));
        Assert.EndsWith("already open", again);
        Assert.Equal(updates, w.Fake.UpdateCount);
        var written = string.Join(" ", w.Fake.AllChanges.Select(c => c.ToJsonString(new System.Text.Json.JsonSerializerOptions
            { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })));
        Assert.Contains("Tri - boîte de réception", written);
        Assert.DoesNotContain('—', written);
        Assert.DoesNotContain('–', written);
    }

    [Fact]
    public async Task New_application_separates_sections_with_three_simple_dashes()
    {
        var w = new World();
        await new NewApplication(w.Api).RunAsync("Fresh App", "deckle", "Design System", Ct);
        Assert.Equal(3, w.Fake.PageList(w.Fake.FileNamed("Fresh App")).Count(n => n == "---"));
    }

    [Fact]
    public async Task Open_exploration_copies_only_the_boards_asked_for_and_names_the_boards_when_one_is_unknown()
    {
        var w = new World();
        w.Fake.AddBoard(w.App, w.Launcher, "Settings", new Rect(900, 0, 400, 300));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Part", "Launcher", Ct, ["Nope"]));
        Assert.Contains("Boards: « Main window », « Settings »", e.Message);
        Assert.DoesNotContain(w.App.Pages, p => p.Name == "Part");

        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Part", "Launcher", Ct, ["settings"]);
        Assert.Equal(["Settings"], w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Part")).ToArray());
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Whole", "Launcher", Ct);
        Assert.Equal(3, w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Whole")).Count());
    }

    [Fact]
    public async Task A_name_that_is_not_exact_finds_the_one_application_or_page_holding_all_its_words_and_refuses_several()
    {
        var w = new World();
        w.Fake.AddApplication(w.Project, "Folders essai 2026-12-04");
        w.Fake.AddApplication(w.Project, "Dossiers essai A");
        w.Fake.AddApplication(w.Project, "Dossiers essai B");
        var folders = w.Fake.FileNamed("Folders essai 2026-12-04");
        w.Fake.AddPageAfter(folders, PageNames.References, "Écran des réglages avancés du lanceur");
        w.Fake.AddPageAfter(folders, PageNames.References, "Écran des dossiers");

        var found = await new Workspace(w.Api).FindApplicationAsync("FOLDERS essai", Ct);
        Assert.Equal("Folders essai 2026-12-04", found.File.Name);
        var (_, layout) = await new Workspace(w.Api).LoadAsync(found, Ct);
        Assert.Equal("Écran des réglages avancés du lanceur", Workspace.FindPage(found.File.Name, layout, "ecran reglages").Page.Name);

        var several = await Assert.ThrowsAsync<InvalidOperationException>(() => new Workspace(w.Api).FindApplicationAsync("dossiers essai", Ct));
        Assert.Contains("« Dossiers essai A », « Dossiers essai B »", several.Message);
        var pages = Assert.Throws<InvalidOperationException>(() => Workspace.FindPage(found.File.Name, layout, "écran", Section.References));
        Assert.Contains("« Écran des dossiers »", pages.Message);
        var none = await Assert.ThrowsAsync<InvalidOperationException>(() => new Workspace(w.Api).FindApplicationAsync("Zebra", Ct));
        Assert.Contains("No application is named « Zebra »", none.Message);
    }

    [Fact]
    public async Task Words_matching_several_pages_take_the_one_outside_the_archives_and_the_refusal_names_each_section()
    {
        var w = new World();
        w.Fake.AddPageAfter(w.App, PageNames.Archives, "Écran des dossiers v1");
        w.Fake.AddPageAfter(w.App, PageNames.Archives, "Écran des dossiers v0");
        w.Fake.AddPageAfter(w.App, PageNames.WorkInProgress, "Écran des dossiers v2");
        var (_, layout) = await new Workspace(w.Api).LoadAsync(await new Workspace(w.Api).FindApplicationAsync("Outpost Tools", Ct), Ct);
        Assert.Equal("Écran des dossiers v2", Workspace.FindPage("Outpost Tools", layout, "ecran dossiers").Page.Name);

        w.Fake.AddPageAfter(w.App, PageNames.References, "Écran des dossiers v3");
        var (_, layout2) = await new Workspace(w.Api).LoadAsync(await new Workspace(w.Api).FindApplicationAsync("Outpost Tools", Ct), Ct);
        var e = Assert.Throws<InvalidOperationException>(() => Workspace.FindPage("Outpost Tools", layout2, "ecran dossiers"));
        Assert.Contains("« Écran des dossiers v3 » (references)", e.Message);
        Assert.Contains("« Écran des dossiers v2 » (work in progress)", e.Message);
        Assert.Contains("« Écran des dossiers v1 » (archives)", e.Message);
    }

    [Fact]
    public async Task Change_shapes_takes_the_one_visible_shape_despite_a_hidden_twin_and_lists_at_most_10_visible_ones_with_their_board()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 400),
            new ShapeSpec("rectangle", "Cell", 0, 0, 10, 10, Inside: "Card"));
        await DrawOnWork(w, new ShapeSpec("rectangle", "Cell", 20, 0, 10, 10, Inside: "Card", Replace: true));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(1, page.Objects.Values.Count(o => o["name"]!.GetValue<string>().StartsWith("Cell (replaced")));

        await ChangeOnWork(w, new ShapeChange("Card", "Cell", Fill: "#00FF00"));
        Assert.Equal(20, page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Cell")["x"]!.GetValue<double>());

        await DrawOnWork(w, Enumerable.Range(0, 12).SelectMany(i => new[]
        {
            new ShapeSpec("board", $"Row{i}", 0, 50 + i * 10, 100, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Dup", 0, 0, 5, 5, Inside: $"Row{i}"),
        }).ToArray());
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Dup", Fill: "#FF0000")));
        Assert.Contains("12 shapes named « Dup »", e.Message);
        Assert.Equal(10, e.Message.Split("« Row").Length - 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Change_shapes_counts_the_x_and_y_of_a_child_from_its_board_after_the_board_moved_in_the_same_call(bool childFirst)
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "B", 50, 20, 300, 200),
            new ShapeSpec("rectangle", "S", 30, 0, 10, 10, Inside: "B"),
            new ShapeSpec("rectangle", "T", 5, 5, 10, 10, Inside: "B"));
        var changes = new[]
        {
            new ShapeChange("B", Dx: 100, Y: 40), new ShapeChange("B", "S", X: 10, Y: 3), new ShapeChange("B", "T", Dx: 5),
        };
        await ChangeOnWork(w, childFirst ? changes.Reverse().ToArray() : changes);
        var page = w.Fake.PageNamed(w.App, "Work");
        var (board, s, t) = (Named(page, "B"), Named(page, "S"), Named(page, "T"));
        Assert.Equal(150.0, board["x"]!.GetValue<double>());
        Assert.Equal(160.0, s["x"]!.GetValue<double>());
        Assert.Equal(43.0, s["y"]!.GetValue<double>());
        Assert.Equal(160.0, t["x"]!.GetValue<double>());
        Assert.Equal(45.0, t["y"]!.GetValue<double>());
        Assert.Equal(160.0, t["selrect"]!["x"]!.GetValue<double>());
    }

    [Fact]
    public async Task Change_shapes_renames_a_shape_and_refuses_the_name_of_a_visible_sibling()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 100, 100),
            new ShapeSpec("rectangle", "Old", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Taken", 0, 0, 10, 10, Inside: "Card"));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Old", Name: "taken")));
        Assert.Contains("already has that name", e.Message);
        var text = await ChangeOnWork(w, new ShapeChange("Card", "Old", Name: "New"));
        Assert.Equal(["Card", "New", "Taken"], w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Work")).Order().ToArray());
        Assert.Contains("renamed « New »", text);
    }

    private sealed class EveryBoardImage : IBoardImages
    {
        public Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
            PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string, byte[])>>(boardIds.Select(id => (file.Objects(pageId)[id]["name"]!.GetValue<string>(), new byte[] { 1 })).ToList());
    }

    [Fact]
    public async Task Show_boards_on_a_whole_page_lists_shapes_within_a_budget_and_counts_the_rest_but_a_single_board_is_listed_whole()
    {
        var w = await WorldWithExploration();
        var shapes = new List<ShapeSpec>();
        foreach (var board in new[] { "Big A", "Big B", "Big C" })
        {
            shapes.Add(new ShapeSpec("board", board, shapes.Count * 10, 0, 500, 500));
            for (var i = 0; i < 200; i++) shapes.Add(new ShapeSpec("rectangle", $"Cell number {i}", 0, 0, 5, 5, Inside: board));
        }
        await DrawOnWork(w, shapes.ToArray());
        var (text, images) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", null, Ct);
        Assert.Equal(3, images.Count);
        Assert.True(text.Length < 20500);
        Assert.Contains("« Cell number 199 »", text);
        Assert.EndsWith("\n  200 shapes; call show_boards with board for the list", text);
        var (single, _) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", "Big C", Ct);
        Assert.Contains("« Cell number 199 »", single);
    }

    private sealed class FailsFor(string name) : IBoardImages
    {
        public Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
            PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct) =>
            file.Objects(pageId)[boardIds[0]]["name"]!.GetValue<string>() == name
                ? throw new InvalidOperationException("The renderer did not send the images within 90 s")
                : Task.FromResult<IReadOnlyList<(string, byte[])>>([(file.Objects(pageId)[boardIds[0]]["name"]!.GetValue<string>(), new byte[] { 1 })]);
    }

    [Fact]
    public async Task Show_boards_leaves_out_a_board_over_the_renderer_limit_and_keeps_the_images_of_the_others_when_one_fails()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Tall", 0, 0, 300, 5000),
            new ShapeSpec("board", "Slow", 400, 0, 300, 200),
            new ShapeSpec("board", "Fine", 800, 0, 300, 200));
        var (text, images) = await new ShowBoards(w.Api, new FailsFor("Slow")).RunAsync("Outpost Tools", "Work", null, Ct);
        Assert.Single(images);
        Assert.Contains("board « Fine »", text);
        Assert.Contains("board « Tall » is 300×5000", text);
        Assert.Contains("limit of 4096 px", text);
        Assert.Contains("show_boards with board for its sub-boards", text);
        Assert.Contains("board « Slow » not rendered: The renderer did not send the images within 90 s", text);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => new ShowBoards(w.Api, new FailsFor("Slow")).RunAsync("Outpost Tools", "Work", "Tall", Ct));
        Assert.Contains("limit of 4096 px", e.Message);
    }

    [Fact]
    public async Task Show_boards_without_shapes_gives_the_images_and_one_line_per_board()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Big A", 10, 20, 500, 400),
            new ShapeSpec("rectangle", "Cell number 1", 0, 0, 5, 5, Inside: "Big A"),
            new ShapeSpec("board", "Big B", 600, 0, 300, 200),
            new ShapeSpec("rectangle", "Cell number 2", 0, 0, 5, 5, Inside: "Big B"));
        var (text, images) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", null, Ct, false);
        Assert.Equal(2, images.Count);
        Assert.Equal(2, text.Split((char)10).Length);
        Assert.Contains("« Big A »", text);
        Assert.Contains("500×400", text);
        Assert.DoesNotContain("Cell number", text);
        var (one, _) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", "Big A", Ct);
        Assert.Contains("« Cell number 1 »", one);
    }

    [Fact]
    public async Task Copy_board_keeps_the_hidden_shapes_of_the_source_hidden_with_what_they_hold()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("text", "Old title", 5, 5, 80, 20, Inside: "Window", Text: "Old"),
            new ShapeSpec("board", "Old pane", 100, 10, 100, 100, Inside: "Window"),
            new ShapeSpec("text", "In old pane", 5, 5, 40, 20, Inside: "Old pane", Text: "x"),
            new ShapeSpec("text", "Title", 5, 40, 80, 20, Inside: "Window", Text: "Hi"));
        await ChangeOnWork(w, new ShapeChange("Window", "Old title", Hidden: true), new ShapeChange("Window", "Old pane", Hidden: true));

        var text = await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 500, 0, null, false, Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Single(page.Objects.Values, o => o["name"]!.GetValue<string>() == "Title" && o["x"]!.GetValue<double>() == 505);
        var copy = Named(page, "Window 2")["id"]!.GetValue<string>();
        var oldTitle = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Old title" && o["parentId"]!.GetValue<string>() == copy);
        Assert.True(oldTitle["hidden"]!.GetValue<bool>());
        Assert.Equal(505.0, oldTitle["x"]!.GetValue<double>());
        var oldPane = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Old pane" && o["parentId"]!.GetValue<string>() == copy);
        Assert.True(oldPane["hidden"]!.GetValue<bool>());
        Assert.Equal(2, page.Objects.Values.Count(o => o["name"]!.GetValue<string>() == "In old pane"));
        Assert.Equal(3, Named(page, "Window 2")["shapes"]!.AsArray().Count);
        Assert.Contains("5 shapes, 2 hidden kept hidden", text);
    }

    [Fact]
    public async Task Copy_board_copies_a_nested_board_to_the_top_level_or_inside_another_board_and_names_the_paths_when_ambiguous()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane", Text: "Hi"),
            new ShapeSpec("board", "Other", 600, 0, 300, 200),
            new ShapeSpec("board", "Pane", 20, 20, 50, 50, Inside: "Other"));
        var copy = new CopyBoard(w.Api, ClientProfile.Session);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => copy.RunAsync("Outpost Tools", "Work", "Pane", "Pane copy", 0, 500, null, false, Ct));
        Assert.Contains("« Window/Pane », « Other/Pane »", e.Message);

        await copy.RunAsync("Outpost Tools", "Work", "window / pane", "Pane copy", 0, 500, null, false, Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        var top = Named(page, "Pane copy");
        Assert.Equal(Shapes.Root.ToString(), top["parentId"]!.GetValue<string>());
        Assert.Equal((0.0, 500.0), (top["x"]!.GetValue<double>(), top["y"]!.GetValue<double>()));
        Assert.Equal(5.0, page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Title" && o["x"]!.GetValue<double>() == 5)["x"]!.GetValue<double>());

        var text = await copy.RunAsync("Outpost Tools", "Work", "Other/Pane", "Inner", 100, 50, null, false, Ct, "Window");
        var inner = Named(page, "Inner");
        Assert.Equal(Named(page, "Window")["id"]!.GetValue<string>(), inner["parentId"]!.GetValue<string>());
        Assert.Equal((100.0, 50.0), (inner["x"]!.GetValue<double>(), inner["y"]!.GetValue<double>()));
        Assert.Contains("at 100,50 in « Window »", text);
    }

    [Fact]
    public async Task Copy_board_names_the_paths_when_inside_gives_two_boards_the_same_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"),
            new ShapeSpec("board", "Tab", 0, 300, 50, 50));
        await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 500, 0, null, false, Ct);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Tab", "Tab 2", 0, 0, null, false, Ct, "Pane"));
        Assert.Contains("« Window/Pane », « Window 2/Pane »; write Parent/Child to choose", e.Message);
    }

    [Fact]
    public async Task Draw_inside_takes_a_path_when_a_copy_gives_two_boards_the_same_name_and_a_board_drawn_in_the_call_wins_a_bare_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"));
        await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 500, 0, null, false, Ct);

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => DrawOnWork(w, new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane", Text: "Hi")));
        Assert.Contains("« Window/Pane », « Window 2/Pane »; write Parent/Child to choose", e.Message);
        Assert.Contains("no board named « Pane/Nowhere »", (await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane/Nowhere", Text: "Hi")))).Message);

        await DrawOnWork(w, new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Window 2/Pane", Text: "Hi"));
        var page = w.Fake.PageNamed(w.App, "Work");
        var second = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Pane" && o["x"]!.GetValue<double>() == 510);
        Assert.Equal(second["id"]!.GetValue<string>(), Added(w, "Title")["parentId"]!.GetValue<string>());
        Assert.Equal((515.0, 15.0), (Added(w, "Title")["x"]!.GetValue<double>(), Added(w, "Title")["y"]!.GetValue<double>()));

        await DrawOnWork(w,
            new ShapeSpec("board", "Window 3", 0, 400, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window 3"),
            new ShapeSpec("text", "Caption", 5, 5, 80, 20, Inside: "Pane", Text: "Hi"));
        var third = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Pane" && o["y"]!.GetValue<double>() == 410);
        Assert.Equal(third["id"]!.GetValue<string>(), Added(w, "Caption")["parentId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Change_shapes_takes_a_nested_board_by_its_name_or_by_Parent_Child_and_looks_for_the_shape_inside_it()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane", Text: "Hi"),
            new ShapeSpec("board", "Other", 600, 0, 300, 200),
            new ShapeSpec("board", "Side", 20, 20, 50, 50, Inside: "Other"),
            new ShapeSpec("text", "Title", 5, 5, 40, 20, Inside: "Side", Text: "Yo"));
        var page = w.Fake.PageNamed(w.App, "Work");
        string Said(string board) => string.Concat(Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Title"
            && page.Objects[Guid.Parse(o["parentId"]!.GetValue<string>())]["name"]!.GetValue<string>() == board)));

        await ChangeOnWork(w, new ShapeChange("Pane", "Title", Text: "Changed"), new ShapeChange("Other/Side", "Title", Text: "Also"));
        Assert.Equal(("Changed", "Also"), (Said("Pane"), Said("Side")));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Nowhere", "Title", Text: "X")));
        Assert.Contains("no board named « Nowhere »", e.Message);
    }

    [Fact]
    public async Task Change_shapes_takes_a_path_to_a_shape_and_names_the_paths_when_a_name_is_in_two_places()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Left", 0, 0, 100, 200, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Left", Text: "L"),
            new ShapeSpec("board", "Right", 200, 0, 100, 200, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Right", Text: "R"),
            new ShapeSpec("text", "Other", 5, 50, 80, 20, Inside: "Right", Text: "O"));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Window", "Title", Text: "X")));
        Assert.Contains("« Left/Title », « Right/Title »; write Parent/Shape to choose", e.Message);

        await ChangeOnWork(w, new ShapeChange("Window", "Right/Title", Text: "Changed"), new ShapeChange("Window", "Right/Ot*", Text: "Prefixed"));
        string TextAt(string name, double x) => Leaves(w.Fake.PageNamed(w.App, "Work").Objects.Values.Single(o => o["type"]!.GetValue<string>() == "text"
            && o["name"]!.GetValue<string>() == name && o["x"]!.GetValue<double>() == x))[0]!["text"]!.GetValue<string>();
        Assert.Equal(["L", "Changed", "Prefixed"], [TextAt("Title", 5), TextAt("Title", 205), TextAt("Other", 205)]);
    }

    [Fact]
    public async Task Open_exploration_strips_use_for_thumbnail_from_the_copy()
    {
        var w = new World();
        var board = w.Launcher.Objects.Values.First(o => o["name"]?.GetValue<string>() == "Main window");
        board["useForThumbnail"] = true;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "T", "Launcher", Ct);
        var copy = w.Fake.PageNamed(w.App, "T").Objects.Values.First(o => o["name"]?.GetValue<string>() == "Main window");
        Assert.Null(copy["useForThumbnail"]);
    }

    [Fact]
    public async Task Open_exploration_without_reference_makes_an_empty_page()
    {
        var w = new World();
        var text = await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Empty one", null, Ct);
        Assert.EndsWith("empty page", text);
        Assert.Empty(w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Empty one")));
    }

    [Fact]
    public async Task Open_exploration_returns_the_existing_page_on_a_second_call_without_a_write()
    {
        var w = new World();
        var open = new OpenExploration(w.Api, true);
        await open.RunAsync("Outpost Tools", TaskId, "Once", "Launcher", Ct);
        var updates = w.Fake.UpdateCount;
        var pages = w.App.Pages.Count;

        var text = await open.RunAsync("Outpost Tools", TaskId, "Once", "Launcher", Ct);

        Assert.Equal(["page « Once » · work in progress · « Outpost Tools »", "already open"], text.Split('\n'));
        Assert.Equal(updates, w.Fake.UpdateCount);
        Assert.Equal(pages, w.App.Pages.Count);
    }

    [Fact]
    public async Task Open_exploration_refuses_a_reference_page_that_is_not_in_references()
    {
        var w = new World();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "T", PageNames.WorkInProgress, Ct));
    }

    [Fact]
    public async Task Open_exploration_copies_a_work_in_progress_page_and_says_the_pages_it_searched_when_none_fits()
    {
        var w = new World();
        var open = new OpenExploration(w.Api, true);
        await open.RunAsync("Outpost Tools", TaskId, "First try", "Launcher", Ct);
        w.Fake.AddBoard(w.App, w.Fake.PageNamed(w.App, "First try"), "Extra", new Rect(900, 50, 300, 200));

        var text = await open.RunAsync("Outpost Tools", TaskId, "Second try", "First try", Ct, ["Extra"]);

        Assert.Contains("copied from « First try »", text);
        Assert.Contains("board « Extra » · 300×200 at 900,50", text);
        Assert.Contains("first free x to the right of them: 1200", text);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => open.RunAsync("Outpost Tools", TaskId, "Third", "Nowhere", Ct));
        Assert.Contains("in any section (references, work in progress, cover, archives)", e.Message);
        Assert.Contains("« First try »", e.Message);
    }

    [Fact]
    public async Task Open_exploration_refuses_a_copy_when_drawing_through_the_api_is_off()
    {
        var w = new World();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OpenExploration(w.Api, false).RunAsync("Outpost Tools", TaskId, "T", "Launcher", Ct));
    }

    [Fact]
    public async Task An_unknown_application_lists_the_application_names()
    {
        var w = new World();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OpenExploration(w.Api, true).RunAsync("Nope", TaskId, "T", null, Ct));
        Assert.Contains("« Outpost Tools »", e.Message);
    }

    [Fact]
    public async Task A_file_without_the_section_pages_is_refused()
    {
        var w = new World();
        var plain = w.Fake.AddFile(w.Project, "Plain");
        w.Fake.AddPage(plain, "Page 1");
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OpenExploration(w.Api, true).RunAsync("Plain", TaskId, "T", null, Ct));
        Assert.StartsWith("« Plain » lacks the section pages", e.Message);
        Assert.Contains("it was not made by new_application; ask the person how to arrange it.", e.Message);
    }

    [Fact]
    public async Task Draw_refuses_a_reference_page_for_the_session_and_accepts_it_for_the_manager()
    {
        var w = new World();
        var shapes = new[] { new ShapeSpec("rectangle", "Patch", 10, 10, 50, 50) };

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Launcher", shapes, Ct));
        Assert.Equal("« Launcher » is a reference page: open an exploration for the task and draw there.", e.Message);
        Assert.Equal(0, w.Fake.UpdateCount);

        var text = await new Draw(w.Api, ClientProfile.Manager).RunAsync("Outpost Tools", "Launcher", shapes, Ct);
        Assert.Equal(["drew 1 shapes on « Launcher »", "rectangle « Patch » at 10,10, 50×50",
            "« Patch » is drawn on the page, over board « Main window »; give inside to draw it in the board"], text.Split('\n'));
        Assert.Contains("Patch", w.Fake.ObjectNames(w.Launcher));
        Assert.Equal(1, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_nests_shapes_inside_a_board_drawn_in_the_same_call()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var text = await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
        [
            new ShapeSpec("board", "Card", 0, 0, 300, 200, Fill: "#112233"),
            new ShapeSpec("text", "Title", 10, 10, 200, 30, Inside: "Card", Text: "Hello", FontSize: 20),
            new ShapeSpec("rectangle", "Bar", 10, 50, 200, 10, Inside: "Card", Fill: "#FF0000"),
        ], Ct);

        Assert.StartsWith("drew 3 shapes on « Work »", text);
        var page = w.Fake.PageNamed(w.App, "Work");
        var card = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Card");
        var kids = card["shapes"]!.AsArray().Select(n => page.Objects[Guid.Parse(n!.GetValue<string>())]["name"]!.GetValue<string>());
        Assert.Equal(["Title", "Bar"], kids.ToArray());
        var title = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Title");
        Assert.Equal(card["id"]!.GetValue<string>(), title["parentId"]!.GetValue<string>());
        Assert.Equal(1, w.Fake.UpdateCount - 1);
    }

    [Fact]
    public async Task Draw_names_the_boards_when_inside_is_unknown_and_writes_nothing()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var before = w.Fake.UpdateCount;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
                [new ShapeSpec("rectangle", "R", 0, 0, 5, 5, Inside: "Ghost")], Ct));
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    private static async Task<World> WorldWithExploration()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        return w;
    }

    private static Task<string> DrawOnWork(World w, params ShapeSpec[] shapes) =>
        new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", shapes, Ct);

    private static JsonObject Added(World w, string name) =>
        w.Fake.AllChanges.Where(c => c["type"]!.GetValue<string>() == "add-obj")
            .Select(c => c["obj"]!.AsObject()).Last(o => o["name"]!.GetValue<string>() == name);

    private static JsonNode Leaf(JsonObject text) => text["content"]!["children"]![0]!["children"]![0]!["children"]![0]!;

    [Fact]
    public async Task Draw_a_rectangle_with_radius_inner_stroke_with_alpha_and_layer_opacity()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Card", 0, 0, 100, 50,
            Radius: [4, 4, 4, 4], Stroke: "#0F000000", StrokeWidth: 1, Opacity: 0.5));
        var card = Added(w, "Card");
        foreach (var r in new[] { "r1", "r2", "r3", "r4" }) Assert.Equal(4, card[r]!.GetValue<double>());
        var stroke = Assert.Single(card["strokes"]!.AsArray())!;
        Assert.Equal("#000000", stroke["strokeColor"]!.GetValue<string>());
        Assert.Equal(Math.Round(0x0F / 255.0, 3), stroke["strokeOpacity"]!.GetValue<double>());
        Assert.Equal("solid", stroke["strokeStyle"]!.GetValue<string>());
        Assert.Equal("inner", stroke["strokeAlignment"]!.GetValue<string>());
        Assert.Equal(1, stroke["strokeWidth"]!.GetValue<double>());
        Assert.Equal(0.5, card["opacity"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_a_radius_array_lands_corner_by_corner()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Top", 0, 0, 100, 50, Radius: [8, 8, 0, 0]));
        var top = Added(w, "Top");
        Assert.Equal([8, 8, 0, 0], new[] { "r1", "r2", "r3", "r4" }.Select(k => top[k]!.GetValue<double>()).ToArray());
        Assert.Null(top["opacity"]);
    }

    [Fact]
    public async Task Draw_a_fill_with_alpha_splits_into_color_and_opacity()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Glass", 0, 0, 10, 10, Fill: "#B3FFFFFF"));
        var fill = Added(w, "Glass")["fills"]![0]!;
        Assert.Equal("#FFFFFF", fill["fillColor"]!.GetValue<string>());
        Assert.Equal(Math.Round(0xB3 / 255.0, 3), fill["fillOpacity"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_an_ellipse_is_a_circle_without_corner_radii()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("ellipse", "Dot", 0, 0, 10, 10));
        var dot = Added(w, "Dot");
        Assert.Equal("circle", dot["type"]!.GetValue<string>());
        Assert.False(dot.ContainsKey("r1"));
        Assert.Equal(Draw.DefaultRectangleFill, dot["fills"]![0]!["fillColor"]!.GetValue<string>());
    }

    [Fact]
    public async Task Draw_gives_a_board_rectangle_or_ellipse_with_a_stroke_and_no_fill_no_fill_and_keeps_the_default_fill_when_neither_is_given()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Frame", 0, 0, 100, 100, Stroke: "#112233"),
            new ShapeSpec("rectangle", "Outline", 0, 0, 10, 10, Inside: "Frame", Stroke: "#112233"),
            new ShapeSpec("ellipse", "Ring", 0, 0, 10, 10, Inside: "Frame", Stroke: "#112233"),
            new ShapeSpec("rectangle", "Filled", 20, 0, 10, 10, Inside: "Frame", Stroke: "#112233", Fill: "#FF0000"),
            new ShapeSpec("rectangle", "Plain", 40, 0, 10, 10, Inside: "Frame"));
        foreach (var name in new[] { "Frame", "Outline", "Ring" })
        {
            Assert.Empty(Added(w, name)["fills"]!.AsArray());
            Assert.Single(Added(w, name)["strokes"]!.AsArray());
        }
        Assert.Equal("#FF0000", Added(w, "Filled")["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal(Draw.DefaultRectangleFill, Added(w, "Plain")["fills"]![0]!["fillColor"]!.GetValue<string>());
    }

    private sealed class Downloads(Func<string, (int Status, byte[] Bytes)> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Asked.Add(request.RequestUri!.ToString());
            var (status, bytes) = answer(request.RequestUri.ToString());
            return Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)status) { Content = new ByteArrayContent(bytes) });
        }
    }

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    [Fact]
    public async Task Draw_places_an_image_from_a_url_as_a_rectangle_with_an_image_fill_that_fills_its_box()
    {
        var w = await WorldWithExploration();
        w.Fake.Fetchable["https://img.test/a.png"] = (640, 480, "image/png");
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 300, 200),
            new ShapeSpec("image", "Photo", 10, 20, 120, 90, Inside: "Card", Url: "https://img.test/a.png", Radius: [8, 8, 8, 8], Opacity: 0.5));
        var photo = Added(w, "Photo");
        Assert.Equal("rect", photo["type"]!.GetValue<string>());
        Assert.Equal((10.0, 20.0, 120.0, 90.0), (photo["x"]!.GetValue<double>(), photo["y"]!.GetValue<double>(), photo["width"]!.GetValue<double>(), photo["height"]!.GetValue<double>()));
        var image = photo["fills"]![0]!["fillImage"]!;
        Assert.Equal((640.0, 480.0, "image/png", true), (image["width"]!.GetValue<double>(), image["height"]!.GetValue<double>(), image["mtype"]!.GetValue<string>(), image["keepAspectRatio"]!.GetValue<bool>()));
        Assert.True(Guid.TryParse(image["id"]!.GetValue<string>(), out _));
        Assert.Equal((8.0, 0.5), (photo["r1"]!.GetValue<double>(), photo["opacity"]!.GetValue<double>()));
        Assert.Empty(w.Fake.Uploads);
    }

    [Fact]
    public async Task Draw_downloads_the_image_itself_when_Penpot_cannot_fetch_it_and_refuses_the_call_when_the_url_fails()
    {
        var w = await WorldWithExploration();
        var big = new byte[PenpotApi.MaxImageBytes + 1];
        PngBytes.CopyTo(big, 0);
        var downloads = new Downloads(url => url switch
        {
            "https://img.test/ok.png" => (200, PngBytes),
            "https://img.test/page.html" => (200, "<html></html>"u8.ToArray()),
            "https://img.test/big.png" => (200, big),
            _ => (404, []),
        });
        var draw = new Draw(w.Fake.Api(downloads), ClientProfile.Session);
        await draw.RunAsync("Outpost Tools", "Work", [new ShapeSpec("image", "Photo", 0, 0, 50, 40, Url: "https://img.test/ok.png")], Ct);
        var upload = Assert.Single(w.Fake.Uploads);
        Assert.Equal(("Photo", "image/png"), (upload.Name, upload.MediaType));
        Assert.Equal(PngBytes, upload.Bytes);
        Assert.Equal("image/png", Added(w, "Photo")["fills"]![0]!["fillImage"]!["mtype"]!.GetValue<string>());

        var before = w.Fake.UpdateCount;
        foreach (var (url, why) in new[] { ("https://img.test/missing.png", "404"), ("https://img.test/page.html", "PNG, JPEG, WebP or GIF"), ("https://img.test/big.png", "over 10 MB") })
        {
            var e = await Assert.ThrowsAsync<InvalidOperationException>(() => draw.RunAsync("Outpost Tools", "Work",
                [new ShapeSpec("rectangle", "Fine", 0, 0, 5, 5), new ShapeSpec("image", "Bad", 0, 0, 50, 40, Url: url)], Ct));
            Assert.StartsWith("Nothing was drawn. « Bad »", e.Message);
            Assert.Contains(why, e.Message);
        }
        Assert.Equal(before, w.Fake.UpdateCount);
        var scheme = await Assert.ThrowsAsync<ArgumentException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("image", "Local", 0, 0, 50, 40, Url: "ftp://img.test/a.png")], Ct));
        Assert.Contains("http or https", scheme.Message);
        var fill = await Assert.ThrowsAsync<ArgumentException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("image", "Painted", 0, 0, 50, 40, Url: "https://img.test/ok.png", Fill: "#FF0000")], Ct));
        Assert.Contains("is an image", fill.Message);
    }

    [Theory]
    [InlineData(new byte[] { 127, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 0, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 10, 1, 2, 3 }, false)]
    [InlineData(new byte[] { 172, 16, 0, 1 }, false)]
    [InlineData(new byte[] { 172, 31, 255, 255 }, false)]
    [InlineData(new byte[] { 192, 168, 1, 10 }, false)]
    [InlineData(new byte[] { 169, 254, 169, 254 }, false)]
    [InlineData(new byte[] { 254, 128, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 252, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 253, 18, 52, 86, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 10, 0, 0, 1 }, false)]
    [InlineData(new byte[] { 172, 15, 0, 1 }, true)]
    [InlineData(new byte[] { 172, 32, 0, 1 }, true)]
    [InlineData(new byte[] { 192, 169, 0, 1 }, true)]
    [InlineData(new byte[] { 93, 184, 216, 34 }, true)]
    [InlineData(new byte[] { 38, 6, 71, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 17, 17 }, true)]
    public void Only_a_public_address_is_one_the_MCP_downloads_from(byte[] address, bool isPublic) =>
        Assert.Equal(isPublic, PublicAddress.IsPublic(new System.Net.IPAddress(address)));

    [Theory]
    [InlineData("http://127.0.0.1:9/a.png", "127.0.0.1")]
    [InlineData("http://localhost:9/a.png", "loopback")]
    [InlineData("http://[::1]:9/a.png", "::1")]
    [InlineData("http://0.0.0.0:9/a.png", "0.0.0.0")]
    public async Task Draw_refuses_an_image_url_that_resolves_to_a_non_public_address_as_a_faulty_shape(string url, string named)
    {
        var w = await WorldWithExploration();
        var before = w.Fake.UpdateCount;
        var draw = new Draw(w.Fake.Api(), ClientProfile.Session);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("image", "Inside", 0, 0, 50, 40, Url: url)], Ct));
        Assert.StartsWith("Nothing was drawn. « Inside »", e.Message);
        Assert.Contains("only public addresses are downloaded", e.Message);
        Assert.Contains(named, e.Message);
        Assert.Empty(w.Fake.Uploads);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_an_icon_is_a_centred_glyph_in_the_icon_font()
    {
        var w = await WorldWithExploration();
        var fontId = w.Fake.AddFont(Draw.IconFont, 400);
        await DrawOnWork(w, new ShapeSpec("icon", "Gear", 0, 0, 16, 16, Glyph: "E713"));
        var gear = Added(w, "Gear");
        Assert.Equal("text", gear["type"]!.GetValue<string>());
        var leaf = Leaf(gear);
        Assert.Equal(char.ConvertFromUtf32(0xE713), leaf["text"]!.GetValue<string>());
        Assert.Equal("custom-" + fontId, leaf["fontId"]!.GetValue<string>());
        Assert.Equal(Draw.IconFont, leaf["fontFamily"]!.GetValue<string>());
        Assert.Equal("normal-400", leaf["fontVariantId"]!.GetValue<string>());
        Assert.Equal(Draw.DefaultIconSize.ToString(), leaf["fontSize"]!.GetValue<string>());
        Assert.Equal("center", gear["content"]!["verticalAlign"]!.GetValue<string>());
        Assert.Equal("center", gear["content"]!["children"]![0]!["children"]![0]!["textAlign"]!.GetValue<string>());
    }

    [Fact]
    public async Task Change_shapes_replaces_the_glyph_of_a_drawn_icon_keeping_its_font_size_color_and_place_and_refuses_it_on_another_shape()
    {
        var w = await WorldWithExploration();
        var fontId = w.Fake.AddFont(Draw.IconFont, 400);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 200, 100),
            new ShapeSpec("icon", "Gear", 12, 14, 20, 20, Inside: "Card", Glyph: "E713", Fill: "#FF0000", FontSize: 18),
            new ShapeSpec("rectangle", "Box", 50, 50, 10, 10, Inside: "Card"));
        var before = Added(w, "Gear");
        var (x, y, size) = (before["x"]!.GetValue<double>(), before["y"]!.GetValue<double>(), Leaf(before)["fontSize"]!.GetValue<string>());

        await ChangeOnWork(w, new ShapeChange("Card", "Gear", Glyph: "E73E"));

        var gear = Named(w.Fake.PageNamed(w.App, "Work"), "Gear");
        var leaf = Leaf(gear);
        Assert.Equal(char.ConvertFromUtf32(0xE73E), leaf["text"]!.GetValue<string>());
        Assert.Equal("custom-" + fontId, leaf["fontId"]!.GetValue<string>());
        Assert.Equal((x, y, size), (gear["x"]!.GetValue<double>(), gear["y"]!.GetValue<double>(), leaf["fontSize"]!.GetValue<string>()));
        Assert.Equal("#FF0000", leaf["fills"]![0]!["fillColor"]!.GetValue<string>());

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Box", Glyph: "E73E")));
        Assert.Contains("not a component instance and not an icon", e.Message);
    }

    [Fact]
    public async Task Draw_an_icon_is_refused_when_the_team_lacks_the_icon_font_and_writes_nothing()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Other", 400);
        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("icon", "Gear", 0, 0, 16, 16, Glyph: "E713")));
        Assert.Contains(Workspace.Q(Draw.IconFont), e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_a_text_in_a_team_font_carries_font_weight_and_color()
    {
        var w = await WorldWithExploration();
        var fontId = w.Fake.AddFont("Segoe UI Variable", 600);
        await DrawOnWork(w, new ShapeSpec("text", "Label", 0, 0, 100, 20, Text: "Hi",
            Font: "segoe ui variable", FontWeight: 600, Fill: "#E4000000"));
        var leaf = Leaf(Added(w, "Label"));
        Assert.Equal("custom-" + fontId, leaf["fontId"]!.GetValue<string>());
        Assert.Equal("Segoe UI Variable", leaf["fontFamily"]!.GetValue<string>());
        Assert.Equal("normal-600", leaf["fontVariantId"]!.GetValue<string>());
        Assert.Equal("600", leaf["fontWeight"]!.GetValue<string>());
        Assert.Equal("normal", leaf["fontStyle"]!.GetValue<string>());
        Assert.Equal("#000000", leaf["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal(Math.Round(0xE4 / 255.0, 3), leaf["fills"]![0]!["fillOpacity"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_a_text_without_font_takes_segoe_ui_when_the_team_has_it_and_otherwise_keeps_the_default_font()
    {
        var w = await WorldWithExploration();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("text", "T", 0, 0, 100, 20, Text: "a", FontWeight: 600)));
        Assert.Contains("font_weight needs a font", e.Message);
        await DrawOnWork(w, new ShapeSpec("text", "Plain", 0, 0, 100, 20, Text: "a"));
        Assert.Equal("sourcesanspro", Leaf(Added(w, "Plain"))["fontFamily"]!.GetValue<string>());

        w.Fake.AddFont("Segoe UI", 400);
        w.Fake.AddFont("Segoe UI", 600);
        await DrawOnWork(w, new ShapeSpec("text", "Heavy", 0, 0, 100, 20, Text: "a", FontWeight: 600),
            new ShapeSpec("text", "Normal", 0, 0, 100, 20, Text: "a"));
        Assert.Equal("normal-600", Leaf(Added(w, "Heavy"))["fontVariantId"]!.GetValue<string>());
        Assert.Equal("Segoe UI", Leaf(Added(w, "Normal"))["fontFamily"]!.GetValue<string>());
    }

    [Fact]
    public async Task Stroke_align_sets_where_the_border_sits_in_draw_shapes_and_change_shapes_and_is_inner_by_default()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Cell", 0, 0, 10, 10, Stroke: "#000000", StrokeAlign: "outer"),
            new ShapeSpec("rectangle", "Plain", 0, 0, 10, 10, Stroke: "#000000"));
        Assert.Equal("outer", Added(w, "Cell")["strokes"]![0]!["strokeAlignment"]!.GetValue<string>());
        Assert.Equal("inner", Added(w, "Plain")["strokes"]![0]!["strokeAlignment"]!.GetValue<string>());
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 50, 50));
        await DrawOnWork(w, new ShapeSpec("rectangle", "Mid", 0, 0, 10, 10, Inside: "Card", Stroke: "#112233"));
        await ChangeOnWork(w, new ShapeChange("Card", "Mid", StrokeAlign: "center"));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal("center", Named(page, "Mid")["strokes"]![0]!["strokeAlignment"]!.GetValue<string>());
        Assert.Equal("#112233", Named(page, "Mid")["strokes"]![0]!["strokeColor"]!.GetValue<string>());
        await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w, new ShapeSpec("rectangle", "Bad", 0, 0, 5, 5, Stroke: "#000000", StrokeAlign: "around")));
        await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w, new ShapeSpec("rectangle", "NoStroke", 0, 0, 5, 5, StrokeAlign: "outer")));
    }

    [Fact]
    public async Task Draw_a_path_sends_penpot_path_content_with_q_and_a_as_curves_and_the_bounds_of_the_path()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 100, 50, 200, 200));
        await DrawOnWork(w, new ShapeSpec("path", "Mark", 10, 20, 0, 0, Inside: "Card", D: "M 0 0 L 10 0 Q 15 5 10 10 A 5 5 0 0 1 0 10 Z",
            Stroke: "#112233", StrokeWidth: 2, StrokeCap: "round"));
        var path = Added(w, "Mark");
        var content = path["content"]!.AsArray();
        Assert.Equal(["move-to", "line-to", "curve-to", "curve-to", "curve-to", "close-path"],
            content.Select(c => c!["command"]!.GetValue<string>()).ToArray());
        Assert.Equal((110.0, 70.0), (content[0]!["params"]!["x"]!.GetValue<double>(), content[0]!["params"]!["y"]!.GetValue<double>()));
        Assert.Equal(110 + 10 + 2.0 / 3 * 5, content[2]!["params"]!["c1x"]!.GetValue<double>(), 6);
        Assert.Equal(110.0, content[4]!["params"]!["x"]!.GetValue<double>(), 6);
        Assert.Equal(80.0, content[4]!["params"]!["y"]!.GetValue<double>(), 6);
        Assert.Equal(110.0, path["selrect"]!["x"]!.GetValue<double>());
        Assert.Equal(12.5, path["selrect"]!["width"]!.GetValue<double>(), 6);
        Assert.Equal(15.0, path["selrect"]!["height"]!.GetValue<double>(), 6);
        Assert.Equal("path", path["type"]!.GetValue<string>());
        Assert.Empty(path["fills"]!.AsArray());
        var stroke = path["strokes"]![0]!;
        Assert.Equal(("#112233", "center", "round", "round"), (stroke["strokeColor"]!.GetValue<string>(), stroke["strokeAlignment"]!.GetValue<string>(),
            stroke["strokeCapStart"]!.GetValue<string>(), stroke["strokeCapEnd"]!.GetValue<string>()));

        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w, new ShapeSpec("path", "Bad", 0, 0, 0, 0, D: "M 0 0 l 5 5")));
        Assert.Contains("only the absolute commands M, L, C, Q, A and Z", e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_a_text_names_the_weights_the_font_has_when_one_is_missing()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Segoe UI Variable", 400);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("text", "Label", 0, 0, 100, 20, Text: "Hi", Font: "Segoe UI Variable", FontWeight: 600)));
        Assert.Contains("400", e.Message);
        Assert.DoesNotContain(w.Fake.AllChanges, c => c["type"]!.GetValue<string>() == "add-obj" && c["obj"]!["name"]!.GetValue<string>() == "Label");
    }

    public static TheoryData<string> Refusals => new()
    {
        "radius-on-text", "stroke-width-without-stroke", "opacity-too-high", "bad-glyph",
        "text-on-icon", "opacity-on-component", "fill-on-component",
        "text-align-on-rectangle", "text-align-on-icon", "vertical-align-middle", "shadow-on-text",
        "fill-with-fill-gradient", "stroke-with-stroke-gradient", "gradient-one-stop", "gradient-offset-too-high",
        "gradient-decreasing-offsets", "three-shadows", "negative-blur",
    };

    private static GradientSpec Grad(params double[] offsets) =>
        new(0, 0, 1, 1, offsets.Select(o => new GradientStop(o, "#112233")).ToList());

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task Draw_refuses_properties_that_do_not_fit_and_writes_nothing(string which)
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont(Draw.IconFont, 400);
        var bad = which switch
        {
            "radius-on-text" => new ShapeSpec("text", "T", 0, 0, 10, 10, Text: "a", Radius: [1, 1, 1, 1]),
            "stroke-width-without-stroke" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, StrokeWidth: 2),
            "opacity-too-high" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, Opacity: 1.5),
            "bad-glyph" => new ShapeSpec("icon", "T", 0, 0, 10, 10, Glyph: "XYZ"),
            "text-on-icon" => new ShapeSpec("icon", "T", 0, 0, 10, 10, Glyph: "E713", Text: "a"),
            "opacity-on-component" => new ShapeSpec("component", "T", 0, 0, 10, 10, Component: "Button", Opacity: 0.5),
            "text-align-on-rectangle" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, TextAlign: "center"),
            "text-align-on-icon" => new ShapeSpec("icon", "T", 0, 0, 10, 10, Glyph: "E713", TextAlign: "left"),
            "vertical-align-middle" => new ShapeSpec("text", "T", 0, 0, 10, 10, Text: "a", VerticalAlign: "middle"),
            "shadow-on-text" => new ShapeSpec("text", "T", 0, 0, 10, 10, Text: "a", Shadows: [new ShadowSpec(0, 1, 2, "#000000")]),
            "fill-with-fill-gradient" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, Fill: "#000000", FillGradient: Grad(0, 1)),
            "stroke-with-stroke-gradient" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, Stroke: "#000000", StrokeGradient: Grad(0, 1)),
            "gradient-one-stop" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, FillGradient: Grad(0)),
            "gradient-offset-too-high" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, FillGradient: Grad(0, 1.5)),
            "gradient-decreasing-offsets" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, FillGradient: Grad(0.5, 0.2)),
            "three-shadows" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10,
                Shadows: [new ShadowSpec(0, 1, 2, "#000000"), new ShadowSpec(0, 1, 2, "#000000"), new ShadowSpec(0, 1, 2, "#000000")]),
            "negative-blur" => new ShapeSpec("rectangle", "T", 0, 0, 10, 10, Shadows: [new ShadowSpec(0, 1, -1, "#000000")]),
            _ => new ShapeSpec("component", "T", 0, 0, 10, 10, Component: "Button", Fill: "#000000"),
        };
        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<ArgumentException>(() =>
            DrawOnWork(w, new ShapeSpec("rectangle", "Fine", 0, 0, 5, 5), bad));
        Assert.Contains(Workspace.Q("T"), e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_text_alignment_lands_on_paragraph_and_root_and_is_absent_when_not_given()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("text", "Aligned", 0, 0, 100, 20, Text: "Hi", TextAlign: "center", VerticalAlign: "bottom"),
            new ShapeSpec("text", "Plain", 0, 0, 100, 20, Text: "Hi"));
        var aligned = Added(w, "Aligned")["content"]!;
        Assert.Equal("bottom", aligned["verticalAlign"]!.GetValue<string>());
        Assert.Equal("center", aligned["children"]![0]!["children"]![0]!["textAlign"]!.GetValue<string>());
        var plain = Added(w, "Plain")["content"]!.AsObject();
        Assert.False(plain.ContainsKey("verticalAlign"));
        Assert.False(plain["children"]![0]!["children"]![0]!.AsObject().ContainsKey("textAlign"));
    }

    [Fact]
    public async Task Draw_two_shadows_land_in_order_as_drop_shadows_with_color_and_opacity_split()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Card", 0, 0, 100, 50,
            Shadows: [new ShadowSpec(0, 2, 4, "#33000000"), new ShadowSpec(1, 8, 16, "#FF112233", 3)]));
        var shadows = Added(w, "Card")["shadow"]!.AsArray();
        Assert.Equal(2, shadows.Count);
        var (a, b) = (shadows[0]!, shadows[1]!);
        Assert.Equal("drop-shadow", a["style"]!.GetValue<string>());
        Assert.Equal([0, 2, 4, 0], new[] { "offsetX", "offsetY", "blur", "spread" }.Select(k => a[k]!.GetValue<double>()).ToArray());
        Assert.Equal("#000000", a["color"]!["color"]!.GetValue<string>());
        Assert.Equal(Math.Round(0x33 / 255.0, 3), a["color"]!["opacity"]!.GetValue<double>());
        Assert.False(a["hidden"]!.GetValue<bool>());
        Assert.True(Guid.TryParse(a["id"]!.GetValue<string>(), out _));
        Assert.Equal([1, 8, 16, 3], new[] { "offsetX", "offsetY", "blur", "spread" }.Select(k => b[k]!.GetValue<double>()).ToArray());
        Assert.Equal("#112233", b["color"]!["color"]!.GetValue<string>());
        Assert.Equal(1, b["color"]!["opacity"]!.GetValue<double>());
        Assert.NotEqual(a["id"]!.GetValue<string>(), b["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task Draw_a_fill_gradient_is_the_single_fill_with_stops_and_no_fill_color()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Sky", 0, 0, 100, 50, FillGradient: new GradientSpec(0, 0, 1, 1,
            [new GradientStop(0, "#FF0000"), new GradientStop(1, "#80000000")])));
        var fill = Assert.Single(Added(w, "Sky")["fills"]!.AsArray())!.AsObject();
        Assert.False(fill.ContainsKey("fillColor"));
        Assert.Equal(1, fill["fillOpacity"]!.GetValue<double>());
        var g = fill["fillColorGradient"]!;
        Assert.Equal("linear", g["type"]!.GetValue<string>());
        Assert.Equal([0, 0, 1, 1, 1], new[] { "startX", "startY", "endX", "endY", "width" }.Select(k => g[k]!.GetValue<double>()).ToArray());
        var stops = g["stops"]!.AsArray();
        Assert.Equal(2, stops.Count);
        Assert.Equal("#FF0000", stops[0]!["color"]!.GetValue<string>());
        Assert.Equal(1, stops[0]!["opacity"]!.GetValue<double>());
        Assert.Equal(0, stops[0]!["offset"]!.GetValue<double>());
        Assert.Equal("#000000", stops[1]!["color"]!.GetValue<string>());
        Assert.Equal(Math.Round(0x80 / 255.0, 3), stops[1]!["opacity"]!.GetValue<double>());
        Assert.Equal(1, stops[1]!["offset"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_a_stroke_gradient_is_the_single_inner_stroke_with_no_stroke_color()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Edge", 0, 0, 100, 50, StrokeWidth: 2,
            StrokeGradient: new GradientSpec(0.5, 1, 0.5, 0.906,
                [new GradientStop(0.33, "#29000000"), new GradientStop(1.0, "#0F000000")])));
        var stroke = Assert.Single(Added(w, "Edge")["strokes"]!.AsArray())!.AsObject();
        Assert.False(stroke.ContainsKey("strokeColor"));
        Assert.Equal("inner", stroke["strokeAlignment"]!.GetValue<string>());
        Assert.Equal("solid", stroke["strokeStyle"]!.GetValue<string>());
        Assert.Equal(2, stroke["strokeWidth"]!.GetValue<double>());
        Assert.Equal(1, stroke["strokeOpacity"]!.GetValue<double>());
        var g = stroke["strokeColorGradient"]!;
        Assert.Equal(0.906, g["endY"]!.GetValue<double>());
        Assert.Equal(1, g["startY"]!.GetValue<double>());
        var stops = g["stops"]!.AsArray();
        Assert.Equal(0.33, stops[0]!["offset"]!.GetValue<double>());
        Assert.Equal(Math.Round(0x29 / 255.0, 3), stops[0]!["opacity"]!.GetValue<double>());
        Assert.Equal(Math.Round(0x0F / 255.0, 3), stops[1]!["opacity"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_shapes_called_through_the_catalog_parses_a_fill_gradient_and_a_shadow()
    {
        var w = await WorldWithExploration();
        var tool = PenpotMcp.Tools.ToolCatalog.Build(ClientProfile.Session,
            new PenpotMcp.Tools.ToolContext(w.Api, new NotProvenBoardImages(), true, false)).Single(t => t.Name == "draw_shapes");
        var args = JsonNode.Parse("""
            {"application":"Outpost Tools","page":"Work","shapes":[{"kind":"rectangle","name":"Json","x":0,"y":0,"width":10,"height":10,
             "fill_gradient":{"from":[0,0],"to":[0,1],"stops":[{"offset":0,"color":"#FFFFFF"},{"offset":1,"color":"#000000"}]},
             "shadow":[{"x":0,"y":2,"blur":4,"color":"#33000000"}]}]}
            """)!.AsObject();
        await tool.Handler(args, Ct);
        var json = Added(w, "Json");
        Assert.Equal("linear", json["fills"]![0]!["fillColorGradient"]!["type"]!.GetValue<string>());
        Assert.Equal(4, json["shadow"]![0]!["blur"]!.GetValue<double>());
    }

    [Fact]
    public async Task Draw_shapes_called_through_the_catalog_takes_text_and_texts_lists_at_the_shape_level_with_repeat_and_says_repeat_is_needed_without_it()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Accent", new Rect(0, 0, 120, 32));
        w.Fake.AddTextToComponent(w.Design, "Accent", "Label", "Réglages", new Rect(32, 8, 80, 16));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var tool = PenpotMcp.Tools.ToolCatalog.Build(ClientProfile.Session,
            new PenpotMcp.Tools.ToolContext(w.Api, new NotProvenBoardImages(), true, false)).Single(t => t.Name == "draw_shapes");
        await tool.Handler(JsonNode.Parse("""
            {"application":"Outpost Tools","page":"Work","shapes":[{"kind":"component","name":"Item","x":0,"y":0,"component":"Accent",
             "repeat":{"count":2,"dy":40},"text":["A","B"]},
             {"kind":"component","name":"Other","x":200,"y":0,"component":"Accent","repeat":{"count":2,"dy":40},"texts":[{"Label":"C"},{"Label":"D"}]}]}
            """)!.AsObject(), Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        var labels = new[] { "Item", "Item 2", "Other", "Other 2" }.Select(n =>
            Runs(page.Objects.Values.Single(o => o["parentId"]?.GetValue<string>() == Named(page, n)["id"]!.GetValue<string>() && Runs(o).Any())).Single());
        Assert.Equal(["A", "B", "C", "D"], labels);

        var e = await Assert.ThrowsAsync<ArgumentException>(() => tool.Handler(JsonNode.Parse("""
            {"application":"Outpost Tools","page":"Work","shapes":[{"kind":"component","name":"Lone","x":0,"y":300,"component":"Accent","text":["A","B"]}]}
            """)!.AsObject(), Ct));
        Assert.Contains("a list per copy needs repeat", e.Message);
    }

    [Fact]
    public async Task Draw_places_a_component_instance_from_the_linked_library()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var text = await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Go", 40, 50, 0, 0, Component: "Button")], Ct);
        Assert.EndsWith("component « Go » at 40,50, 120×40", text);
        var go = w.Fake.PageNamed(w.App, "Work").Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Go");
        Assert.Equal(40, go["x"]!.GetValue<double>());
        Assert.Equal(w.Design.Id.ToString(), go["componentFile"]!.GetValue<string>());
        Assert.True(go["componentRoot"]!.GetValue<bool>());
    }

    private static JsonObject Named(FakePenpot.FakePage page, string name) =>
        page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == name);

    private static IEnumerable<string> Runs(JsonObject text)
    {
        var found = new List<string>();
        void Walk(JsonNode? n)
        {
            if (n is not JsonObject o) return;
            if (o["text"] is JsonValue v && o["children"] is null) found.Add(v.GetValue<string>());
            if (o["children"] is JsonArray kids) foreach (var k in kids) Walk(k);
        }
        Walk(text["content"]);
        return found;
    }

    [Fact]
    public async Task Draw_places_shapes_inside_a_board_from_the_board_origin()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);
        await draw.RunAsync("Outpost Tools", "Work", [new ShapeSpec("board", "Card", 100, 50, 300, 200)], Ct);
        var text = await draw.RunAsync("Outpost Tools", "Work",
        [
            new ShapeSpec("rectangle", "Bar", 10, 20, 200, 10, Inside: "Card"),
            new ShapeSpec("board", "Inner", 40, 40, 100, 100, Inside: "Card"),
            new ShapeSpec("rectangle", "Dot", 5, 5, 10, 10, Inside: "Inner"),
        ], Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal((110.0, 70.0), (Named(page, "Bar")["x"]!.GetValue<double>(), Named(page, "Bar")["y"]!.GetValue<double>()));
        Assert.Equal((145.0, 95.0), (Named(page, "Dot")["x"]!.GetValue<double>(), Named(page, "Dot")["y"]!.GetValue<double>()));
        Assert.Contains("rectangle « Bar » at 10,20 in « Card », 200×10", text);
    }

    [Fact]
    public async Task Draw_names_every_faulty_shape_at_once_and_draws_nothing()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var updates = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<ArgumentException>(() => new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
        [
            new ShapeSpec("rectangle", "Good", 0, 0, 10, 10),
            new ShapeSpec("text", "Empty", 0, 0, 10, 10),
            new ShapeSpec("rectangle", "Flat", 0, 0, 10, 0),
        ], Ct));
        Assert.StartsWith("Nothing was drawn; 2 shapes need a fix:", e.Message);
        Assert.Contains("« Empty »", e.Message);
        Assert.Contains("« Flat »", e.Message);
        Assert.Equal(updates, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_a_component_with_text_and_width_replaces_its_label_and_widens_it_marked_touched()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Accent", new Rect(0, 0, 120, 32));
        w.Fake.AddTextToComponent(w.Design, "Accent", "Icon", "", new Rect(8, 8, 16, 16));
        w.Fake.AddTextToComponent(w.Design, "Accent", "Label", "Réglages", new Rect(32, 8, 80, 16));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);

        var text = await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Add", 0, 0, 180, 32, Component: "Accent", Text: "Ajouter un dossier", Glyph: "E8F4")], Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        var root = Named(page, "Add");
        var kids = page.Objects.Values.Where(o => o["parentId"]?.GetValue<string>() == root["id"]!.GetValue<string>()).ToList();
        var label = kids.Single(k => Runs(k).SequenceEqual(["Ajouter un dossier"]));
        Assert.Contains("content-group", label["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Equal(140, label["width"]!.GetValue<double>());
        Assert.Contains(kids, k => Runs(k).SequenceEqual([""]));
        Assert.Equal(180, root["width"]!.GetValue<double>());
        Assert.EndsWith("component « Add » at 0,0, label « Ajouter un dossier », icon U+E8F4, 180×32", text);
    }

    private static World WorldWithInfoBar()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "InfoBar", new Rect(0, 0, 560, 48));
        w.Fake.AddTextToComponent(w.Design, "InfoBar", "Titre", "Titre", new Rect(40, 14, 40, 20));
        w.Fake.AddTextToComponent(w.Design, "InfoBar", "Message", "Message de l'InfoBar.", new Rect(90, 14, 300, 20));
        w.Design.Components.Values.Single(c => c["name"]!.GetValue<string>() == "InfoBar")["annotation"] = "InfoBar";
        return w;
    }

    private static World WorldWithPanel()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Panel", new Rect(0, 0, 200, 100));
        var main = Guid.Parse(w.Design.Components.Values.Single(c => c["name"]!.GetValue<string>() == "Panel")["mainInstanceId"]!.GetValue<string>());
        w.Fake.AddRectangle(w.Design.Pages[0], "Fond", new Rect(0, 0, 200, 100), main);
        w.Fake.AddTextToComponent(w.Design, "Panel", "Titre", "Titre", new Rect(10, 10, 100, 20));
        w.Fake.AddTextToComponent(w.Design, "Panel", "Fermer", "", new Rect(170, 10, 20, 20));
        w.Fake.AddTextToComponent(w.Design, "Panel", "Pied", "Pied", new Rect(10, 70, 180, 20));
        return w;
    }

    [Fact]
    public async Task Draw_resizes_any_component_stretching_what_spans_it_and_keeping_the_distance_to_the_nearest_edge_and_says_a_size_it_cannot_draw()
    {
        var w = WorldWithPanel();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var text = await DrawOnWork(w, new ShapeSpec("component", "Big", 100, 200, 300, 150, Component: "Panel"));
        Assert.EndsWith("300×150", text);
        Assert.DoesNotContain("asked", text);
        (double X, double Y, double W, double H) Box(string name) => (Added(w, name)["x"]!.GetValue<double>(), Added(w, name)["y"]!.GetValue<double>(),
            Added(w, name)["width"]!.GetValue<double>(), Added(w, name)["height"]!.GetValue<double>());
        Assert.Equal((100, 200, 300, 150), Box("Big"));
        Assert.Equal((100, 200, 300, 150), Box("Fond"));
        Assert.Equal((110, 210, 200, 20), Box("Titre"));
        Assert.Equal((370, 210, 20, 20), Box("Fermer"));
        Assert.Equal((160, 320, 180, 20), Box("Pied"));
        Assert.Contains("geometry-group", Added(w, "Fond")["touched"]!.AsArray().Select(t => t!.GetValue<string>()));

        text = await DrawOnWork(w, new ShapeSpec("component", "Small", 0, 0, 50, 0, Component: "Panel"));
        Assert.EndsWith("180×100 (asked 50×100: its shapes do not fit smaller; « Pied » sets the width: hide or narrow it first)", text);
    }

    [Fact]
    public async Task Change_shapes_resizes_an_instance_with_its_shapes_and_says_the_size_it_could_draw()
    {
        var w = WorldWithPanel();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 400),
            new ShapeSpec("component", "Box", 10, 10, 0, 0, Inside: "Card", Component: "Panel"));
        var page = w.Fake.PageNamed(w.App, "Work");

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Box", Width: 300, Height: 150));
        Assert.Contains("size 300×150", text);
        Assert.DoesNotContain("asked", text);
        Assert.Equal((300.0, 150.0), (Named(page, "Fond")["width"]!.GetValue<double>(), Named(page, "Fond")["height"]!.GetValue<double>()));
        Assert.Equal((280.0, 20.0), (Named(page, "Fermer")["x"]!.GetValue<double>(), Named(page, "Fermer")["y"]!.GetValue<double>()));
        Assert.Equal(130.0, Named(page, "Pied")["y"]!.GetValue<double>());
        Assert.Equal(200.0, Named(page, "Titre")["width"]!.GetValue<double>());
        Assert.Contains("geometry-group", Named(page, "Fond")["touched"]!.AsArray().Select(t => t!.GetValue<string>()));

        text = await ChangeOnWork(w, new ShapeChange("Card", "Box", X: 50, Width: 20));
        Assert.Contains("at 50,10 size 180×150 (asked 20×150: its shapes do not fit smaller; « Pied » sets the width: hide or narrow it first)", text);
        Assert.Equal(50.0 + 180 - 10 - 20, Named(page, "Fermer")["x"]!.GetValue<double>());
        Assert.Equal(60.0, Named(page, "Titre")["x"]!.GetValue<double>());
    }

    [Fact]
    public async Task A_shape_centered_on_the_component_stays_centered_when_the_component_is_resized_and_one_off_center_keeps_its_edge()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Separator", new Rect(0, 0, 100, 10));
        var main = Guid.Parse(w.Design.Components.Values.Single(c => c["name"]!.GetValue<string>() == "Separator")["mainInstanceId"]!.GetValue<string>());
        w.Fake.AddRectangle(w.Design.Pages[0], "Grip", new Rect(46, 2, 8, 6), main);
        w.Fake.AddRectangle(w.Design.Pages[0], "Mark", new Rect(10, 2, 8, 6), main);
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);

        await DrawOnWork(w, new ShapeSpec("component", "Wide", 0, 0, 300, 30, Component: "Separator"));

        Assert.Equal((146.0, 12.0), (Added(w, "Grip")["x"]!.GetValue<double>(), Added(w, "Grip")["y"]!.GetValue<double>()));
        Assert.Equal(10.0, Added(w, "Mark")["x"]!.GetValue<double>());

        await ChangeOnWork(w, new ShapeChange("Wide", Width: 200));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(96.0, Named(page, "Grip")["x"]!.GetValue<double>());
        Assert.Equal(10.0, Named(page, "Mark")["x"]!.GetValue<double>());
    }

    [Fact]
    public async Task Find_designs_lists_the_icon_of_a_component_and_draw_shapes_says_how_to_change_it_and_that_a_fault_refuses_the_call()
    {
        var w = WorldWithInfoBar();
        w.Fake.AddTextToComponent(w.Design, "InfoBar", "Icone", "", new Rect(10, 14, 20, 20));
        Assert.Contains("component « InfoBar » · texts « Titre », « Message » · icon E700 · note « InfoBar »", await new FindDesigns(w.Api).RunAsync("infobar", Ct));
        var draw = PenpotMcp.Tools.ToolCatalog.Build(ClientProfile.Session,
            new PenpotMcp.Tools.ToolContext(w.Api, new NotProvenBoardImages(), true, false)).Single(t => t.Name == "draw_shapes");
        Assert.Contains("find_designs lists each component's texts and its icon", draw.Description);
        Assert.Contains("glyph to change its icon (glyph \"\" hides it) and texts", draw.Description);
        Assert.Contains("One faulty shape refuses the whole call", draw.Description);
    }

    [Fact]
    public async Task Draw_a_component_with_texts_sets_each_text_by_its_name_and_names_them_when_one_is_unknown()
    {
        var w = WorldWithInfoBar();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);
        await draw.RunAsync("Outpost Tools", "Work", [new ShapeSpec("component", "Erreur", 0, 0, 0, 0, Component: "InfoBar",
            Texts: new Dictionary<string, string> { ["Titre"] = "Erreur", ["Message"] = "Le dossier n'a pas pu être ajouté." })], Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        var root = Named(page, "Erreur");
        var kids = page.Objects.Values.Where(o => o["parentId"]?.GetValue<string>() == root["id"]!.GetValue<string>()).ToList();
        Assert.Equal(["Erreur"], Runs(kids.Single(k => k["name"]!.GetValue<string>() == "Titre")));
        Assert.Equal(["Le dossier n'a pas pu être ajouté."], Runs(kids.Single(k => k["name"]!.GetValue<string>() == "Message")));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Autre", 0, 100, 0, 0, Component: "InfoBar", Texts: new Dictionary<string, string> { ["Corps"] = "x" })], Ct));
        Assert.Contains("no text named « Corps ». Its texts: « Titre », « Message ».", e.Message);
    }

    [Fact]
    public async Task Find_designs_lists_the_texts_of_nested_instances_as_Inner_Text_and_texts_of_draw_and_change_take_them()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Dialogue", new Rect(0, 0, 400, 200));
        w.Fake.AddTextToComponent(w.Design, "Dialogue", "Titre", "Titre", new Rect(10, 10, 100, 20));
        w.Fake.AddNestedInstance(w.Design, "Dialogue", "Primary", new Rect(200, 150, 90, 32), "Label", "Primary", new Rect(210, 156, 70, 20));
        w.Fake.AddNestedInstance(w.Design, "Dialogue", "Secondary", new Rect(300, 150, 90, 32), "Label", "Secondary", new Rect(310, 156, 70, 20));
        Assert.Contains("component « Dialogue » · texts « Titre », « Primary/Label », « Secondary/Label »", await new FindDesigns(w.Api).RunAsync("dialogue", Ct));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);

        await DrawOnWork(w, new ShapeSpec("component", "Confirm", 0, 0, 0, 0, Component: "Dialogue",
            Texts: new Dictionary<string, string> { ["Primary/Label"] = "Save", ["Secondary/Label"] = "Cancel" }));

        var page = w.Fake.PageNamed(w.App, "Work");
        string LabelIn(string box) => Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Label"
            && o["parentId"]!.GetValue<string>() == Named(page, box)["id"]!.GetValue<string>())).Single();
        Assert.Equal(("Save", "Cancel"), (LabelIn("Primary"), LabelIn("Secondary")));

        await ChangeOnWork(w, new ShapeChange("Confirm", Texts: new Dictionary<string, string> { ["Secondary/Label"] = "Later" }));
        Assert.Equal(("Save", "Later"), (LabelIn("Primary"), LabelIn("Secondary")));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ChangeOnWork(w, new ShapeChange("Confirm", Texts: new Dictionary<string, string> { ["Third/Label"] = "x" })));
        Assert.Contains("« Titre », « Primary/Label », « Secondary/Label »", e.Message);
    }

    [Fact]
    public async Task Glyph_empty_hides_the_icon_of_an_instance_as_text_empty_hides_its_label_and_a_glyph_shows_it_again()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Chip", new Rect(0, 0, 120, 32));
        w.Fake.AddTextToComponent(w.Design, "Chip", "Icon", "", new Rect(8, 8, 16, 16));
        w.Fake.AddTextToComponent(w.Design, "Chip", "Label", "Réglages", new Rect(32, 8, 80, 16));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);

        var said = await DrawOnWork(w, new ShapeSpec("component", "Chip A", 0, 0, 0, 0, Component: "Chip", Glyph: ""));

        var page = w.Fake.PageNamed(w.App, "Work");
        JsonObject Icon() => page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Icon" && o["parentId"]!.GetValue<string>() == Named(page, "Chip A")["id"]!.GetValue<string>());
        Assert.True(Icon()["hidden"]!.GetValue<bool>());
        Assert.Contains("icon hidden", said);
        Assert.Equal([""], Runs(Icon()));

        await ChangeOnWork(w, new ShapeChange("Chip A", Glyph: "E713"));
        Assert.Null(Icon()["hidden"]);
        Assert.Equal([""], Runs(Icon()));
        var again = await ChangeOnWork(w, new ShapeChange("Chip A", Glyph: ""));
        Assert.True(Icon()["hidden"]!.GetValue<bool>());
        Assert.Contains("icon hidden", again);
        Assert.Contains("visibility-group", Icon()["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
    }

    [Fact]
    public async Task Change_shapes_sets_the_text_align_of_a_text_and_keeps_it_through_a_rewrite_as_runs()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 300, 100),
            new ShapeSpec("text", "Title", 0, 0, 200, 20, Inside: "Card", Text: "Hello", TextAlign: "left"));
        var page = w.Fake.PageNamed(w.App, "Work");
        string Align() => Named(page, "Title")["content"]!["children"]![0]!["children"]![0]!["textAlign"]!.GetValue<string>();

        var said = await ChangeOnWork(w, new ShapeChange("Card", "Title", TextAlign: "justify"));
        Assert.Equal("justify", Align());
        Assert.Contains("text align justify", said);
        await ChangeOnWork(w, new ShapeChange("Card", "Title", Runs: [new RunSpec("Hello "), new RunSpec("again", Fill: "#FF0000")]));
        Assert.Equal("justify", Align());
        await ChangeOnWork(w, new ShapeChange("Card", "Title", TextAlign: "center", Runs: [new RunSpec("Hello")]));
        Assert.Equal("center", Align());
        var e = await Assert.ThrowsAsync<ArgumentException>(() => ChangeOnWork(w, new ShapeChange("Card", "Title", TextAlign: "middle")));
        Assert.Contains("use left, center, right or justify", e.Message);
        var notText = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", TextAlign: "right")));
        Assert.Contains("is not a text", notText.Message);
    }

    [Fact]
    public async Task Draw_says_a_shape_drawn_at_page_level_over_a_board_and_change_shapes_without_board_reaches_it()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200));

        var text = await DrawOnWork(w,
            new ShapeSpec("rectangle", "Stray", 10, 10, 50, 50),
            new ShapeSpec("rectangle", "Far", 500, 500, 20, 20),
            new ShapeSpec("rectangle", "Fine", 20, 20, 10, 10, Inside: "Card"));
        Assert.Contains("« Stray » is drawn on the page, over board « Card »; give inside to draw it in the board", text);
        Assert.DoesNotContain("« Far » is drawn", text);
        Assert.DoesNotContain("« Fine » is drawn", text);

        var page = w.Fake.PageNamed(w.App, "Work");
        var moved = await ChangeOnWork(w, new ShapeChange("", "Stray", Dx: 100, Name: "Moved"));
        Assert.Equal(110.0, Named(page, "Moved")["x"]!.GetValue<double>());
        Assert.Contains("in the page", moved);
        await ChangeOnWork(w, new ShapeChange("", "Moved", Hidden: true));
        Assert.True(Named(page, "Moved")["hidden"]!.GetValue<bool>());
        var inside = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("", "Fine", Hidden: true)));
        Assert.Contains("no shape named « Fine » in the page", inside.Message);
        var bare = await Assert.ThrowsAsync<ArgumentException>(() => ChangeOnWork(w, new ShapeChange("", Hidden: true)));
        Assert.Contains("give board, or the name of a shape drawn at page level", bare.Message);
    }

    [Fact]
    public async Task Change_shapes_counts_x_and_y_of_a_shape_inside_an_instance_from_the_instance_corner_and_says_the_frame()
    {
        var w = WorldWithPanel();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 100, 100, 600, 300),
            new ShapeSpec("component", "Box", 40, 30, 0, 0, Inside: "Card", Component: "Panel"));
        var page = w.Fake.PageNamed(w.App, "Work");

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Box/Pied", X: 25, Y: 60));

        Assert.Equal((165.0, 190.0), (Named(page, "Pied")["x"]!.GetValue<double>(), Named(page, "Pied")["y"]!.GetValue<double>()));
        Assert.Contains("« Pied » in « Card »: at 25,60 in « Box » size", text);
        var direct = await ChangeOnWork(w, new ShapeChange("Card", "Box", Dx: 5));
        Assert.DoesNotContain("in « Card » size", direct);
        Assert.Contains("x and y of a shape inside an instance (Instance/Shape) count from the instance's corner",
            PenpotMcp.Tools.ToolCatalog.Build(ClientProfile.Session, new PenpotMcp.Tools.ToolContext(w.Api, new NotProvenBoardImages(), true, false))
                .Single(t => t.Name == "change_shapes").Description);
    }

    [Fact]
    public async Task Draw_a_component_without_width_and_height_keeps_its_own_size_and_a_bare_one_takes_any_size()
    {
        var w = await WorldWithExploration();
        var text = await DrawOnWork(w, new ShapeSpec("component", "Go", 10, 20, 0, 0, Component: "Button"));
        Assert.Equal(120, Named(w.Fake.PageNamed(w.App, "Work"), "Go")["width"]!.GetValue<double>());
        Assert.EndsWith("120×40", text);
        text = await DrawOnWork(w, new ShapeSpec("component", "Wide", 0, 0, 300, 90, Component: "Button"));
        Assert.EndsWith("300×90", text);
        Assert.Equal((300.0, 90.0), (Named(w.Fake.PageNamed(w.App, "Work"), "Wide")["width"]!.GetValue<double>(), Named(w.Fake.PageNamed(w.App, "Work"), "Wide")["height"]!.GetValue<double>()));

        var call = (JsonObject)JsonNode.Parse("""{"application":"Outpost Tools","page":"Work","shapes":[{"kind":"component","name":"Via","x":0,"y":0,"component":"Button"}]}""")!;
        var tool = PenpotMcp.Tools.ToolCatalog.Build(ClientProfile.Session,
            new PenpotMcp.Tools.ToolContext(w.Api, new NotProvenBoardImages(), true, false)).Single(t => t.Name == "draw_shapes");
        await tool.Handler(call, Ct);
        Assert.Equal(40, Named(w.Fake.PageNamed(w.App, "Work"), "Via")["height"]!.GetValue<double>());
        var rect = (JsonObject)JsonNode.Parse("""{"application":"Outpost Tools","page":"Work","shapes":[{"kind":"rectangle","name":"R","x":0,"y":0}]}""")!;
        await Assert.ThrowsAsync<ArgumentException>(() => tool.Handler(rect, Ct));
    }

    private static List<string> Stack(World w, string board)
    {
        var page = w.Fake.PageNamed(w.App, "Work");
        return Named(page, board)["shapes"]!.AsArray().Select(k => page.Objects[Guid.Parse(k!.GetValue<string>())]["name"]!.GetValue<string>()).ToList();
    }

    [Fact]
    public async Task Draw_behind_inserts_the_shape_just_under_a_sibling_and_change_shapes_order_moves_it_to_the_front_or_back()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 200, 100),
            new ShapeSpec("rectangle", "Back", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Icon", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Top", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Bg", 0, 0, 200, 100, Inside: "Card", Behind: "Icon"));
        Assert.Equal(["Back", "Bg", "Icon", "Top"], Stack(w, "Card"));

        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("rectangle", "Lost", 0, 0, 5, 5, Inside: "Card", Behind: "Nothing")));
        Assert.Contains("no shape named « Nothing » to go behind", e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Icon", Order: "back"));
        Assert.Equal(["Icon", "Back", "Bg", "Top"], Stack(w, "Card"));
        Assert.Contains("to the back", text);
        await ChangeOnWork(w, new ShapeChange("Card", "Back", Order: "front"));
        Assert.Equal(["Icon", "Bg", "Top", "Back"], Stack(w, "Card"));
        await Assert.ThrowsAsync<ArgumentException>(() => ChangeOnWork(w, new ShapeChange("Card", "Back", Order: "up")));
    }

    [Fact]
    public async Task Find_designs_gives_a_component_its_texts_and_note_and_an_application_its_design_system_and_pages()
    {
        var w = WorldWithInfoBar();
        var text = await new FindDesigns(w.Api).RunAsync("infobar", Ct);
        Assert.Contains("component « InfoBar » · texts « Titre », « Message » · note « InfoBar » · « Design System »", text);

        text = await new FindDesigns(w.Api).RunAsync("outpost", Ct);
        Assert.Contains("application « Outpost Tools » · design system « Design System » · project « Deckle »", text);
        Assert.Contains("page « Launcher » · references · « Outpost Tools »", text);
        Assert.Contains("component « Button » · no note · « Design System »", await new FindDesigns(w.Api).RunAsync("button", Ct));
    }

    [Fact]
    public async Task Put_in_reference_names_a_new_reference_and_keeps_only_the_boards_approved()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Long task title", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);
        await draw.RunAsync("Outpost Tools", "Long task title",
            [new ShapeSpec("board", "Window", 0, 0, 100, 100), new ShapeSpec("board", "Window v2", 200, 0, 100, 100)], Ct);

        var text = await new PutInReference(w.Api).RunAsync("Outpost Tools", "Long task title", "Fenêtre", ["Window v2"], Ct);

        Assert.StartsWith("reference « Fenêtre » added", text);
        var reference = w.Fake.PageNamed(w.App, "Fenêtre");
        Assert.Equal(["Window v2"], w.Fake.ObjectNames(reference).ToArray());
        var layout = new FileLayout(w.App.Pages.Select(p => new PageInfo(p.Id, p.Name)).ToList());
        Assert.Contains(layout.PagesIn(Section.References), p => p.Name == "Fenêtre");
        Assert.Contains(layout.PagesIn(Section.Archives), p => p.Name == "Long task title");
    }

    [Fact]
    public async Task Change_shapes_sets_a_text_a_color_and_hides_a_shape_in_place_and_marks_an_instance_touched()
    {
        var w = WorldWithInfoBar();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
        [
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Title", 10, 10, 200, 30, Inside: "Card", Text: "Old"),
            new ShapeSpec("rectangle", "Bar", 10, 50, 200, 10, Inside: "Card", Fill: "#FF0000"),
            new ShapeSpec("component", "Info", 10, 80, 0, 0, Inside: "Card", Component: "InfoBar"),
        ], Ct);
        var updates = w.Fake.UpdateCount;

        var text = await new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
        [
            new ShapeChange("Card", "Title", Text: "New", Fill: "#0067C0"),
            new ShapeChange("Card", "Bar", Hidden: true),
            new ShapeChange("Card", "Message", Text: "Autre message"),
        ], Ct);

        Assert.Equal(updates + 1, w.Fake.UpdateCount);
        var page = w.Fake.PageNamed(w.App, "Work");
        var title = Named(page, "Title");
        Assert.Equal(["New"], Runs(title));
        Assert.Contains("#0067C0", title["content"]!.ToJsonString());
        Assert.True(Named(page, "Bar")["hidden"]!.GetValue<bool>());
        var message = Named(page, "Message");
        Assert.Equal(["Autre message"], Runs(message));
        Assert.Contains("content-group", message["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.StartsWith("changed 3 shapes on « Work »", text);
        Assert.DoesNotContain(w.Fake.AllChanges, c => c["type"]!.GetValue<string>().StartsWith("del-"));
    }

    [Fact]
    public async Task Change_shapes_wildcard_skips_shapes_inside_an_instance_and_hidden_shapes_unless_it_shows_them()
    {
        var w = WorldWithInfoBar();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Info", 10, 10, 0, 0, Inside: "Card", Component: "InfoBar"),
            new ShapeSpec("text", "Message note", 10, 80, 200, 20, Inside: "Card", Text: "note"),
            new ShapeSpec("text", "Message old", 10, 120, 200, 20, Inside: "Card", Text: "old"));
        await ChangeOnWork(w, new ShapeChange("Card", "Message old", Hidden: true));
        var page = w.Fake.PageNamed(w.App, "Work");
        string Said(string name) => string.Concat(Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == name && o["type"]!.GetValue<string>() == "text")));

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Message*", Text: "X"));
        Assert.Equal(("X", "Message de l'InfoBar.", "old"), (Said("Message note"), Said("Message"), Said("Message old")));
        Assert.StartsWith("changed 1 shapes", text);

        await ChangeOnWork(w, new ShapeChange("Card", "Message*", Hidden: false));
        Assert.Null(Named(page, "Message old")["hidden"]);
        Assert.StartsWith("changed 1 shapes", await ChangeOnWork(w, new ShapeChange("Card", "Inf*", Opacity: 0.5)));
        Assert.Equal(0.5, Named(page, "Info")["opacity"]!.GetValue<double>());
    }

    [Fact]
    public async Task Change_shapes_names_what_exists_when_a_board_or_shape_is_unknown_and_changes_nothing()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("board", "Card", 0, 0, 400, 200), new ShapeSpec("rectangle", "Bar", 10, 50, 200, 10, Inside: "Card")], Ct);
        var updates = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeChange("Cart", "Bar", Hidden: true), new ShapeChange("Card", "Baz", Fill: "#000000"), new ShapeChange("Card", "Bar", Text: "x")], Ct));
        Assert.StartsWith("Nothing was changed; 3 changes need a fix:", e.Message);
        Assert.Contains("Boards: « Card »", e.Message);
        Assert.Contains("Shapes: « Bar »", e.Message);
        Assert.Contains("is not a text", e.Message);
        Assert.Equal(updates, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_replace_hides_and_renames_the_board_of_that_name_and_show_leaves_it_out()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);
        await draw.RunAsync("Outpost Tools", "Work", [new ShapeSpec("board", "Screen", 0, 0, 100, 100)], Ct);
        var text = await draw.RunAsync("Outpost Tools", "Work", [new ShapeSpec("board", "Screen", 0, 0, 120, 100, Replace: true)], Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        var boards = page.Objects.Values.Where(o => o["type"]?.GetValue<string>() == "frame" && o["id"]!.GetValue<string>() != Shapes.Root.ToString()).ToList();
        Assert.Equal(2, boards.Count);
        var old = boards.Single(b => b["hidden"]?.GetValue<bool>() == true);
        Assert.StartsWith("Screen (replaced ", old["name"]!.GetValue<string>());
        Assert.Contains("already there: hidden and renamed", text);
        var file = await w.Api.GetFileAsync(w.App.Id, Ct);
        Assert.Equal(["Screen"], Workspace.TopBoards(file, page.Id).Select(b => b.Name).ToArray());
        Assert.DoesNotContain(w.Fake.AllChanges, c => c["type"]!.GetValue<string>().StartsWith("del-"));
    }

    private sealed class DesignWorld
    {
        public World W { get; } = new();
        public FakePenpot.FakePage Page { get; }
        public Guid Board { get; }
        public Guid Child { get; }

        public DesignWorld(string boardName = "Button / Accent")
        {
            var fake = W.Fake;
            var system = fake.AddApplication(W.Project, "WinUI");
            system.IsShared = true;
            System = system;
            Page = fake.AddPageAfter(system, PageNames.References, "Composants");
            Board = fake.AddBoard(system, Page, boardName, new Rect(0, 0, 120, 40));
            Child = fake.AddRectangle(Page, "Fond", new Rect(0, 0, 120, 40), Board);
            W.App.Libraries.Add(system.Id);
        }

        public FakePenpot.FakeFile System { get; }
    }

    private static IEnumerable<JsonObject> Changes(FakePenpot fake, string type) =>
        fake.AllChanges.Where(c => c["type"]!.GetValue<string>() == type);

    private static JsonNode? SetVal(JsonObject modObj, string attr) =>
        modObj["operations"]!.AsArray().Single(o => o!["attr"]!.GetValue<string>() == attr)!["val"];

    [Fact]
    public async Task Make_component_adds_the_component_and_marks_the_board_and_its_children()
    {
        var d = new DesignWorld();
        var text = await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct);

        Assert.Equal("component « Button / Accent » made from board « Button / Accent » on « Composants »", text);
        var add = Changes(d.W.Fake, "add-component").Single();
        Assert.Equal("Accent", add["name"]!.GetValue<string>());
        Assert.Equal("Button", add["path"]!.GetValue<string>());
        Assert.Equal(d.Board.ToString(), add["mainInstanceId"]!.GetValue<string>());
        Assert.Equal(d.Page.Id.ToString(), add["mainInstancePage"]!.GetValue<string>());

        var onBoard = Changes(d.W.Fake, "mod-obj").Single(c => c["id"]!.GetValue<string>() == d.Board.ToString());
        Assert.Equal(d.System.Id.ToString(), SetVal(onBoard, "component-file")!.GetValue<string>());
        Assert.True(SetVal(onBoard, "component-root")!.GetValue<bool>());
        Assert.True(SetVal(onBoard, "main-instance")!.GetValue<bool>());
        Assert.Equal(add["id"]!.GetValue<string>(), SetVal(onBoard, "component-id")!.GetValue<string>());

        var onChild = Changes(d.W.Fake, "mod-obj").Single(c => c["id"]!.GetValue<string>() == d.Child.ToString());
        Assert.Null(SetVal(onChild, "component-root"));
        Assert.Contains(add["id"]!.GetValue<string>(), d.System.Components.Keys.Select(k => k.ToString()));
    }

    [Fact]
    public async Task Draw_places_a_component_made_by_make_component_by_its_full_name()
    {
        var d = new DesignWorld();
        await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct);
        await new OpenExploration(d.W.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await new Draw(d.W.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Go", 5, 6, 0, 0, Component: "button / accent")], Ct);
        var go = d.W.Fake.PageNamed(d.W.App, "Work").Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Go");
        var id = Assert.Single(d.System.Components.Keys);
        Assert.Equal(id.ToString(), go["componentId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Make_component_renames_a_board_whose_name_is_not_in_the_group_form_before_adding_the_component()
    {
        var d = new DesignWorld(" Button/Accent ");
        await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", " Button/Accent ", Ct);
        var order = d.W.Fake.AllChanges.Select(c => c["type"]!.GetValue<string>()).ToList();
        Assert.True(order.IndexOf("mod-obj") < order.IndexOf("add-component"));
        Assert.Equal("Button / Accent", d.Page.Objects[d.Board]["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task Make_component_refuses_without_writing_a_board_on_a_work_in_progress_page()
    {
        var d = new DesignWorld();
        var wip = d.W.Fake.AddPageAfter(d.System, PageNames.WorkInProgress, "Essai");
        d.W.Fake.AddBoard(d.System, wip, "Other", new Rect(0, 0, 10, 10));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(d.W.Api).RunAsync("WinUI", "Essai", "Other", Ct));
        Assert.Equal(0, d.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Make_component_refuses_without_writing_a_board_already_a_component()
    {
        var d = new DesignWorld();
        await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct);
        var before = d.W.Fake.UpdateCount;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct));
        Assert.Equal(before, d.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Make_component_refuses_without_writing_a_duplicate_full_name()
    {
        var d = new DesignWorld();
        d.W.Fake.AddComponent(d.System, "Button / Accent", new Rect(500, 500, 10, 10));
        var component = d.System.Components.Values.Single();
        component["name"] = "Accent";
        component["path"] = "Button";
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "button/ACCENT", Ct));
        Assert.Equal(0, d.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Make_component_refuses_without_writing_a_file_that_is_not_shared()
    {
        var d = new DesignWorld();
        d.System.IsShared = false;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct));
        Assert.Equal(0, d.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Put_in_reference_replaces_the_reference_and_archives_both_without_any_delete()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Redo launcher", "Launcher", Ct);
        await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Redo launcher",
            [new ShapeSpec("rectangle", "Fresh", 1, 1, 10, 10)], Ct);

        var text = await new PutInReference(w.Api).RunAsync("Outpost Tools", "Redo launcher", "Launcher", Ct);

        Assert.Equal(
            ["reference « Launcher » now holds « Redo launcher »",
             "archives: « Redo launcher », then « Launcher (avant « Redo launcher ») »"],
            text.Split('\n'));
        Assert.Equal(
            [PageNames.Cover, PageNames.Separator, PageNames.References, "Launcher", PageNames.Separator,
             PageNames.WorkInProgress, PageNames.Separator, PageNames.Archives,
             "Redo launcher", "Launcher (avant « Redo launcher »)"],
            w.Fake.PageList(w.App).ToArray());
        var reference = w.App.Pages[3];
        Assert.Contains("Fresh", w.Fake.ObjectNames(reference));
        Assert.Equal(w.Launcher.Id, w.App.Pages[^1].Id);
        Assert.Contains("Sidebar", w.Fake.ObjectNames(w.Launcher));
        Assert.DoesNotContain(w.Fake.AllChanges, c => c["type"]!.GetValue<string>().StartsWith("del-"));
    }

    [Fact]
    public async Task Put_in_reference_adds_a_new_screen_at_the_end_of_references()
    {
        var w = new World();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "About", null, Ct);
        await new Draw(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "About",
            [new ShapeSpec("board", "About box", 0, 0, 100, 100)], Ct);

        var text = await new PutInReference(w.Api).RunAsync("Outpost Tools", "About", null, Ct);

        Assert.Equal(["reference « About » added", "archives: « About »"], text.Split('\n'));
        Assert.Equal(
            [PageNames.Cover, PageNames.Separator, PageNames.References, "Launcher", "About", PageNames.Separator,
             PageNames.WorkInProgress, PageNames.Separator, PageNames.Archives, "About"],
            w.Fake.PageList(w.App).ToArray());
        Assert.Contains("About box", w.Fake.ObjectNames(w.App.Pages[4]));
        Assert.Contains("About box", w.Fake.ObjectNames(w.App.Pages[^1]));
    }

    [Fact]
    public async Task Put_in_reference_refuses_a_page_that_is_not_an_exploration()
    {
        var w = new World();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new PutInReference(w.Api).RunAsync("Outpost Tools", "Launcher", null, Ct));
        Assert.Equal(0, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task New_application_builds_pages_in_order_flags_the_cover_and_links_the_library()
    {
        var w = new World();
        var text = await new NewApplication(w.Api).RunAsync("Fresh App", "deckle", "Design System", Ct);

        var file = w.Fake.FileNamed("Fresh App");
        Assert.Equal(
            [PageNames.Cover, PageNames.Separator, PageNames.References, PageNames.Separator,
             PageNames.WorkInProgress, PageNames.Separator, PageNames.Archives],
            w.Fake.PageList(file).ToArray());
        var cover = file.Pages[0];
        var board = cover.Objects.Values.Single(o => o["name"]?.GetValue<string>() == "Couverture");
        Assert.True(board["useForThumbnail"]!.GetValue<bool>());
        Assert.Equal(1280, board["width"]!.GetValue<double>());
        Assert.Equal(720, board["height"]!.GetValue<double>());
        Assert.Contains("Fresh App", w.Fake.ObjectNames(cover));
        Assert.Equal([w.Design.Id], file.Libraries);
        Assert.True(new FileLayout(file.Pages.Select(p => new PageInfo(p.Id, p.Name)).ToList()).IsWellFormed);
        Assert.Equal(
            ["application « Fresh App » · project « Deckle »",
             "pages: « 🖼️ Couverture », « --- », « 📐 Références », « --- », « 🚧 Travail en cours », « --- », « 🗄️ Archives »",
             "cover: board « Couverture », used as the file thumbnail",
             "library: « Design System »"],
            text.Split('\n'));
    }

    [Fact]
    public async Task New_application_refuses_an_existing_name_and_creates_nothing()
    {
        var w = new World();
        var files = w.Fake.Files.Count;
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new NewApplication(w.Api).RunAsync("outpost tools", "Deckle", "Design System", Ct));
        Assert.Equal(files, w.Fake.Files.Count);
    }

    [Fact]
    public async Task Show_boards_answers_the_not_proven_message()
    {
        var w = new World();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ShowBoards(w.Api, new NotProvenBoardImages()).RunAsync("Outpost Tools", "Launcher", null, Ct));
        Assert.Equal(
            "Export through the API is not proven yet: use export_shape of Penpot's own MCP, with the file open in a tab.",
            e.Message);
    }

    private sealed class VariantWorld
    {
        public DesignWorld D { get; } = new("Other");
        public Guid Container { get; }
        public Dictionary<string, Guid> Kids { get; } = new();
        public Dictionary<string, Guid> Fonds { get; } = new();

        public VariantWorld()
        {
            var fake = D.W.Fake;
            Container = fake.AddBoard(D.System, D.Page, "Button / Accent", new Rect(0, 100, 400, 60));
            foreach (var name in new[] { "Rest", "Hover", "Disabled" })
            {
                Kids[name] = fake.AddBoard(D.System, D.Page, name, new Rect(0, 100, 120, 40), Container);
                Fonds[name] = fake.AddRectangle(D.Page, "Fond " + name, new Rect(0, 100, 120, 40), Kids[name]);
            }
        }

        public Task<string> Make(params VariantSpec[] variants) =>
            new MakeComponent(D.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", variants, Ct);
    }

    [Fact]
    public async Task Make_component_with_a_note_annotates_every_variant_and_a_later_note_keeps_them_variants()
    {
        var v = new VariantWorld();
        var text = await new MakeComponent(v.D.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", States(), "AccentButtonStyle", Ct);
        Assert.EndsWith("note: « AccentButtonStyle »", text);
        var components = v.D.System.Components.Values.ToList();
        Assert.All(components, c => Assert.Equal("AccentButtonStyle", c["annotation"]!.GetValue<string>()));

        text = await new MakeComponent(v.D.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", null, "Button, style Accent", Ct);

        Assert.Equal("note of « Button / Accent » set: « Button, style Accent » (3 variants)", text);
        Assert.All(components, c =>
        {
            Assert.Equal("Button, style Accent", c["annotation"]!.GetValue<string>());
            Assert.Equal(v.Container.ToString(), c["variantId"]!.GetValue<string>());
            Assert.NotNull(c["variantProperties"]);
        });
    }

    private static VariantSpec V(string board, params (string Name, string Value)[] props) =>
        new(board, props.Select(p => new KeyValuePair<string, string>(p.Name, p.Value)).ToList());

    private static VariantSpec[] States() =>
        [V("Rest", ("State", "Rest")), V("Hover", ("State", "Hover")), V("Disabled", ("State", "Disabled"))];

    [Fact]
    public async Task Make_component_with_variants_marks_the_container_then_adds_each_variant_with_its_properties()
    {
        var v = new VariantWorld();
        var text = await v.Make(States());

        Assert.Equal(
            ["variant set « Button / Accent » on « Composants »: 3 variants", "« State=Rest »", "« State=Hover »", "« State=Disabled »"],
            text.Split('\n'));
        var kinds = v.D.W.Fake.AllChanges.Select(c => c["type"]!.GetValue<string>()).ToList();
        Assert.Equal("mod-obj", kinds[0]);
        var container = Changes(v.D.W.Fake, "mod-obj").First();
        Assert.Equal(v.Container.ToString(), container["id"]!.GetValue<string>());
        Assert.True(SetVal(container, "is-variant-container")!.GetValue<bool>());
        Assert.Equal(["mod-obj", "add-component", "mod-obj", "mod-obj", "add-component", "mod-obj", "mod-obj", "add-component", "mod-obj", "mod-obj"],
            kinds);

        var adds = Changes(v.D.W.Fake, "add-component").ToList();
        Assert.Equal(3, adds.Count);
        var hover = adds[1];
        Assert.Equal(v.Container.ToString(), hover["variantId"]!.GetValue<string>());
        Assert.Equal("State", hover["variantProperties"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("Hover", hover["variantProperties"]![0]!["value"]!.GetValue<string>());
        Assert.Equal(v.Kids["Hover"].ToString(), hover["mainInstanceId"]!.GetValue<string>());

        var onChild = Changes(v.D.W.Fake, "mod-obj").Single(c => c["id"]!.GetValue<string>() == v.Kids["Hover"].ToString());
        Assert.Equal("Button / Accent", SetVal(onChild, "name")!.GetValue<string>());
        Assert.Equal(v.Container.ToString(), SetVal(onChild, "variant-id")!.GetValue<string>());
        Assert.Equal("Hover", SetVal(onChild, "variant-name")!.GetValue<string>());
        Assert.True(SetVal(onChild, "component-root")!.GetValue<bool>());
        Assert.True(SetVal(onChild, "main-instance")!.GetValue<bool>());
        Assert.Equal(hover["id"]!.GetValue<string>(), SetVal(onChild, "component-id")!.GetValue<string>());
        var onFond = Changes(v.D.W.Fake, "mod-obj").Single(c => c["id"]!.GetValue<string>() == v.Fonds["Hover"].ToString());
        Assert.Null(SetVal(onFond, "component-root"));
    }

    [Fact]
    public async Task Make_component_with_variants_writes_properties_in_the_order_of_the_first_variant()
    {
        var v = new VariantWorld();
        await v.Make(
            V("Rest", ("State", "Rest"), ("Size", "S")),
            V("Hover", ("Size", " S "), ("State", "Hover")),
            V("Disabled", ("Size", "S"), ("State", "Disabled")));
        var adds = Changes(v.D.W.Fake, "add-component").ToList();
        foreach (var add in adds)
            Assert.Equal(["State", "Size"], add["variantProperties"]!.AsArray().Select(p => p!["name"]!.GetValue<string>()).ToArray());
        var onHover = Changes(v.D.W.Fake, "mod-obj").Single(c => c["id"]!.GetValue<string>() == v.Kids["Hover"].ToString());
        Assert.Equal("Hover, S", SetVal(onHover, "variant-name")!.GetValue<string>());
    }

    [Fact]
    public async Task Draw_in_a_design_system_file_places_its_own_components()
    {
        var d = new DesignWorld();
        d.W.App.Libraries.Clear();
        await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct);
        var text = await new Draw(d.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("component", "Essai", 300, 0, 0, 0, Component: "Button / Accent")], Ct);
        Assert.EndsWith("component « Essai » at 300,0, 120×40", text);
        var placed = Named(d.System.Pages.Single(p => p.Name == "Composants"), "Essai");
        Assert.Equal(d.System.Id.ToString(), placed["componentFile"]!.GetValue<string>());

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => new Draw(d.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("component", "Autre", 0, 100, 0, 0, Component: "Nothing")], Ct));
        Assert.Contains("Components: « Button / Accent »", e.Message);
    }

    [Fact]
    public async Task Draw_places_the_variant_asked_for_and_refuses_a_missing_or_unknown_variant()
    {
        var v = new VariantWorld();
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);

        await draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Go", 5, 6, 0, 0, Component: "button / accent",
                Variant: new Dictionary<string, string> { ["State"] = "hover" })], Ct);
        var go = w.Fake.PageNamed(w.App, "Work").Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Go");
        var hover = v.D.System.Components.Values.Single(c => c["variantProperties"]![0]!["value"]!.GetValue<string>() == "Hover");
        Assert.Equal(hover["id"]!.GetValue<string>(), go["componentId"]!.GetValue<string>());
        Assert.Null(go["variantId"]);

        var before = w.Fake.UpdateCount;
        var none = await Assert.ThrowsAsync<InvalidOperationException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Go2", 5, 6, 0, 0, Component: "Button / Accent")], Ct));
        Assert.Contains("State=Rest", none.Message);
        Assert.Contains("State=Hover", none.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Go3", 5, 6, 0, 0, Component: "Button / Accent",
                Variant: new Dictionary<string, string> { ["State"] = "Pressed" })], Ct));
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Change_shapes_changes_the_label_named_texts_and_icon_of_an_instance_and_reaches_an_inner_shape_by_its_path()
    {
        var w = WorldWithInfoBar();
        w.Fake.AddTextToComponent(w.Design, "InfoBar", "Icone", "", new Rect(10, 14, 20, 20));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Erreur", 10, 10, 0, 0, Inside: "Card", Component: "InfoBar"));
        var page = w.Fake.PageNamed(w.App, "Work");
        var root = Named(page, "Erreur")["id"]!.GetValue<string>();
        string Said(string name) => string.Concat(Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == name && o["parentId"]?.GetValue<string>() == root)));

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Erreur", Text: "Alerte", Glyph: "E713",
            Texts: new Dictionary<string, string> { ["Message"] = "Le dossier est introuvable." }));
        Assert.Equal(("Alerte", "Le dossier est introuvable.", ""), (Said("Titre"), Said("Message"), Said("Icone")));
        Assert.Contains("« Erreur » in « Card »: ", text);
        Assert.Contains("content-group", page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Message")["touched"]!.AsArray().Select(t => t!.GetValue<string>()));

        await ChangeOnWork(w, new ShapeChange("Card", "Erreur/Message", Text: "Autre", Width: 120));
        Assert.Equal(("Autre", 120.0), (Said("Message"), page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Message")["width"]!.GetValue<double>()));

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Erreur", Texts: new Dictionary<string, string> { ["Corps"] = "x" })));
        Assert.Contains("no text named « Corps »", e.Message);
        var e2 = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", Glyph: "E713")));
        Assert.Contains("is not a component instance", e2.Message);
    }

    [Fact]
    public async Task An_empty_text_on_a_component_instance_hides_its_label_in_draw_and_change_and_a_text_shows_it_again()
    {
        var w = WorldWithInfoBar();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Erreur", 10, 10, 0, 0, Inside: "Card", Component: "InfoBar", Text: ""),
            new ShapeSpec("component", "Alerte", 10, 100, 0, 0, Inside: "Card", Component: "InfoBar"));
        var page = w.Fake.PageNamed(w.App, "Work");
        JsonObject Label(string instance) => page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Titre"
            && page.Objects[Guid.Parse(o["parentId"]!.GetValue<string>())]["name"]!.GetValue<string>() == instance);

        Assert.True(Label("Erreur")["hidden"]!.GetValue<bool>());
        Assert.Null(Label("Alerte")["hidden"]);

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Alerte", Text: ""));
        Assert.True(Label("Alerte")["hidden"]!.GetValue<bool>());
        Assert.Contains("visibility-group", Label("Alerte")["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Contains("label hidden", text);

        await ChangeOnWork(w, new ShapeChange("Card", "Alerte", Text: "Retour"));
        Assert.Null(Label("Alerte")["hidden"]);
        Assert.Equal("Retour", string.Concat(Runs(Label("Alerte"))));
    }

    [Fact]
    public async Task Change_shapes_switches_an_instance_to_another_variant_in_the_same_place_and_size_and_hides_the_former_instance()
    {
        var v = new VariantWorld();
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Go", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }),
            new ShapeSpec("rectangle", "After", 0, 100, 10, 10, Inside: "Card"));
        var page = w.Fake.PageNamed(w.App, "Work");
        var before = Named(page, "Go");
        before["width"] = 150.0;
        var hover = v.D.System.Components.Values.Single(c => c["variantProperties"]![0]!["value"]!.GetValue<string>() == "Hover");

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "hover" }));

        var kept = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Go");
        Assert.Equal(hover["id"]!.GetValue<string>(), kept["componentId"]!.GetValue<string>());
        Assert.Equal((5.0, 6.0, 150.0), (kept["x"]!.GetValue<double>(), kept["y"]!.GetValue<double>(), kept["width"]!.GetValue<double>()));
        var former = page.Objects.Values.Single(o => o["name"]!.GetValue<string>().StartsWith("Go (replaced "));
        Assert.True(former["hidden"]!.GetValue<bool>());
        Assert.Equal(before["id"]!.GetValue<string>(), former["id"]!.GetValue<string>());
        var card = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Card");
        var order = card["shapes"]!.AsArray().Select(k => page.Objects[Guid.Parse(k!.GetValue<string>())]["name"]!.GetValue<string>()).ToList();
        Assert.Equal(["Go", former["name"]!.GetValue<string>(), "After"], order);
        Assert.Contains("variant State=Hover", text);
        Assert.Contains(w.Fake.AllChanges, c => c["type"]!.GetValue<string>() == "add-obj" && c["obj"]!["name"]!.GetValue<string>() == "Fond Hover" && c["obj"]!["width"]!.GetValue<double>() == 150);

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "Pressed" })));
        Assert.Contains("No single variant", e.Message);
        var wrong = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["States"] = "Rest" })));
        Assert.Contains("its properties are State (Rest, Hover", wrong.Message);
        var e2 = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "Rest" }, Fill: "#000000")));
        Assert.Contains("variant with other changes", e2.Message);
    }

    [Fact]
    public async Task Change_shapes_keeps_the_label_and_icon_an_instance_had_changed_when_it_switches_variant()
    {
        var v = new VariantWorld();
        foreach (var state in new[] { "Rest", "Hover" })
            foreach (var (name, content, x) in new[] { ("Libellé " + state, "Libellé", 30.0), ("Icône " + state, "", 5.0) })
            {
                var id = Guid.NewGuid();
                v.D.Page.Objects[id] = (JsonObject)Shapes.Text(id, v.D.Page.Id, v.Kids[state], name, new Rect(x, 105, 80, 20), content, 14)["obj"]!.DeepClone();
                v.D.Page.Objects[v.Kids[state]]["shapes"]!.AsArray().Add(id.ToString());
            }
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Go", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent",
                Variant: new Dictionary<string, string> { ["State"] = "Rest" }, Text: "Valider", Glyph: "E73E"));
        var text = await ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "Hover" }));
        var page = w.Fake.PageNamed(w.App, "Work");
        var go = Named(page, "Go")["id"]!.GetValue<string>();
        string Said(string name) => string.Concat(Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == name && o["parentId"]?.GetValue<string>() == go)));
        Assert.Equal(("Valider", ""), (Said("Libellé Hover"), Said("Icône Hover")));
        Assert.Contains("label « Valider »", text);
    }

    [Fact]
    public async Task Change_shapes_switches_the_variant_then_places_and_sizes_the_new_instance_in_one_change()
    {
        var v = new VariantWorld();
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 100, 100, 600, 200),
            new ShapeSpec("component", "Go", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }));
        var page = w.Fake.PageNamed(w.App, "Work");
        var former = Named(page, "Go");
        var (formerX, formerY) = (former["x"]!.GetValue<double>(), former["y"]!.GetValue<double>());

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "Hover" }, X: 20, Dy: 10, Width: 150));

        var now = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Go");
        Assert.Equal((120.0, formerY + 10, 150.0), (now["x"]!.GetValue<double>(), now["y"]!.GetValue<double>(), now["width"]!.GetValue<double>()));
        Assert.Equal(formerX, page.Objects[Guid.Parse(former["id"]!.GetValue<string>())]["x"]!.GetValue<double>());
        Assert.True(page.Objects[Guid.Parse(former["id"]!.GetValue<string>())]["hidden"]!.GetValue<bool>());
        Assert.Contains("variant State=Hover", text);
        Assert.Contains("at 20,", text);
        Assert.Contains("size 150×", text);
        var kids = page.Objects.Values.Where(o => o["parentId"]?.GetValue<string>() == now["id"]!.GetValue<string>()).ToList();
        Assert.All(kids, k => Assert.InRange(k["x"]!.GetValue<double>(), 120, 270));
    }

    [Fact]
    public async Task Change_shapes_sets_texts_on_the_new_variant_given_with_the_variant_or_in_a_change_of_the_same_call()
    {
        var v = new VariantWorld();
        foreach (var state in new[] { "Rest", "Hover" })
        {
            var id = Guid.NewGuid();
            v.D.Page.Objects[id] = (JsonObject)Shapes.Text(id, v.D.Page.Id, v.Kids[state], "Libellé", new Rect(30, 105, 80, 20), "Libellé", 14)["obj"]!.DeepClone();
            v.D.Page.Objects[v.Kids[state]]["shapes"]!.AsArray().Add(id.ToString());
        }
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Go", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }),
            new ShapeSpec("component", "Stop", 5, 60, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }));
        await ChangeOnWork(w,
            new ShapeChange("Card", "Go", Variant: new Dictionary<string, string> { ["State"] = "Hover" }, Texts: new Dictionary<string, string> { ["Libellé"] = "Valider" }),
            new ShapeChange("Card", "Stop", Variant: new Dictionary<string, string> { ["State"] = "Hover" }),
            new ShapeChange("Card", "Stop/Libellé", Text: "Arrêter"));
        var page = w.Fake.PageNamed(w.App, "Work");
        string Said(string owner) => string.Concat(Runs(page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Libellé"
            && o["parentId"]?.GetValue<string>() == Named(page, owner)["id"]!.GetValue<string>())));
        Assert.Equal(("Valider", "Arrêter"), (Said("Go"), Said("Stop")));
    }

    [Fact]
    public async Task Change_shapes_switches_the_variant_of_an_instance_nested_in_another_instance_and_marks_it_as_a_swap()
    {
        var v = new VariantWorld();
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Interrupteur", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }));
        var page = w.Fake.PageNamed(w.App, "Work");
        var nested = Named(page, "Interrupteur");
        var reference = Guid.NewGuid().ToString();
        nested.Remove("componentRoot");
        nested["shapeRef"] = reference;
        var former = nested["id"]!.GetValue<string>();
        var hover = v.D.System.Components.Values.Single(c => c["variantProperties"]![0]!["value"]!.GetValue<string>() == "Hover");

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Interrupteur", Variant: new Dictionary<string, string> { ["State"] = "Hover" }));

        var now = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Interrupteur");
        Assert.Equal(hover["id"]!.GetValue<string>(), now["componentId"]!.GetValue<string>());
        Assert.Equal((5.0, 6.0), (now["x"]!.GetValue<double>(), now["y"]!.GetValue<double>()));
        Assert.Null(now["componentRoot"]);
        Assert.Contains("swap-slot-" + reference, now["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
        var hidden = page.Objects[Guid.Parse(former)];
        Assert.True(hidden["hidden"]!.GetValue<bool>());
        Assert.StartsWith("Interrupteur (replaced ", hidden["name"]!.GetValue<string>());
        Assert.Null(hidden["shapeRef"]);
        Assert.Contains("variant State=Hover", text);
        Assert.Contains("nested instance", text);

        var again = await ChangeOnWork(w, new ShapeChange("Card", "Interrupteur", Variant: new Dictionary<string, string> { ["State"] = "Disabled" }));
        var latest = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Interrupteur");
        Assert.Contains("swap-slot-" + reference, latest["touched"]!.AsArray().Select(t => t!.GetValue<string>()));
        Assert.Contains("State=Disabled", again);
    }

    [Fact]
    public async Task Draw_refuses_a_variant_given_for_a_plain_component_or_another_kind()
    {
        var w = await WorldWithExploration();
        var variant = new Dictionary<string, string> { ["State"] = "Hover" };
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DrawOnWork(w, new ShapeSpec("component", "Go", 0, 0, 0, 0, Component: "Button", Variant: variant)));
        Assert.Contains("not a variant set", e.Message);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            DrawOnWork(w, new ShapeSpec("rectangle", "R", 0, 0, 10, 10, Variant: variant)));
    }

    public static TheoryData<string> VariantRefusals => new()
    {
        "child-missing-from-list", "listed-board-not-a-child", "child-is-a-rectangle", "child-already-a-component",
        "different-property-names", "same-values", "comma-in-value", "value-too-long", "empty-value",
        "container-already-a-variant-container",
    };

    [Theory]
    [MemberData(nameof(VariantRefusals))]
    public async Task Make_component_with_variants_refuses_without_writing(string which)
    {
        var v = new VariantWorld();
        var objects = v.D.Page.Objects;
        VariantSpec[] variants = States();
        switch (which)
        {
            case "child-missing-from-list": variants = variants[..2]; break;
            case "listed-board-not-a-child": variants[2] = V("Elsewhere", ("State", "Disabled")); break;
            case "child-is-a-rectangle":
                var rect = v.D.W.Fake.AddRectangle(v.D.Page, "Loose", new Rect(0, 0, 5, 5), v.Container);
                Assert.True(objects.ContainsKey(rect));
                variants = [.. variants, V("Loose", ("State", "Loose"))];
                break;
            case "child-already-a-component": objects[v.Kids["Rest"]]["componentId"] = Guid.NewGuid().ToString(); break;
            case "different-property-names": variants[2] = V("Disabled", ("Mode", "Disabled")); break;
            case "same-values": variants[2] = V("Disabled", ("State", "Hover")); break;
            case "comma-in-value": variants[2] = V("Disabled", ("State", "A,B")); break;
            case "value-too-long": variants[2] = V("Disabled", ("State", new string('x', 61))); break;
            case "empty-value": variants[2] = V("Disabled", ("State", "  ")); break;
            case "container-already-a-variant-container": objects[v.Container]["isVariantContainer"] = true; break;
        }
        await Assert.ThrowsAnyAsync<Exception>(() => v.Make(variants));
        Assert.Equal(0, v.D.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Make_component_refuses_a_name_a_component_has_and_gives_the_gesture_to_change_it_in_place()
    {
        var v = await MadeVariants();
        var before = v.D.W.Fake.UpdateCount;
        var redrawn = v.D.W.Fake.AddBoard(v.D.System, v.D.Page, "Button/Accent", new Rect(0, 300, 120, 40));
        Assert.True(v.D.Page.Objects.ContainsKey(redrawn));

        foreach (var variants in new[] { null, States() })
        {
            var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new MakeComponent(v.D.W.Api).RunAsync("WinUI", "Composants", "Button/Accent", variants, Ct));
            Assert.Contains("The component « Button / Accent » exists", e.Message);
            Assert.Contains("draw_shapes inside: \"Button / Accent [Prop=Value]\" and change_shapes;", e.Message);
            Assert.Contains("to add variants to a set, draw each as a child board of the set", e.Message);
            Assert.Contains("State=Hover", e.Message);
        }
        Assert.Equal(before, v.D.W.Fake.UpdateCount);
        Assert.Equal(3, v.D.System.Components.Count);
    }

    [Fact]
    public async Task Make_component_adds_a_new_child_board_as_a_variant_of_an_existing_set_and_leaves_the_others_untouched()
    {
        var v = await MadeVariants();
        var fake = v.D.W.Fake;
        var pressed = fake.AddBoard(v.D.System, v.D.Page, "Pressed", new Rect(0, 100, 120, 40), v.Container);
        var fond = fake.AddRectangle(v.D.Page, "Fond Pressed", new Rect(0, 100, 120, 40), pressed);
        var before = v.D.System.Components.Values.Select(c => c.ToJsonString()).ToList();

        var text = await v.Make(V("Pressed", ("State", "Pressed")));

        Assert.StartsWith("1 variants added to the set « Button / Accent »", text);
        Assert.Equal(4, v.D.System.Components.Count);
        Assert.All(before, b => Assert.Contains(v.D.System.Components.Values, c => c.ToJsonString() == b));
        var added = v.D.System.Components.Values.Single(c => !before.Contains(c.ToJsonString()));
        Assert.Equal(v.Container.ToString(), added["variantId"]!.GetValue<string>());
        Assert.Equal(pressed.ToString(), added["mainInstanceId"]!.GetValue<string>());
        var main = v.D.Page.Objects[pressed];
        Assert.Equal(added["id"]!.GetValue<string>(), main["componentId"]!.GetValue<string>());
        Assert.Equal(v.Container.ToString(), main["variantId"]!.GetValue<string>());
        Assert.Equal("Button / Accent", main["name"]!.GetValue<string>());
        Assert.Equal("Pressed", main["variantName"]!.GetValue<string>());
        Assert.NotNull(v.D.Page.Objects[fond]["shapeRef"] ?? v.D.Page.Objects[fond]["componentId"] ?? v.D.Page.Objects[fond]["mainInstance"] ?? v.D.Page.Objects[fond]["parentId"]);

        var listed = await new FindDesigns(v.D.W.Api).RunAsync("Button", Ct);
        foreach (var state in new[] { "Rest", "Hover", "Disabled", "Pressed" }) Assert.Contains("State=" + state, listed);

        var again = await Assert.ThrowsAsync<InvalidOperationException>(() => v.Make(V("Button / Accent", ("State", "Other"))));
        Assert.Contains("« Button / Accent » is already a variant", again.Message);
    }

    [Fact]
    public async Task Draw_a_board_inside_a_variant_set_then_make_component_adds_it_as_a_variant()
    {
        var v = await MadeVariants();
        var draw = new Draw(v.D.W.Api, ClientProfile.Manager);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            draw.RunAsync("WinUI", "Composants", [new ShapeSpec("rectangle", "Extra", 0, 0, 10, 10, Inside: "Button / Accent")], Ct));
        Assert.Contains("draw a board there first", refused.Message);

        await draw.RunAsync("WinUI", "Composants",
        [
            new ShapeSpec("board", "Pressed", 0, 0, 120, 40, Inside: "Button / Accent"),
            new ShapeSpec("rectangle", "Fond Pressed", 0, 0, 120, 40, Inside: "Pressed"),
        ], Ct);
        var pressed = v.D.Page.Objects.Single(kv => kv.Value["name"]?.GetValue<string>() == "Pressed").Key;
        Assert.Equal(v.Container.ToString(), v.D.Page.Objects[pressed]["parentId"]!.GetValue<string>());
        Assert.Equal(3, v.D.System.Components.Count);

        await v.Make(V("Pressed", ("State", "Pressed")));

        Assert.Equal(4, v.D.System.Components.Count);
        var listed = await new FindDesigns(v.D.W.Api).RunAsync("Button", Ct);
        foreach (var state in new[] { "Rest", "Hover", "Disabled", "Pressed" }) Assert.Contains("State=" + state, listed);
    }

    [Fact]
    public async Task Make_component_refuses_a_second_component_of_the_name_of_a_plain_one()
    {
        var d = new DesignWorld();
        await new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button / Accent", Ct);
        d.W.Fake.AddBoard(d.System, d.Page, "Button/Accent", new Rect(0, 300, 120, 40));
        var before = d.W.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(d.W.Api).RunAsync("WinUI", "Composants", "Button/Accent", Ct));
        Assert.Contains("exists", e.Message);
        Assert.DoesNotContain("Its variants", e.Message);
        Assert.Equal(before, d.W.Fake.UpdateCount);
        Assert.Single(d.System.Components);
    }

    [Fact]
    public async Task Make_component_refuses_without_writing_a_board_inside_a_variant_container()
    {
        var v = new VariantWorld();
        v.D.Page.Objects[v.Container]["isVariantContainer"] = true;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MakeComponent(v.D.W.Api).RunAsync("WinUI", "Composants", "Rest", Ct));
        Assert.Contains("sits inside a variant set", e.Message);
        Assert.Equal(0, v.D.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_refuses_without_writing_to_draw_inside_a_variant_container()
    {
        var v = new VariantWorld();
        await v.Make(States());
        var before = v.D.W.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Draw(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
                [new ShapeSpec("rectangle", "Extra", 0, 0, 10, 10, Inside: "Button / Accent")], Ct));
        Assert.Contains("is a variant set", e.Message);
        Assert.Equal(before, v.D.W.Fake.UpdateCount);
    }

    private static async Task<VariantWorld> MadeVariants()
    {
        var v = new VariantWorld();
        await v.Make(States());
        return v;
    }

    [Fact]
    public async Task Draw_inside_the_main_of_a_variant_puts_the_shape_in_that_board_and_says_the_library_update()
    {
        var v = await MadeVariants();
        var text = await new Draw(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("rectangle", "Extra", 4, 5, 10, 10, Inside: "button / accent [state=HOVER]")], Ct);

        var add = Changes(v.D.W.Fake, "add-obj").Last();
        Assert.Equal(v.Kids["Hover"].ToString(), add["parentId"]!.GetValue<string>());
        Assert.Equal(v.Kids["Hover"].ToString(), add["obj"]!["frameId"]!.GetValue<string>());
        Assert.Null(add["obj"]!["componentId"]);
        Assert.Contains("« Button / Accent » " + Workspace.LibraryUpdateNote, text);
        Assert.Equal(add["id"]!.GetValue<string>(), v.D.Page.Objects[v.Kids["Hover"]]["shapes"]!.AsArray().Select(k => k!.GetValue<string>()).Last());
        Assert.DoesNotContain(v.D.Page.Objects[v.Kids["Rest"]]["shapes"]!.AsArray(), k => k!.GetValue<string>() == add["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_variant_main_inside_a_hidden_set_is_reached_by_change_shapes_and_draw_shapes_and_the_reply_says_hidden()
    {
        var v = await MadeVariants();
        v.D.Page.Objects[v.Container]["hidden"] = true;

        var changed = await new ChangeShapes(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeChange("Button / Accent [State=Hover]", "Fond Hover", Fill: "#00FF00")], Ct);
        Assert.Contains("« Fond Hover » (hidden) in « Button / Accent [State=Hover] »", changed);

        var drawn = await new Draw(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("rectangle", "Extra", 4, 5, 10, 10, Inside: "Button / Accent [State=Hover]")], Ct);
        Assert.Contains("in « Button / Accent [State=Hover] » (hidden)", drawn);
        var add = Changes(v.D.W.Fake, "add-obj").Last();
        Assert.Equal(v.Kids["Hover"].ToString(), add["parentId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Change_shapes_takes_a_single_hidden_board_when_no_visible_one_has_the_name_and_refuses_several_hidden_ones()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Menu", 0, 0, 100, 100), new ShapeSpec("rectangle", "Item", 0, 0, 10, 10, Inside: "Menu"),
            new ShapeSpec("board", "Page", 200, 0, 100, 100), new ShapeSpec("board", "Menu", 0, 0, 50, 50, Inside: "Page"),
            new ShapeSpec("rectangle", "Item", 0, 0, 5, 5, Inside: "Page/Menu"));
        var page = w.Fake.PageNamed(w.App, "Work");
        var top = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Menu" && o["parentId"]!.GetValue<string>() == Shapes.Root.ToString());
        top["hidden"] = true;
        var nested = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Menu" && o["parentId"]!.GetValue<string>() != Shapes.Root.ToString());
        nested["name"] = "Other";

        var ok = await ChangeOnWork(w, new ShapeChange("Menu", "Item", Fill: "#00FF00"));
        Assert.Contains("« Item » (hidden) in « Menu »", ok);

        nested["name"] = "Menu";
        nested["hidden"] = true;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Menu", "Item", Fill: "#FF0000")));
        Assert.Contains("Page/Menu", e.Message);

        nested["hidden"] = null;
        var visible = await ChangeOnWork(w, new ShapeChange("Menu", "Item", Fill: "#FF0000"));
        Assert.DoesNotContain("(hidden)", visible);
    }

    [Fact]
    public async Task Change_shapes_fill_none_removes_the_fills_of_a_shape_and_keeps_a_stroke()
    {
        var v = await MadeVariants();
        var change = new ChangeShapes(v.D.W.Api, ClientProfile.Manager);
        var text = await change.RunAsync("WinUI", "Composants",
            [new ShapeChange("Button / Accent [State=Hover]", "Fond Hover", Fill: "none", Stroke: "#112233")], Ct);

        Assert.Contains("no fill", text);
        var shape = v.D.Page.Objects[v.Fonds["Hover"]];
        Assert.Empty(shape["fills"]!.AsArray());
        Assert.Equal("#112233", shape["strokes"]![0]!["strokeColor"]!.GetValue<string>());
        var last = Changes(v.D.W.Fake, "mod-obj").Last();
        Assert.Empty(SetVal(last, "fills")!.AsArray());
        Assert.Equal("#FF0000", v.D.Page.Objects[v.Fonds["Rest"]]["fills"]![0]!["fillColor"]!.GetValue<string>());
    }

    [Fact]
    public async Task Change_shapes_fill_none_on_runs_is_refused_without_writing()
    {
        var v = await MadeVariants();
        var before = v.D.W.Fake.UpdateCount;
        await Assert.ThrowsAsync<ArgumentException>(() => new ChangeShapes(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeChange("Button / Accent [State=Hover]", "Fond Hover", Fill: "none", Runs: [new RunSpec("x")])], Ct));
        Assert.Equal(before, v.D.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_inside_a_variant_that_matches_no_variant_is_refused_with_the_variants_listed()
    {
        var v = await MadeVariants();
        var before = v.D.W.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new Draw(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
                [new ShapeSpec("rectangle", "Extra", 0, 0, 10, 10, Inside: "Button / Accent [State=Pressed]")], Ct));
        Assert.Contains("No variant of « Button / Accent » has « State=Pressed »", e.Message);
        Assert.Contains("State=Rest", e.Message);
        Assert.Equal(before, v.D.W.Fake.UpdateCount);
    }

    [Fact]
    public async Task Draw_inside_a_board_whose_name_only_looks_like_a_variant_still_finds_that_board()
    {
        var d = new DesignWorld("Other [State=Rest]");
        await new Draw(d.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("rectangle", "Extra", 0, 0, 10, 10, Inside: "Other [State=Rest]")], Ct);
        Assert.Equal(d.Board.ToString(), Changes(d.W.Fake, "add-obj").Last()["parentId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Change_shapes_reaches_a_shape_of_a_variant_main_by_the_board_or_by_the_shape_path()
    {
        var v = await MadeVariants();
        var change = new ChangeShapes(v.D.W.Api, ClientProfile.Manager);

        var byBoard = await change.RunAsync("WinUI", "Composants", [new ShapeChange("Button / Accent [State=Hover]", "Fond Hover", Fill: "#00FF00")], Ct);
        var byPath = await change.RunAsync("WinUI", "Composants", [new ShapeChange("", "Button / Accent [State=Disabled]/Fond Disabled", Fill: "#0000FF")], Ct);
        var board = await change.RunAsync("WinUI", "Composants", [new ShapeChange("button / accent [state=rest]", Radius: 6)], Ct);

        Assert.Contains("« Button / Accent » " + Workspace.LibraryUpdateNote, byBoard);
        Assert.Contains("« Fond Disabled » in « Button / Accent [State=Disabled] »: fill #0000FF", byPath);
        Assert.Contains("radius 6", board);
        Assert.Equal("#00FF00", v.D.Page.Objects[v.Fonds["Hover"]]["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal("#0000FF", v.D.Page.Objects[v.Fonds["Disabled"]]["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal("#FF0000", v.D.Page.Objects[v.Fonds["Rest"]]["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal(6, v.D.Page.Objects[v.Kids["Rest"]]["r1"]!.GetValue<double>());
    }

    [Fact]
    public async Task Show_boards_and_copy_board_name_a_variant_main()
    {
        var v = await MadeVariants();
        var (text, images) = await new ShowBoards(v.D.W.Api, new EveryBoardImage()).RunAsync("WinUI", "Composants", "Button / Accent [State=Hover]", Ct);
        Assert.Single(images);
        Assert.Contains("« Fond Hover »", text);
        Assert.DoesNotContain("Fond Rest", text);

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CopyBoard(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants", "Button / Accent [State=Hover]", "Hover 2", 500, 0, null, false, Ct));
        Assert.Contains("holds the main of a component", e.Message);
    }

    [Fact]
    public async Task Draw_replace_inside_a_variant_main_hides_the_old_shape_in_that_variant_only()
    {
        var v = await MadeVariants();
        var text = await new Draw(v.D.W.Api, ClientProfile.Manager).RunAsync("WinUI", "Composants",
            [new ShapeSpec("rectangle", "Fond Hover", 0, 0, 120, 40, Inside: "Button / Accent [State=Hover]", Replace: true)], Ct);
        Assert.Contains("already there: hidden and renamed", text);
        Assert.True(v.D.Page.Objects[v.Fonds["Hover"]]["hidden"]!.GetValue<bool>());
        Assert.Null(v.D.Page.Objects[v.Fonds["Rest"]]["hidden"]);
    }

    [Fact]
    public async Task Draw_replace_hides_only_the_shape_of_the_board_and_leaves_a_same_named_shape_inside_an_instance()
    {
        var v = new VariantWorld();
        foreach (var state in new[] { "Rest", "Hover" })
        {
            var id = Guid.NewGuid();
            v.D.Page.Objects[id] = (JsonObject)Shapes.Text(id, v.D.Page.Id, v.Kids[state], "Libellé", new Rect(30, 105, 80, 20), "Libellé", 14)["obj"]!.DeepClone();
            v.D.Page.Objects[v.Kids[state]]["shapes"]!.AsArray().Add(id.ToString());
        }
        await v.Make(States());
        var w = v.D.W;
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Go", 5, 6, 0, 0, Inside: "Card", Component: "Button / Accent", Variant: new Dictionary<string, string> { ["State"] = "Rest" }),
            new ShapeSpec("text", "Libellé", 5, 100, 80, 20, Inside: "Card", Text: "A"));
        await DrawOnWork(w, new ShapeSpec("text", "Libellé", 5, 100, 80, 20, Inside: "Card", Text: "B", Replace: true));
        var page = w.Fake.PageNamed(w.App, "Work");
        var go = Named(page, "Go")["id"]!.GetValue<string>();
        var inner = page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Libellé" && o["parentId"]?.GetValue<string>() == go);
        Assert.Null(inner["hidden"]);
    }

    [Fact]
    public async Task Show_boards_gives_the_fill_stroke_radius_and_text_colour_of_each_shape_for_one_board_only()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 300, 200),
            new ShapeSpec("rectangle", "Fond", 0, 0, 100, 50, Inside: "Card", Fill: "#80112233", Radius: [4, 4, 4, 4], Stroke: "#FF000000", StrokeWidth: 2),
            new ShapeSpec("text", "Titre", 5, 60, 100, 20, Inside: "Card", Text: "Hi", Fill: "#FF445566"));
        var (one, _) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", "Card", Ct);
        Assert.Contains("fill #80112233, stroke #FF000000 2px, radius 4", one);
        Assert.Contains("#FF445566", one);
        var (page, _) = await new ShowBoards(w.Api, new EveryBoardImage()).RunAsync("Outpost Tools", "Work", null, Ct);
        Assert.DoesNotContain("#80112233", page);
        Assert.DoesNotContain("#FF445566", page);
    }

    [Fact]
    public async Task Draw_writes_background_blur_only_when_given()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("rectangle", "Frosted", 0, 0, 10, 10, BackgroundBlur: 20),
            new ShapeSpec("rectangle", "Plain", 0, 0, 10, 10));
        var blur = Added(w, "Frosted")["backgroundBlur"]!;
        Assert.Equal("background-blur", blur["type"]!.GetValue<string>());
        Assert.Equal(20, blur["value"]!.GetValue<double>());
        Assert.False(blur["hidden"]!.GetValue<bool>());
        Assert.True(Guid.TryParse(blur["id"]!.GetValue<string>(), out _));
        Assert.Null(Added(w, "Plain")["backgroundBlur"]);
    }

    [Theory]
    [InlineData("text", 20)]
    [InlineData("rectangle", 0)]
    public async Task Draw_refuses_background_blur_on_a_text_or_at_zero(string kind, double value)
    {
        var w = await WorldWithExploration();
        var before = w.Fake.UpdateCount;
        await Assert.ThrowsAsync<ArgumentException>(() =>
            DrawOnWork(w, new ShapeSpec(kind, "T", 0, 0, 10, 10, Text: kind == "text" ? "a" : null, BackgroundBlur: value)));
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    private sealed class OneImage : IBoardImages
    {
        public Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
            PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string, byte[])>>([("Main window", [1, 2, 3])]);
    }

    [Fact]
    public async Task Show_boards_returns_a_text_line_and_the_png_per_board()
    {
        var w = new World();
        var (text, images) = await new ShowBoards(w.Api, new OneImage()).RunAsync("Outpost Tools", "Launcher", "main window", Ct);
        Assert.StartsWith("board « Main window » · 800×600 at 0,0 · page « Launcher » in references · « Outpost Tools »", text);
        Assert.Contains("  « Sidebar » ", text);
        Assert.Equal([[1, 2, 3]], images);
    }

    [Fact]
    public async Task Show_boards_names_the_visible_shapes_inside_each_board()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 100, 100, 400, 200),
            new ShapeSpec("text", "Title", 10, 10, 200, 30, Inside: "Card", Text: "Hi"),
            new ShapeSpec("rectangle", "Bar", 10, 50, 200, 10, Inside: "Card"));
        await new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", [new ShapeChange("Card", "Bar", Hidden: true)], Ct);
        var (text, _) = await new ShowBoards(w.Api, new OneImage()).RunAsync("Outpost Tools", "Work", "Card", Ct);
        Assert.EndsWith(" in work in progress · « Outpost Tools »\n  « Title » text 200×30 at 10,10 · default font 14 400 #FF000000\n  and 1 hidden shapes, left out", text);
    }

    [Fact]
    public async Task Show_boards_lists_a_board_that_holds_a_path()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 100, 100, 400, 200),
            new ShapeSpec("path", "Check", 10, 10, 0, 0, Inside: "Card", D: "M 4 12 L 9 17 L 20 6", Stroke: "#005FB8"));
        var (text, _) = await new ShowBoards(w.Api, new OneImage()).RunAsync("Outpost Tools", "Work", "Card", Ct);
        Assert.Contains("  « Check » path ", text);
    }

    [Fact]
    public async Task Show_boards_renders_a_nested_board_by_its_name_or_its_path_and_names_the_paths_when_two_share_a_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane", Text: "Hi"));
        var show = new ShowBoards(w.Api, new EveryBoardImage());
        var (text, images) = await show.RunAsync("Outpost Tools", "Work", "Pane", Ct);
        Assert.StartsWith("board « Pane » · 100×180 at 10,10", text);
        Assert.Contains("« Title » text", text);
        Assert.Single(images);

        await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 500, 0, null, false, Ct);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => show.RunAsync("Outpost Tools", "Work", "Pane", Ct));
        Assert.Contains("« Window/Pane », « Window 2/Pane »", e.Message);
        (text, _) = await show.RunAsync("Outpost Tools", "Work", "Window 2/Pane", Ct);
        Assert.StartsWith("board « Pane » · 100×180 at 510,10", text);
        var none = await Assert.ThrowsAsync<InvalidOperationException>(() => show.RunAsync("Outpost Tools", "Work", "Nothing", Ct));
        Assert.Contains("Boards: « Window », « Window 2 »", none.Message);
    }

    [Fact]
    public async Task Copy_board_copies_a_board_and_what_it_holds_with_new_ids_at_its_new_place()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Window", 0, 0, 400, 200),
            new ShapeSpec("board", "Pane", 10, 10, 100, 180, Inside: "Window"),
            new ShapeSpec("text", "Title", 5, 5, 80, 20, Inside: "Pane", Text: "Hi"));
        var text = await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 500, 0, null, false, Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        var copies = page.Objects.Values.Where(o => o["name"]!.GetValue<string>() == "Title").ToList();
        Assert.Equal(2, copies.Count);
        Assert.NotEqual(copies[0]["id"]!.GetValue<string>(), copies[1]["id"]!.GetValue<string>());
        var copy = copies.Single(o => o["x"]!.GetValue<double>() == 515);
        var pane = page.Objects.Values.Single(o => o["id"]!.GetValue<string>() == copy["parentId"]!.GetValue<string>());
        Assert.Equal("Pane", pane["name"]!.GetValue<string>());
        Assert.Equal(510.0, pane["x"]!.GetValue<double>());
        var window = Named(page, "Window 2");
        Assert.Equal(window["id"]!.GetValue<string>(), pane["parentId"]!.GetValue<string>());
        Assert.StartsWith("copied « Window » as « Window 2 » at 500,0", text);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Window 2", 900, 0, null, false, Ct));
    }

    [Fact]
    public async Task Change_shapes_with_a_star_changes_every_visible_shape_whose_name_starts_so()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("rectangle", "Row 1", 10, 10, 100, 20, Inside: "Card"),
            new ShapeSpec("rectangle", "Row 2", 10, 40, 100, 20, Inside: "Card"),
            new ShapeSpec("rectangle", "Title", 10, 70, 100, 20, Inside: "Card"));
        var text = await new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeChange("Card", "row*", Hidden: true)], Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.True(Workspace.IsHidden(Named(page, "Row 1")));
        Assert.True(Workspace.IsHidden(Named(page, "Row 2")));
        Assert.False(Workspace.IsHidden(Named(page, "Title")));
        Assert.StartsWith("changed 2 shapes", text);
    }

    [Fact]
    public async Task Copy_board_with_replace_hides_and_renames_the_board_of_that_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Window", 0, 0, 400, 200), new ShapeSpec("board", "Old view", 500, 0, 400, 200));
        var text = await new CopyBoard(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", "Window", "Old view", 500, 0, null, true, Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Single(page.Objects.Values, o => o["name"]!.GetValue<string>() == "Old view" && !Workspace.IsHidden(o));
        Assert.Single(page.Objects.Values, o => o["name"]!.GetValue<string>().StartsWith("Old view (replaced ") && Workspace.IsHidden(o));
        Assert.Contains("is hidden and renamed", text);
    }

    [Fact]
    public async Task Change_shapes_sets_radius_border_opacity_and_moves_by_a_delta()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("rectangle", "Tile", 10, 10, 100, 50, Inside: "Card"));
        var text = await new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
            [new ShapeChange("Card", "Tile", Radius: 4, Stroke: "#E5E5E5", Opacity: 0.5, Dx: 2, Dy: -3)], Ct);
        var tile = Named(w.Fake.PageNamed(w.App, "Work"), "Tile");
        Assert.Equal(4.0, tile["r1"]!.GetValue<double>());
        Assert.Equal(4.0, tile["r4"]!.GetValue<double>());
        Assert.Equal("#E5E5E5", tile["strokes"]![0]!["strokeColor"]!.GetValue<string>());
        Assert.Equal("inner", tile["strokes"]![0]!["strokeAlignment"]!.GetValue<string>());
        Assert.Equal(0.5, tile["opacity"]!.GetValue<double>());
        Assert.Equal((12.0, 7.0), (tile["x"]!.GetValue<double>(), tile["y"]!.GetValue<double>()));
        Assert.Contains("radius 4, border #E5E5E5 1 px, opacity 0.5, at 12,7", text);
    }

    [Fact]
    public async Task Draw_replace_inside_a_board_hides_and_renames_the_shape_of_that_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Figure", 10, 10, 100, 20, Inside: "Card", Text: "Old"));
        var text = await DrawOnWork(w, new ShapeSpec("text", "Figure", 10, 10, 200, 20, Inside: "Card", Text: "New", Replace: true));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(["New"], Runs(Named(page, "Figure")));
        Assert.Single(page.Objects.Values, o => o["name"]!.GetValue<string>().StartsWith("Figure (replaced ") && Workspace.IsHidden(o));
        Assert.Contains("« Figure » in « Card » already there: hidden and renamed", text);
    }

    [Fact]
    public async Task Draw_a_text_in_runs_gives_each_run_its_own_color_weight_and_size()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Segoe UI", 400);
        w.Fake.AddFont("Segoe UI", 600);
        await DrawOnWork(w, new ShapeSpec("text", "Figure", 0, 0, 300, 40, Font: "Segoe UI", FontSize: 14, Fill: "#000000",
            Runs: [new RunSpec("1 284", FontWeight: 600, FontSize: 28), new RunSpec(" dictées", Fill: "#0067C0")]));
        var paragraph = Added(w, "Figure")["content"]!["children"]![0]!["children"]![0]!["children"]!.AsArray();
        Assert.Equal(2, paragraph.Count);
        Assert.Equal(["1 284", " dictées"], paragraph.Select(l => l!["text"]!.GetValue<string>()));
        Assert.Equal(["600", "400"], paragraph.Select(l => l!["fontWeight"]!.GetValue<string>()));
        Assert.Equal(["28", "14"], paragraph.Select(l => l!["fontSize"]!.GetValue<string>()));
        Assert.Equal(["#000000", "#0067C0"], paragraph.Select(l => l!["fills"]![0]!["fillColor"]!.GetValue<string>()));
    }

    [Fact]
    public async Task Draw_refuses_runs_with_text_or_on_a_rectangle_and_draws_nothing()
    {
        var w = await WorldWithExploration();
        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w,
            new ShapeSpec("text", "A", 0, 0, 100, 20, Text: "x", Runs: [new RunSpec("y")]),
            new ShapeSpec("rectangle", "B", 0, 0, 100, 20, Runs: [new RunSpec("y")])));
        Assert.Contains("give one of them", e.Message);
        Assert.Contains("runs", e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Change_shapes_moves_a_shape_from_its_board_corner_and_what_is_inside_follows()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 100, 100, 400, 200),
            new ShapeSpec("board", "Row", 10, 10, 300, 40, Inside: "Card"),
            new ShapeSpec("text", "Label", 5, 5, 100, 20, Inside: "Row", Text: "Hi"),
            new ShapeSpec("text", "Note", 10, 100, 100, 20, Inside: "Card", Text: "Long sentence"));
        var text = await new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work",
        [
            new ShapeChange("Card", "Row", X: 20, Y: 60),
            new ShapeChange("Card", "Note", Width: 250),
        ], Ct);
        var page = w.Fake.PageNamed(w.App, "Work");
        var row = Named(page, "Row");
        Assert.Equal((120.0, 160.0, 300.0), (row["x"]!.GetValue<double>(), row["y"]!.GetValue<double>(), row["width"]!.GetValue<double>()));
        Assert.Equal(420.0, row["selrect"]!["x2"]!.GetValue<double>());
        var label = Named(page, "Label");
        Assert.Equal((125.0, 165.0), (label["x"]!.GetValue<double>(), label["y"]!.GetValue<double>()));
        Assert.Equal(125.0, label["points"]![0]!["x"]!.GetValue<double>());
        var note = Named(page, "Note");
        Assert.Equal((110.0, 200.0, 250.0), (note["x"]!.GetValue<double>(), note["y"]!.GetValue<double>(), note["width"]!.GetValue<double>()));
        Assert.Contains("« Row » in « Card »: at 20,60 size 300×40", text);
    }

    [Fact]
    public async Task Change_shapes_resizes_a_plain_board_without_touching_its_children_or_its_parent()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "PanelRoot", 0, 0, 400, 300),
            new ShapeSpec("board", "TabList", 10, 10, 300, 40, Inside: "PanelRoot"),
            new ShapeSpec("rectangle", "Tab", 5, 5, 80, 30, Inside: "TabList"));
        var before = w.Fake.PageNamed(w.App, "Work").Objects.ToDictionary(o => o.Key, o => o.Value.ToJsonString());
        await ChangeOnWork(w, new ShapeChange("TabList", Height: 90));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(90.0, Named(page, "TabList")["height"]!.GetValue<double>());
        foreach (var name in new[] { "PanelRoot", "Tab" })
        {
            var shape = Named(page, name);
            Assert.Equal(before[Guid.Parse(shape["id"]!.GetValue<string>())], shape.ToJsonString());
        }
    }

    [Fact]
    public async Task Change_shapes_moves_and_resizes_the_points_of_a_path_with_its_box_and_a_board_move_carries_them()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 100, 50, 200, 200),
            new ShapeSpec("path", "Mark", 10, 20, 0, 0, Inside: "Card", D: "M 0 0 L 10 0 L 10 20 Z", Stroke: "#112233"));
        await ChangeOnWork(w, new ShapeChange("Card", "Mark", Y: 60, Width: 20));
        var mark = Named(w.Fake.PageNamed(w.App, "Work"), "Mark");
        var content = mark["content"]!.AsArray();
        Assert.Equal((110.0, 110.0), (content[0]!["params"]!["x"]!.GetValue<double>(), content[0]!["params"]!["y"]!.GetValue<double>()));
        Assert.Equal((130.0, 130.0), (content[2]!["params"]!["x"]!.GetValue<double>(), content[2]!["params"]!["y"]!.GetValue<double>()));
        Assert.Equal((110.0, 110.0, 20.0), (mark["x"]!.GetValue<double>(), mark["y"]!.GetValue<double>(), mark["width"]!.GetValue<double>()));
        await ChangeOnWork(w, new ShapeChange("Card", Dx: 5));
        content = Named(w.Fake.PageNamed(w.App, "Work"), "Mark")["content"]!.AsArray();
        Assert.Equal(115.0, content[0]!["params"]!["x"]!.GetValue<double>());
    }

    [Fact]
    public async Task Change_shapes_takes_a_wildcard_in_the_last_segment_of_an_instance_path_and_still_leaves_an_instance_alone_without_it()
    {
        var w = WorldWithInfoBar();
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 600, 200),
            new ShapeSpec("component", "Erreur", 10, 10, 0, 0, Inside: "Card", Component: "InfoBar"));
        var page = w.Fake.PageNamed(w.App, "Work");
        string Said(string name) => string.Concat(Runs(Named(page, name)));

        await ChangeOnWork(w, new ShapeChange("Card", "Erreur/Tit*", Text: "Alerte"));
        Assert.Equal("Alerte", Said("Titre"));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Tit*", Text: "Autre")));
        Assert.Contains("no shape named", e.Message);
    }

    private static Task<string> ChangeOnWork(World w, params ShapeChange[] changes) =>
        new ChangeShapes(w.Api, ClientProfile.Session).RunAsync("Outpost Tools", "Work", changes, Ct);

    private static JsonArray Leaves(JsonObject text) => text["content"]!["children"]![0]!["children"]![0]!["children"]!.AsArray();

    [Fact]
    public async Task Change_shapes_sets_font_weight_and_size_of_a_text_in_place_and_keeps_its_id_box_and_alignment()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Segoe UI", 400);
        w.Fake.AddFont("Segoe UI", 600);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Title", 10, 10, 200, 30, Inside: "Card", Text: "Hello", Font: "Segoe UI", FontSize: 14, Fill: "#112233",
                TextAlign: "center", VerticalAlign: "center"));
        var id = Named(w.Fake.PageNamed(w.App, "Work"), "Title")["id"]!.GetValue<string>();
        var text = await ChangeOnWork(w, new ShapeChange("Card", "Title", FontWeight: 600, FontSize: 20));
        var title = Named(w.Fake.PageNamed(w.App, "Work"), "Title");
        Assert.Equal(id, title["id"]!.GetValue<string>());
        Assert.Equal((10.0, 200.0, 30.0), (title["x"]!.GetValue<double>(), title["width"]!.GetValue<double>(), title["height"]!.GetValue<double>()));
        var leaf = Leaves(title).Single()!;
        Assert.Equal(("600", "20", "Segoe UI", "normal-600"),
            (leaf["fontWeight"]!.GetValue<string>(), leaf["fontSize"]!.GetValue<string>(), leaf["fontFamily"]!.GetValue<string>(), leaf["fontVariantId"]!.GetValue<string>()));
        Assert.Equal("#112233", leaf["fills"]![0]!["fillColor"]!.GetValue<string>());
        Assert.Equal("center", title["content"]!["children"]![0]!["children"]![0]!["textAlign"]!.GetValue<string>());
        Assert.Equal("center", title["content"]!["verticalAlign"]!.GetValue<string>());
        Assert.Contains("weight 600", text);
        Assert.Contains(w.Fake.AllChanges, c => c["type"]!.GetValue<string>() == "mod-obj"
            && c["operations"]!.AsArray().Any(o => o!["attr"]!.GetValue<string>() == "position-data" && o["val"] is null));
    }

    [Fact]
    public async Task Change_shapes_rewrites_a_text_as_runs_with_the_texts_default_color_and_the_same_shape()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Segoe UI", 400);
        w.Fake.AddFont("Segoe UI", 600);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Sentence", 10, 10, 300, 30, Inside: "Card", Text: "1 284 dictées", Font: "Segoe UI", FontSize: 14, Fill: "#112233", TextAlign: "right"));
        var id = Named(w.Fake.PageNamed(w.App, "Work"), "Sentence")["id"]!.GetValue<string>();
        await ChangeOnWork(w, new ShapeChange("Card", "Sentence", Runs: [new RunSpec("1 284", FontWeight: 600), new RunSpec(" dictées", Fill: "#0067C0")]));
        var sentence = Named(w.Fake.PageNamed(w.App, "Work"), "Sentence");
        Assert.Equal(id, sentence["id"]!.GetValue<string>());
        var leaves = Leaves(sentence);
        Assert.Equal(["1 284", " dictées"], leaves.Select(l => l!["text"]!.GetValue<string>()));
        Assert.Equal(["600", "400"], leaves.Select(l => l!["fontWeight"]!.GetValue<string>()));
        Assert.Equal(["#112233", "#0067C0"], leaves.Select(l => l!["fills"]![0]!["fillColor"]!.GetValue<string>()));
        Assert.Equal("right", sentence["content"]!["children"]![0]!["children"]![0]!["textAlign"]!.GetValue<string>());
        Assert.Equal((300.0, 30.0), (sentence["width"]!.GetValue<double>(), sentence["height"]!.GetValue<double>()));
    }

    [Fact]
    public async Task Change_shapes_refuses_an_unknown_font_or_weight_and_changes_nothing()
    {
        var w = await WorldWithExploration();
        w.Fake.AddFont("Segoe UI", 400);
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Title", 10, 10, 200, 30, Inside: "Card", Text: "Hello"));
        var before = w.Fake.UpdateCount;
        var unknown = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Title", FontFamily: "Nope")));
        Assert.Contains("No font named « Nope »", unknown.Message);
        var weight = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Title", FontFamily: "Segoe UI", FontWeight: 900)));
        Assert.Contains("has no weight 900", weight.Message);
        Assert.Contains("Weights: 400", weight.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task Change_shapes_sets_the_vertical_alignment_of_a_text()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("text", "Label", 10, 10, 200, 30, Inside: "Card", Text: "Hello"));
        await ChangeOnWork(w, new ShapeChange("Card", "Label", VerticalAlign: "center"));
        Assert.Equal("center", Named(w.Fake.PageNamed(w.App, "Work"), "Label")["content"]!["verticalAlign"]!.GetValue<string>());
    }

    [Fact]
    public async Task Draw_writes_a_text_with_the_given_box_and_vertical_alignment_and_no_line_height_of_its_own()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("text", "Label", 10, 20, 120, 32, Text: "Hello", VerticalAlign: "center"));
        var label = Added(w, "Label");
        Assert.Equal("fixed", label["growType"]!.GetValue<string>());
        Assert.Equal(32.0, label["height"]!.GetValue<double>());
        Assert.Equal("center", label["content"]!["verticalAlign"]!.GetValue<string>());
        Assert.Null(Leaves(label).Single()!["lineHeight"]);
    }

    [Fact]
    public async Task Draw_repeat_draws_a_shape_count_times_shifted_with_ranked_names_and_fresh_ids()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 400, 200),
            new ShapeSpec("rectangle", "Tile", 10, 20, 30, 30, Inside: "Card", Repeat: new RepeatSpec(3, 40, 5)));
        var page = w.Fake.PageNamed(w.App, "Work");
        var tiles = new[] { "Tile", "Tile 2", "Tile 3" }.Select(n => Named(page, n)).ToList();
        Assert.Equal([10.0, 50.0, 90.0], tiles.Select(t => t["x"]!.GetValue<double>()));
        Assert.Equal([20.0, 25.0, 30.0], tiles.Select(t => t["y"]!.GetValue<double>()));
        Assert.Equal(3, tiles.Select(t => t["id"]!.GetValue<string>()).Distinct().Count());
    }

    [Fact]
    public async Task Draw_repeat_with_rows_draws_a_grid_named_in_reading_order()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("rectangle", "Tile", 10, 20, 30, 30, Repeat: new RepeatSpec(3, 40, 0, Rows: 2, RowDx: 5, RowDy: 50)));
        var page = w.Fake.PageNamed(w.App, "Work");
        var tiles = new[] { "Tile", "Tile 2", "Tile 3", "Tile 4", "Tile 5", "Tile 6" }.Select(n => Named(page, n)).ToList();
        Assert.Equal([10.0, 50.0, 90.0, 15.0, 55.0, 95.0], tiles.Select(t => t["x"]!.GetValue<double>()));
        Assert.Equal([20.0, 20.0, 20.0, 70.0, 70.0, 70.0], tiles.Select(t => t["y"]!.GetValue<double>()));
    }

    [Fact]
    public async Task A_text_that_may_wrap_past_its_box_is_said_by_draw_change_and_show_boards()
    {
        var w = await WorldWithExploration();
        var drawn = await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200),
            new ShapeSpec("text", "Long", 0, 0, 100, 20, Inside: "Card", Text: "one two three four five six seven eight nine ten"),
            new ShapeSpec("text", "Short", 0, 50, 100, 20, Inside: "Card", Text: "Hello"));
        Assert.Matches(@"text « Long » may need about \d+ lines \(about \d+ px\); its box is 20 px high", drawn);
        Assert.Equal(2, drawn.Split("may need").Length);

        var changed = await ChangeOnWork(w, new ShapeChange("Card", "Long", Height: 10), new ShapeChange("Card", "Short", Text: "one two three four five six seven eight nine ten"));
        Assert.Matches(@"text « Long » may need about \d+ lines \(about \d+ px\); its box is 10 px high", changed);
        Assert.Matches(@"text « Short » may need about \d+ lines", changed);

        var (shown, _) = await new ShowBoards(w.Api, new OneImage()).RunAsync("Outpost Tools", "Work", "Card", Ct);
        Assert.Contains("  text « Long » may need about", shown);

        var fixedUp = await ChangeOnWork(w, new ShapeChange("Card", "Long", Height: 120));
        Assert.DoesNotContain("may need", fixedUp);
    }

    [Fact]
    public async Task A_short_label_that_fits_is_not_said_and_the_texts_set_on_an_instance_are_checked_too()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Tag", new Rect(0, 0, 140, 24));
        w.Fake.AddTextToComponent(w.Design, "Tag", "Label", "Tag", new Rect(10, 2, 100, 20));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);

        var plain = await DrawOnWork(w, new ShapeSpec("text", "Sort", 0, 0, 100, 20, Text: "Sort and filter", FontSize: 14));
        Assert.DoesNotContain("may need", plain);

        var fits = await DrawOnWork(w, new ShapeSpec("component", "Tag A", 0, 100, 0, 0, Component: "Tag", Text: "Sort and filter"));
        Assert.DoesNotContain("may need", fits);
        var wraps = await DrawOnWork(w, new ShapeSpec("component", "Tag B", 0, 200, 0, 0, Component: "Tag", Text: "Sort and filter all the files of the folder"));
        Assert.Matches(@"text « Label » may need about \d+ lines \(about \d+ px\); its box is 20 px high", wraps);

        var changed = await ChangeOnWork(w, new ShapeChange("Tag A", Text: "Sort and filter all the files of the folder"));
        Assert.Contains("may need about", changed);
        var named = await ChangeOnWork(w, new ShapeChange("Tag B", Texts: new Dictionary<string, string> { ["Label"] = "Sort" }));
        Assert.DoesNotContain("may need", named);
    }

    [Fact]
    public async Task Find_designs_answers_one_line_per_file_and_page_when_the_full_reply_would_pass_20000_characters()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, Enumerable.Range(0, 250).Select(i =>
            new ShapeSpec("board", $"Essai board with a rather long name to fill the reply number {i}", i * 10, 0, 5, 5)).ToArray());

        var text = await new FindDesigns(w.Api).RunAsync(null, Ct);
        Assert.True(text.Length < 20000);
        var lines = text.Split('\n');
        Assert.StartsWith("Too long to list boards and components (about ", lines[^1]);
        Assert.EndsWith("call find_designs with words that name a page, a board or a component for their texts, notes and boards", lines[^1]);
        Assert.Contains(lines, l => l == "component « Button » · « Design System »");
        Assert.Contains(lines, l => l.StartsWith("application « Outpost Tools » · ") && l.EndsWith(" · 0 components"));
        Assert.Contains(lines, l => l.StartsWith("page ") && l.EndsWith(" · 250 boards"));
        Assert.DoesNotContain(lines, l => l.StartsWith("board "));

        var small = await new FindDesigns(w.Api).RunAsync("Work", Ct);
        Assert.DoesNotContain("Too long", small);
    }

    [Fact]
    public async Task Changing_the_text_of_an_instance_keeps_the_width_given_to_its_label()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Tag", new Rect(0, 0, 140, 24));
        w.Fake.AddTextToComponent(w.Design, "Tag", "Label", "Tag", new Rect(10, 2, 100, 20));
        w.Design.Pages[0].Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Label")["growType"] = "auto-width";
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w, new ShapeSpec("component", "Tag A", 0, 100, 0, 0, Component: "Tag", Text: "Sort"));
        var page = w.Fake.PageNamed(w.App, "Work");
        JsonObject Label() => page.Objects.Values.Single(o => o["name"]!.GetValue<string>() == "Label" && o["shapeRef"] is not null);

        await ChangeOnWork(w, new ShapeChange("Tag A", "Label", Width: 200));

        await ChangeOnWork(w, new ShapeChange("Tag A", Texts: new Dictionary<string, string> { ["Label"] = "Sort and filter" }));
        Assert.Equal(200.0, Label()["width"]!.GetValue<double>());
        Assert.Equal(200.0, Label()["selrect"]!["width"]!.GetValue<double>());
        Assert.Equal("fixed", Label()["growType"]!.GetValue<string>());
        Assert.Equal(["Sort and filter"], Runs(Label()));

        await ChangeOnWork(w, new ShapeChange("Tag A", Text: "Sort"));
        Assert.Equal(200.0, Label()["width"]!.GetValue<double>());
        Assert.Equal("fixed", Label()["growType"]!.GetValue<string>());
    }

    [Fact]
    public async Task A_change_replies_with_the_size_a_label_has_after_it_and_not_the_one_it_had_before()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Tag", new Rect(0, 0, 140, 24));
        w.Fake.AddTextToComponent(w.Design, "Tag", "Label", "Tag", new Rect(10, 2, 100, 20));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        await DrawOnWork(w, new ShapeSpec("component", "Tag A", 0, 100, 0, 0, Component: "Tag", Text: "Sort"));

        var widened = await ChangeOnWork(w, new ShapeChange("Tag A", "Label", Width: 200));
        Assert.Contains("size 200×20", widened);
        var moved = await ChangeOnWork(w, new ShapeChange("Tag A", "Label", Dx: 3));
        Assert.Contains("size 200×20", moved);
        var instance = await ChangeOnWork(w, new ShapeChange("Tag A", Width: 300));
        Assert.Contains("size 300×24", instance);
        var again = await ChangeOnWork(w, new ShapeChange("Tag A", Dx: 5));
        Assert.Contains("size 300×24", again);
    }

    [Fact]
    public async Task A_text_with_a_private_use_glyph_keeps_it_when_drawn_and_changed()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 100),
            new ShapeSpec("text", "Title", 0, 0, 200, 20, Inside: "Card", Text: "\uE713 Settings"));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(["\uE713 Settings"], Runs(Named(page, "Title")));
        await ChangeOnWork(w, new ShapeChange("Card", "Title", Text: "\uE715 Mail \uF8FF"));
        Assert.Equal(["\uE715 Mail \uF8FF"], Runs(Named(page, "Title")));
    }

    [Fact]
    public async Task Setting_only_the_width_of_a_text_leaves_its_y_and_its_boxes_where_they_were()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 50, 70, 300, 100),
            new ShapeSpec("text", "Plain", 0, 0, 200, 20, Inside: "Card", Text: "Hello world"),
            new ShapeSpec("text", "Centered", 0, 0, 200, 40, Inside: "Card", Text: "Hello world", VerticalAlign: "center", TextAlign: "center"));
        var page = w.Fake.PageNamed(w.App, "Work");
        Named(page, "Plain")["growType"] = "auto-height";
        var before = (Named(page, "Plain")["y"]!.GetValue<double>(), Named(page, "Centered")["y"]!.GetValue<double>());

        await ChangeOnWork(w, new ShapeChange("Card", "Plain", Width: 150), new ShapeChange("Card", "Centered", Width: 120));

        foreach (var name in new[] { "Plain", "Centered" })
        {
            var text = Named(page, name);
            Assert.Equal(70.0, text["y"]!.GetValue<double>());
            Assert.Equal(70.0, text["selrect"]!["y"]!.GetValue<double>());
            Assert.Equal(70.0, text["points"]![0]!["y"]!.GetValue<double>());
            Assert.Equal(50.0, text["x"]!.GetValue<double>());
        }
        Assert.Equal((70.0, 70.0), before);
        Assert.Equal(150.0, Named(page, "Plain")["width"]!.GetValue<double>());
        Assert.Equal(20.0, Named(page, "Plain")["height"]!.GetValue<double>());
        var sets = w.Fake.AllChanges.Where(c => c["type"]!.GetValue<string>() == "mod-obj").SelectMany(c => c["operations"]!.AsArray())
            .Select(o => o!["attr"]!.GetValue<string>()).Distinct().Order().ToList();
        Assert.DoesNotContain("grow-type", sets);
        Assert.DoesNotContain("vertical-align", sets);
    }

    [Fact]
    public async Task Change_shapes_refuses_two_explicit_changes_that_find_the_same_shape_naming_both_positions_but_lets_an_explicit_one_win_over_a_wildcard()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200),
            new ShapeSpec("rectangle", "Cell A", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Cell B", 20, 0, 10, 10, Inside: "Card"));
        var before = w.Fake.UpdateCount;
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w,
            new ShapeChange("Card", "Cell A", Fill: "#FF0000"), new ShapeChange("Card", "Cell B", Fill: "#00FF00"), new ShapeChange("Card", "Cell A", Opacity: 0.5)));
        Assert.Contains("« Cell A » in « Card » is found by changes 1 and 3", e.Message);
        Assert.DoesNotContain("Cell B", e.Message);
        Assert.Equal(before, w.Fake.UpdateCount);

        var text = await ChangeOnWork(w, new ShapeChange("Card", "Cell*", Opacity: 0.5), new ShapeChange("Card", "Cell A", Fill: "#FF0000"));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.StartsWith("changed 2 shapes", text);
        Assert.Null(Named(page, "Cell A")["opacity"]);
        Assert.Equal(0.5, Named(page, "Cell B")["opacity"]!.GetValue<double>());
        var onlyExplicit = await ChangeOnWork(w, new ShapeChange("Card", "Cell*", Opacity: 0.5), new ShapeChange("Card", "Cell A", Fill: "#00FF00"), new ShapeChange("Card", "Cell B", Fill: "#00FF00"));
        Assert.StartsWith("changed 2 shapes", onlyExplicit);
    }

    [Fact]
    public async Task Change_shapes_takes_a_star_anywhere_in_the_name()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200),
            new ShapeSpec("rectangle", "Onglet 1 titre", 0, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Onglet 2 titre", 20, 0, 10, 10, Inside: "Card"),
            new ShapeSpec("rectangle", "Onglet 2 fond", 40, 0, 10, 10, Inside: "Card"));
        var text = await ChangeOnWork(w, new ShapeChange("Card", "Onglet*titre", Fill: "#FF0000"));
        Assert.StartsWith("changed 2 shapes", text);
        Assert.StartsWith("changed 3 shapes", await ChangeOnWork(w, new ShapeChange("Card", "O*", Opacity: 0.5)));
        Assert.StartsWith("changed 1 shapes", await ChangeOnWork(w, new ShapeChange("Card", "*fond", Opacity: 0.4)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => ChangeOnWork(w, new ShapeChange("Card", "Onglet*absent", Opacity: 0.4)));
    }

    [Fact]
    public async Task Draw_refuses_a_shape_whose_name_a_visible_sibling_has_unless_replace_is_set()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200), new ShapeSpec("rectangle", "Cell", 0, 0, 10, 10, Inside: "Card"));
        var before = w.Fake.UpdateCount;
        var again = await Assert.ThrowsAsync<InvalidOperationException>(() => DrawOnWork(w, new ShapeSpec("rectangle", "cell", 5, 0, 10, 10, Inside: "Card")));
        Assert.Contains("« cell » is already drawn in « Card »", again.Message);
        Assert.Contains("replace redraws it", again.Message);
        var board = await Assert.ThrowsAsync<InvalidOperationException>(() => DrawOnWork(w, new ShapeSpec("board", "Card", 0, 0, 300, 200)));
        Assert.Contains("is already drawn", board.Message);
        var together = await Assert.ThrowsAsync<InvalidOperationException>(() => DrawOnWork(w,
            new ShapeSpec("rectangle", "Dup", 0, 0, 10, 10, Inside: "Card"), new ShapeSpec("rectangle", "Dup", 20, 0, 10, 10, Inside: "Card")));
        Assert.Contains("« Dup » is already drawn", together.Message);
        var copies = await Assert.ThrowsAsync<InvalidOperationException>(() => DrawOnWork(w,
            new ShapeSpec("rectangle", "Tile 1", 0, 0, 10, 10, Inside: "Card", Repeat: new RepeatSpec(2, 20, 0)),
            new ShapeSpec("rectangle", "Tile 2", 0, 30, 10, 10, Inside: "Card")));
        Assert.Contains("« Tile 2 » is already drawn", copies.Message);
        Assert.Equal(before, w.Fake.UpdateCount);

        await DrawOnWork(w, new ShapeSpec("rectangle", "Cell", 5, 0, 10, 10, Inside: "Card", Replace: true));
        Assert.Equal(2, w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Work")).Count(n => n.StartsWith("Cell")));
    }

    [Fact]
    public void A_replaced_name_carries_the_time_in_paris_winter_and_summer()
    {
        Assert.Equal("Home (replaced 2026-12-04 17:20)", Workspace.ReplacedName("Home", new DateTimeOffset(2026, 12, 4, 16, 20, 0, TimeSpan.Zero)));
        Assert.Equal("Home (replaced 2026-07-01 12:05)", Workspace.ReplacedName("Home", new DateTimeOffset(2026, 7, 1, 10, 5, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task Draw_repeat_continues_the_number_a_name_ends_with()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w,
            new ShapeSpec("rectangle", "Site 1", 0, 0, 10, 10, Repeat: new RepeatSpec(3, 20, 0)),
            new ShapeSpec("rectangle", "Item 08", 0, 50, 10, 10, Repeat: new RepeatSpec(3, 20, 0)));
        var names = w.Fake.ObjectNames(w.Fake.PageNamed(w.App, "Work")).Order().ToArray();
        Assert.Equal(["Item 08", "Item 09", "Item 10", "Site 1", "Site 2", "Site 3"], names);
    }

    [Fact]
    public async Task Draw_repeat_of_a_board_repeats_what_sits_inside_it_with_each_copy()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Row", 0, 0, 100, 40, Repeat: new RepeatSpec(2, 0, 50)),
            new ShapeSpec("text", "Label", 5, 5, 80, 20, Inside: "Row", Text: "Hi"));
        var page = w.Fake.PageNamed(w.App, "Work");
        Assert.Equal(50.0, Named(page, "Row 2")["y"]!.GetValue<double>());
        var labels = page.Objects.Values.Where(o => o["name"]!.GetValue<string>() == "Label").ToList();
        Assert.Equal([5.0, 55.0], labels.Select(l => l["y"]!.GetValue<double>()).Order());
        Assert.Equal(Named(page, "Row 2")["id"]!.GetValue<string>(), labels.Single(l => l["y"]!.GetValue<double>() == 55.0)["parentId"]!.GetValue<string>());
    }

    [Fact]
    public async Task Draw_repeat_with_text_sets_one_label_per_copy_and_refuses_a_wrong_length()
    {
        var w = new World();
        w.Fake.AddComponent(w.Design, "Accent", new Rect(0, 0, 120, 32));
        w.Fake.AddTextToComponent(w.Design, "Accent", "Label", "Réglages", new Rect(32, 8, 80, 16));
        await new OpenExploration(w.Api, true).RunAsync("Outpost Tools", TaskId, "Work", null, Ct);
        var draw = new Draw(w.Api, ClientProfile.Session);

        await draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Item", 0, 0, 0, 0, Component: "Accent", Repeat: new RepeatSpec(3, 0, 40, Text: ["A", "B", "C"]))], Ct);

        var page = w.Fake.PageNamed(w.App, "Work");
        var labels = new[] { "Item", "Item 2", "Item 3" }.Select(n =>
            Runs(page.Objects.Values.Single(o => o["parentId"]?.GetValue<string>() == Named(page, n)["id"]!.GetValue<string>() && Runs(o).Any())).Single());
        Assert.Equal(["A", "B", "C"], labels);

        var wrong = await Assert.ThrowsAsync<ArgumentException>(() => draw.RunAsync("Outpost Tools", "Work",
            [new ShapeSpec("component", "Other", 200, 0, 0, 0, Component: "Accent", Repeat: new RepeatSpec(3, 0, 40, Text: ["A", "B"]))], Ct));
        Assert.Contains("« Other »", wrong.Message);
    }

    [Fact]
    public async Task Draw_repeat_names_the_faulty_copy_and_refuses_a_count_out_of_range_and_draws_nothing()
    {
        var w = await WorldWithExploration();
        var before = w.Fake.UpdateCount;
        var faulty = await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w,
            new ShapeSpec("text", "Tile", 0, 0, 30, 30, Repeat: new RepeatSpec(2, 10, 0))));
        Assert.Contains("« Tile »", faulty.Message);
        Assert.Contains("« Tile 2 »", faulty.Message);
        var few = await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w, new ShapeSpec("rectangle", "Tile", 0, 0, 30, 30, Repeat: new RepeatSpec(1, 10, 0))));
        Assert.Contains("from 2 to 50", few.Message);
        var many = await Assert.ThrowsAsync<ArgumentException>(() => DrawOnWork(w, new ShapeSpec("rectangle", "Tile", 0, 0, 30, 30, Repeat: new RepeatSpec(51, 10, 0))));
        Assert.Contains("from 2 to 50", many.Message);
        Assert.Equal(before, w.Fake.UpdateCount);
    }

    [Fact]
    public async Task A_replaced_board_is_named_with_the_time_find_designs_lists_it_last_as_hidden_and_show_boards_counts_it()
    {
        var w = await WorldWithExploration();
        await DrawOnWork(w, new ShapeSpec("board", "Screen", 0, 0, 100, 100));
        await DrawOnWork(w, new ShapeSpec("board", "Screen", 0, 0, 120, 100, Replace: true));
        await DrawOnWork(w, new ShapeSpec("board", "Other", 300, 0, 100, 100));

        var page = w.Fake.PageNamed(w.App, "Work");
        var hidden = page.Objects.Values.Single(o => o["hidden"]?.GetValue<bool>() == true)["name"]!.GetValue<string>();
        Assert.Matches(@"^Screen \(replaced \d{4}-\d{2}-\d{2} \d{2}:\d{2}\)$", hidden);

        var found = (await new FindDesigns(w.Api).RunAsync("Outpost Tools", Ct)).Split((char)10).Where(l => l.Contains("page « Work »")).ToList();
        var boardLines = found.Where(l => l.StartsWith("board ")).ToList();
        Assert.Equal(2, boardLines.Count);
        Assert.DoesNotContain(hidden, string.Join(" ", found));
        Assert.Single(found, l => l.StartsWith("1 hidden boards (replaced or hidden); find_designs with hidden: true lists them"));

        var all = (await new FindDesigns(w.Api).RunAsync("Outpost Tools", Ct, hidden: true)).Split((char)10).Where(l => l.StartsWith("board ") && l.Contains("page « Work »")).ToList();
        Assert.Equal(3, all.Count);
        Assert.DoesNotContain("(hidden)", all[0] + all[1]);
        Assert.StartsWith($"board « {hidden} » (hidden) · ", all[2]);

        var (text, _) = await new ShowBoards(w.Api, new OneImage()).RunAsync("Outpost Tools", "Work", null, Ct);
        Assert.Contains("1 hidden boards left out", text);
        Assert.DoesNotContain(hidden, text);
    }
}
