using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;
using Xunit;

namespace PenpotMcp.Tests;

[Trait("Category", "unit")]
public class BuildersTests
{
    private static readonly Guid Page = Guid.NewGuid();
    private static readonly Rect R = new(20, 30, 100, 50);

    private static List<string> Required(string key) =>
        Fixtures.Json("shape-required.json")[key]!.AsArray().Select(n => n!.GetValue<string>()).ToList();

    private static void AssertHasRequired(JsonObject change, string shapeKey)
    {
        foreach (var key in Required("addObjChange")) Assert.True(change.ContainsKey(key), $"change lacks {key}");
        var obj = change["obj"]!.AsObject();
        foreach (var key in Required(shapeKey)) Assert.True(obj.ContainsKey(key), $"{shapeKey} lacks {key}");
    }

    [Fact]
    public void Board_holds_every_required_attribute()
    {
        var change = Shapes.Board(Guid.NewGuid(), Page, Shapes.Root, "Couverture", R, "#FFFFFF");
        AssertHasRequired(change, "frame");
        Assert.Equal("frame", change["obj"]!["type"]!.GetValue<string>());
        Assert.Empty(change["obj"]!["shapes"]!.AsArray());
    }

    [Fact]
    public void Rectangle_holds_every_required_attribute()
    {
        var change = Shapes.Rectangle(Guid.NewGuid(), Page, Fixtures.Board, "Fond", R, "#B1B2B5");
        AssertHasRequired(change, "rect");
    }

    [Fact]
    public void Text_holds_every_required_attribute_and_string_font_sizes()
    {
        var change = Shapes.Text(Guid.NewGuid(), Page, Fixtures.Board, "Titre", R, "Hello", 16);
        AssertHasRequired(change, "text");
        var leaf = change["obj"]!["content"]!["children"]![0]!["children"]![0]!["children"]![0]!;
        Assert.Equal("16", leaf["fontSize"]!.GetValue<string>());
        Assert.Equal("400", leaf["fontWeight"]!.GetValue<string>());
        Assert.Equal("sourcesanspro", leaf["fontFamily"]!.GetValue<string>());
        Assert.Equal("Hello", leaf["text"]!.GetValue<string>());
        Assert.Equal("fixed", change["obj"]!["growType"]!.GetValue<string>());
    }

    [Fact]
    public void Frame_id_is_the_parent_board_or_the_root()
    {
        var top = Shapes.Rectangle(Guid.NewGuid(), Page, Shapes.Root, "a", R, "#000000");
        var inner = Shapes.Rectangle(Guid.NewGuid(), Page, Fixtures.Board, "b", R, "#000000");
        Assert.Equal(Guid.Empty.ToString(), top["frameId"]!.GetValue<string>());
        Assert.Equal(Fixtures.Board.ToString(), inner["frameId"]!.GetValue<string>());
        Assert.Equal(Fixtures.Board.ToString(), inner["obj"]!["frameId"]!.GetValue<string>());
    }

    [Fact]
    public void Geometry_has_selrect_points_and_identity_transforms()
    {
        var obj = Shapes.Rectangle(Guid.NewGuid(), Page, Shapes.Root, "a", R, "#000000")["obj"]!;
        var sel = obj["selrect"]!.AsObject();
        Assert.Equal(8, sel.Count);
        Assert.Equal(120, sel["x2"]!.GetValue<double>());
        Assert.Equal(80, sel["y2"]!.GetValue<double>());
        var points = obj["points"]!.AsArray();
        Assert.Equal(4, points.Count);
        Assert.Equal(120, points[2]!["x"]!.GetValue<double>());
        Assert.Equal(80, points[3]!["y"]!.GetValue<double>());
        Assert.Equal(1, obj["transform"]!["a"]!.GetValue<int>());
        Assert.Equal(0, obj["transformInverse"]!["b"]!.GetValue<int>());
    }

    [Fact]
    public void Thumbnail_uses_kebab_case_attr_and_null_to_clear()
    {
        var on = PageChanges.SetThumbnail(Fixtures.Board, Page, true);
        var off = PageChanges.SetThumbnail(Fixtures.Board, Page, false);
        Assert.Equal("use-for-thumbnail", on["operations"]![0]!["attr"]!.GetValue<string>());
        Assert.True(on["operations"]![0]!["val"]!.GetValue<bool>());
        Assert.Null(off["operations"]![0]!["val"]);
    }

    [Fact]
    public void PageCopy_orders_parents_first_and_never_copies_the_root()
    {
        var file = LoadFile();
        var target = Guid.NewGuid();
        var changes = PageCopy.CopyInto(target, file.Objects(Fixtures.Page1));

        Assert.Equal(3, changes.Count);
        var ids = changes.Select(c => Guid.Parse(c["id"]!.GetValue<string>())).ToList();
        Assert.DoesNotContain(Guid.Empty, ids);
        Assert.Equal(Fixtures.Board, ids[0]);
        Assert.Equal([Fixtures.Rectangle, Fixtures.Text], ids.Skip(1).ToArray());
        Assert.All(changes, c =>
        {
            Assert.Equal("add-obj", c["type"]!.GetValue<string>());
            Assert.Equal(target.ToString(), c["pageId"]!.GetValue<string>());
            Assert.Equal(c["obj"]!["parentId"]!.GetValue<string>(), c["parentId"]!.GetValue<string>());
            Assert.Equal(c["obj"]!["frameId"]!.GetValue<string>(), c["frameId"]!.GetValue<string>());
            Assert.False(c["obj"]!.AsObject().ContainsKey("useForThumbnail"));
        });
        // the source is untouched
        Assert.True(file.Objects(Fixtures.Page1)[Fixtures.Board].ContainsKey("useForThumbnail"));
    }

    [Fact]
    public void ComponentInstance_gives_fresh_ids_keeps_shapeRef_and_translates()
    {
        var mains = LoadFile().Objects(Fixtures.Page1);
        var library = Guid.NewGuid();
        var component = Guid.NewGuid();
        var target = Guid.NewGuid();
        var parent = Guid.NewGuid();
        mains[Fixtures.Board]["mainInstance"] = true;
        mains[Fixtures.Board]["touched"] = new JsonArray("x");

        var changes = ComponentInstance.Instantiate(target, parent, parent, 500, 600, library, component, mains, Fixtures.Board);

        Assert.Equal(3, changes.Count);
        var objs = changes.Select(c => c["obj"]!.AsObject()).ToList();
        var originals = new[] { Fixtures.Board, Fixtures.Rectangle, Fixtures.Text };
        for (var i = 0; i < 3; i++)
        {
            Assert.NotEqual(originals[i].ToString(), objs[i]["id"]!.GetValue<string>());
            Assert.Equal(originals[i].ToString(), objs[i]["shapeRef"]!.GetValue<string>());
            Assert.Equal(objs[i]["id"]!.GetValue<string>(), changes[i]["id"]!.GetValue<string>());
            Assert.False(objs[i].ContainsKey("mainInstance"));
            Assert.False(objs[i].ContainsKey("touched"));
            Assert.True(changes[i]["ignoreTouched"]!.GetValue<bool>());
        }
        // component attributes on the root only
        Assert.Equal(component.ToString(), objs[0]["componentId"]!.GetValue<string>());
        Assert.Equal(library.ToString(), objs[0]["componentFile"]!.GetValue<string>());
        Assert.True(objs[0]["componentRoot"]!.GetValue<bool>());
        Assert.All(objs.Skip(1), o =>
        {
            Assert.False(o.ContainsKey("componentId"));
            Assert.False(o.ContainsKey("componentFile"));
            Assert.False(o.ContainsKey("componentRoot"));
        });
        // parents remapped inside the copy
        Assert.Equal(parent.ToString(), objs[0]["parentId"]!.GetValue<string>());
        Assert.Equal(objs[0]["id"]!.GetValue<string>(), objs[1]["parentId"]!.GetValue<string>());
        Assert.Equal(objs[0]["id"]!.GetValue<string>(), objs[2]["frameId"]!.GetValue<string>());
        Assert.Equal([objs[1]["id"]!.GetValue<string>(), objs[2]["id"]!.GetValue<string>()],
            objs[0]["shapes"]!.AsArray().Select(n => n!.GetValue<string>()).ToArray());
        // translation by (500-0, 600-0): rect was at 20,20
        Assert.Equal(500, objs[0]["x"]!.GetValue<double>());
        Assert.Equal(520, objs[1]["x"]!.GetValue<double>());
        Assert.Equal(620, objs[1]["y"]!.GetValue<double>());
        Assert.Equal(620, objs[1]["selrect"]!["y"]!.GetValue<double>());
        Assert.Equal(670, objs[1]["selrect"]!["y2"]!.GetValue<double>());
        Assert.Equal(620, objs[1]["points"]![2]!["x"]!.GetValue<double>());
        // the originals are untouched
        Assert.Equal(20, mains[Fixtures.Rectangle]["x"]!.GetValue<double>());
    }

    [Fact]
    public void No_builder_produces_a_deletion()
    {
        var file = LoadFile();
        var all = new List<JsonObject>
        {
            Shapes.Board(Guid.NewGuid(), Page, Shapes.Root, "b", R, "#FFFFFF"),
            Shapes.Rectangle(Guid.NewGuid(), Page, Shapes.Root, "r", R, "#FFFFFF"),
            Shapes.Text(Guid.NewGuid(), Page, Shapes.Root, "t", R, "t", 12),
            PageChanges.AddPage(Guid.NewGuid(), "p"),
            PageChanges.RenamePage(Guid.NewGuid(), "p"),
            PageChanges.MovePage(Guid.NewGuid(), 1),
            PageChanges.SetThumbnail(Guid.NewGuid(), Page, true),
            PageChanges.SetThumbnail(Guid.NewGuid(), Page, false),
        };
        all.AddRange(PageCopy.CopyInto(Page, file.Objects(Fixtures.Page1)));
        all.AddRange(ComponentInstance.Instantiate(Page, Shapes.Root, Shapes.Root, 0, 0, Guid.NewGuid(), Guid.NewGuid(),
            file.Objects(Fixtures.Page1), Fixtures.Board));

        Assert.All(all, c => Assert.DoesNotMatch("^del-", c["type"]!.GetValue<string>()));
        Assert.DoesNotContain(typeof(PageChanges).GetMethods().Select(m => m.Name), n => n.Contains("Delete") || n.Contains("Del"));
    }

    private static PenpotFile LoadFile() => PenpotFile.From(JsonNode.Parse(Fixtures.Reply("get-file.json")));
}

[Trait("Category", "unit")]
public class FileLayoutTests
{
    private static PageInfo P(string name) => new(Guid.NewGuid(), name);

    private static readonly PageInfo Cover = P(PageNames.Cover), Sep1 = P(PageNames.Separator), Refs = P(PageNames.References),
        Ref1 = P("Composants"), Sep2 = P(PageNames.Separator), Wip = P(PageNames.WorkInProgress), Task1 = P("Tâche 1"),
        Sep3 = P(PageNames.Separator), Arch = P(PageNames.Archives), Old1 = P("Vieille");

    private static FileLayout WellFormed() =>
        new([Cover, Sep1, Refs, Ref1, Sep2, Wip, Task1, Sep3, Arch, Old1]);

    [Fact]
    public void Finds_sections_in_a_well_formed_list()
    {
        var layout = WellFormed();
        Assert.True(layout.IsWellFormed);
        Assert.Empty(layout.MissingTitles);
        Assert.Equal(Section.Cover, layout.SectionOf(Cover.Id));
        Assert.Equal(Section.References, layout.SectionOf(Ref1.Id));
        Assert.Equal(Section.WorkInProgress, layout.SectionOf(Task1.Id));
        Assert.Equal(Section.Archives, layout.SectionOf(Old1.Id));
        Assert.Equal([Ref1], layout.PagesIn(Section.References));
        Assert.Equal([Task1], layout.PagesIn(Section.WorkInProgress));
        Assert.Equal([Old1], layout.PagesIn(Section.Archives));
        Assert.Equal([Cover], layout.PagesIn(Section.Cover));
    }

    [Fact]
    public void Computes_slots()
    {
        var layout = WellFormed();
        Assert.Equal(4, layout.IndexEndOfReferences);   // before Sep2
        Assert.Equal(7, layout.IndexForNewExploration); // before Sep3
        Assert.Equal(9, layout.IndexTopOfArchives);     // right after the Archives title
    }

    [Fact]
    public void Reports_missing_titles()
    {
        var layout = new FileLayout([Cover, Sep1, Refs]);
        Assert.False(layout.IsWellFormed);
        Assert.Equal([PageNames.WorkInProgress, PageNames.Archives], layout.MissingTitles);
        Assert.Throws<InvalidOperationException>(() => layout.IndexForNewExploration);
    }

    [Fact]
    public void Titles_out_of_order_are_not_well_formed()
    {
        Assert.False(new FileLayout([Cover, Wip, Refs, Arch]).IsWellFormed);
    }

    [Fact]
    public void A_separator_written_with_long_dashes_still_closes_a_section()
    {
        var oldSep = P("———");
        var layout = new FileLayout([Cover, oldSep, Refs, Ref1, P("———"), Wip, Task1, P("---"), Arch, Old1]);
        Assert.True(layout.IsWellFormed);
        Assert.Equal([Ref1], layout.PagesIn(Section.References));
        Assert.Equal([Task1], layout.PagesIn(Section.WorkInProgress));
        Assert.Equal(7, layout.IndexForNewExploration);
    }

    [Fact]
    public void A_set_of_touched_goes_as_a_transit_set_of_keywords()
    {
        var change = ComponentChanges.ModObj(Guid.NewGuid(), Guid.NewGuid(), ("touched", new System.Text.Json.Nodes.JsonArray("content-group")));
        var encoded = Transit.Encode(change)!.ToJsonString();
        Assert.Contains("{\"~#set\":[\"~:content-group\"]}", encoded);
    }

    [Fact]
    public void A_move_to_a_place_in_the_stack_sends_its_ids_as_transit_uuids()
    {
        var (page, parent, shape) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var encoded = Transit.Encode(ComponentChanges.MovObjects(page, parent, shape, 0))!.ToJsonString();
        Assert.Contains($"\"~:page-id\":\"~u{page}\"", encoded);
        Assert.Contains($"\"~:parent-id\":\"~u{parent}\"", encoded);
        Assert.Contains($"\"~:shapes\":[\"~u{shape}\"]", encoded);
    }

    [Fact]
    public void A_moved_selrect_and_points_go_as_penpot_records()
    {
        var change = ComponentChanges.ModObj(Guid.NewGuid(), Guid.NewGuid(), Shapes.Placed(new Rect(1, 2, 3, 4)));
        var encoded = Transit.Encode(change)!.ToJsonString();
        Assert.Contains("{\"~#rect\":{\"~:x\":1,\"~:y\":2,\"~:width\":3,\"~:height\":4,\"~:x1\":1,\"~:y1\":2,\"~:x2\":4,\"~:y2\":6}}", encoded);
        Assert.Contains("[{\"~#point\":{\"~:x\":1,\"~:y\":2}},{\"~#point\":{\"~:x\":4,\"~:y\":2}}", encoded);
    }
}
