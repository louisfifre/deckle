using System.Text.Json.Nodes;
using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "integration")]
public class SchemaAdminGesturesTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    static SchemaAdminGestures NewGestures(FakeAnytypeServer server)
    {
        var client = new AnytypeApiClient(server.Credentials);
        var aliases = new AnytypeSpaceAliases(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["home"] = FakeAnytypeServer.Space,
            });
        return new SchemaAdminGestures(client, aliases);
    }

    static JsonObject EmptyList() => new() { ["data"] = new JsonArray() };

    static JsonObject Page(JsonArray data, bool hasMore = false) => new()
    {
        ["data"] = data,
        ["pagination"] = new JsonObject { ["has_more"] = hasMore },
    };

    static JsonObject ExistingType(
        string name = "Pièce",
        string pluralName = "Pièces",
        JsonArray? properties = null,
        JsonObject? icon = null)
    {
        var type = new JsonObject
        {
            ["id"] = "bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            ["key"] = "piece",
            ["name"] = name,
            ["plural_name"] = pluralName,
            ["layout"] = "basic",
            ["properties"] = properties ?? new JsonArray(),
        };
        if (icon is not null)
            type["icon"] = icon;
        return type;
    }

    static JsonObject TypeManifest(JsonObject? icon = null)
    {
        var type = new JsonObject
        {
            ["key"] = "piece",
            ["name"] = "Pièce",
        };
        if (icon is not null)
            type["icon"] = icon;
        return new JsonObject { ["types"] = new JsonArray { type } };
    }

    static JsonObject ExistingProperty() => new()
    {
        ["id"] = "prop-etat",
        ["key"] = "etat_identification",
        ["name"] = "État d'identification",
        ["format"] = "select",
    };

    static JsonObject ExistingTag() => new()
    {
        ["id"] = "tag-confirme",
        ["name"] = "Confirmé",
        ["color"] = "grey",
    };

    static JsonObject OtherType() => new()
    {
        ["id"] = "type-autre",
        ["key"] = "autre",
        ["name"] = "Autre",
        ["plural_name"] = "Autres",
        ["layout"] = "basic",
        ["properties"] = new JsonArray(),
    };

    static JsonObject OtherProperty() => new()
    {
        ["id"] = "prop-autre",
        ["key"] = "autre_propriete",
        ["name"] = "Autre propriété",
        ["format"] = "text",
    };

    static JsonObject OtherTag() => new()
    {
        ["id"] = "tag-autre",
        ["name"] = "Autre",
        ["color"] = "grey",
    };

    static JsonObject Manifest() => new()
    {
        ["properties"] = new JsonArray
        {
            new JsonObject
            {
                ["key"] = "etat_identification",
                ["name"] = "État d'identification",
                ["format"] = "select",
                ["tags"] = new JsonArray
                {
                    new JsonObject { ["key"] = "confirme", ["name"] = "Confirmé" },
                },
            },
        },
        ["types"] = new JsonArray
        {
            new JsonObject
            {
                ["key"] = "piece",
                ["name"] = "Pièce",
                ["plural_name"] = "Pièces",
                ["layout"] = "basic",
                ["properties"] = new JsonArray { "etat_identification" },
            },
        },
    };

    [Fact]
    public async Task PreviewReportsAdditiveActionsWithoutWriting()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.Contains("create_property", digest);
        Assert.Contains("create_tag", digest);
        Assert.Contains("create_type", digest);
        Assert.Contains("attach_property", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewReturnsTheTypedPlanAndItsTextFallbackTogether()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());

        SchemaPreviewResult result = await NewGestures(server)
            .PreviewResultAsync("home", Manifest(), Ct);

        Assert.Equal("home", result.SpaceAlias);
        Assert.Equal(64, result.PreviewId.Length);
        Assert.Collection(
            result.Actions,
            action => Assert.Equal("create_property", action.Kind),
            action => Assert.Equal("create_tag", action.Kind),
            action => Assert.Equal("create_type", action.Kind),
            action => Assert.Equal("attach_property", action.Kind));
        Assert.Empty(result.Conflicts);
        Assert.Empty(result.SkippedConflicts);
        Assert.Contains($"Preview {result.PreviewId}", result.Digest);
        Assert.Contains("create_property", result.Digest);
        Assert.DoesNotContain(server.Requests, request => request.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewIdIsDeterministicAcrossGestureInstances()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());

        string first = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);
        string second = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.Equal(PreviewId(first), PreviewId(second));
    }

    [Fact]
    public async Task PreviewDoesNotReattachExistingPropertyReferencedById()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-etat" }) }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain("attach_property", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewDoesNotReattachExistingPropertyReferencedByKey()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "etat_identification" }) }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain("attach_property", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewDoesNotRecreateExistingTagMatchedByName()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListPropertyTags("prop-etat", Page(new JsonArray { ExistingTag() }));

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain("create_tag", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewReadsEveryPaginatedSchemaPage()
    {
        using var server = new FakeAnytypeServer();
        // Each first page carries a row of its own: an empty page that still
        // claims more is a stuck server, not a page to follow.
        server.OnListTypes(Page(new JsonArray { OtherType() }, hasMore: true));
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-etat" }) }));
        server.OnListProperties(Page(new JsonArray { OtherProperty() }, hasMore: true));
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain("create_property", digest);
        Assert.DoesNotContain("create_type", digest);
        Assert.DoesNotContain("attach_property", digest);
    }

    [Fact]
    public async Task PreviewReadsEveryPaginatedTagPage()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListPropertyTags("prop-etat", Page(new JsonArray { OtherTag() }, hasMore: true));
        server.OnListPropertyTags("prop-etat", Page(new JsonArray { ExistingTag() }));

        string digest = await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain("create_tag", digest);
    }

    [Fact]
    public async Task PreviewRejectsDuplicateTypeKeysBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["types"] = new JsonArray
            {
                new JsonObject { ["key"] = "piece", ["name"] = "Pièce" },
                new JsonObject { ["key"] = "piece", ["name"] = "Autre pièce" },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("Doublon", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewRejectsUnknownManifestFieldsBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["properties"] = new JsonArray
            {
                new JsonObject
                {
                    ["key"] = "etat_identification",
                    ["name"] = "État d'identification",
                    ["format"] = "select",
                    ["unexpected"] = true,
                },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("Champ inconnu", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewRejectsAnytypeLayoutsThatCannotCreateTypes()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["types"] = new JsonArray
            {
                new JsonObject { ["key"] = "piece", ["name"] = "Pièce", ["layout"] = "page" },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("Layout inconnu", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewAcceptsCollectionLayoutSupportedByTheAnytypeApi()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        JsonObject manifest = new()
        {
            ["types"] = new JsonArray
            {
                new JsonObject
                {
                    ["key"] = "niveau",
                    ["name"] = "Niveau",
                    ["layout"] = "collection",
                },
            },
        };

        string digest = await NewGestures(server).PreviewAsync("home", manifest, Ct);

        Assert.Contains("create_type · niveau", digest);
        Assert.DoesNotContain(server.Requests, request => request.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewKeepsTypeIconOptional()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", TypeManifest(), Ct);

        Assert.Contains("create_type · piece", digest);
        Assert.DoesNotContain("set_icon", digest);
    }

    [Fact]
    public async Task PreviewParsesBuiltInAndEmojiIcons()
    {
        using var builtInServer = new FakeAnytypeServer();
        builtInServer.OnListTypes(EmptyList());
        builtInServer.OnListProperties(EmptyList());
        string builtIn = await NewGestures(builtInServer).PreviewAsync(
            "home",
            TypeManifest(new JsonObject
            {
                ["format"] = "icon",
                ["name"] = "home",
                ["color"] = "blue",
            }),
            Ct);

        using var emojiServer = new FakeAnytypeServer();
        emojiServer.OnListTypes(EmptyList());
        emojiServer.OnListProperties(EmptyList());
        string emoji = await NewGestures(emojiServer).PreviewAsync(
            "home",
            TypeManifest(new JsonObject { ["format"] = "emoji", ["emoji"] = "🚪" }),
            Ct);

        Assert.Contains("set_icon · piece · icon:home:blue", builtIn);
        Assert.Contains("set_icon · piece · emoji:🚪", emoji);
    }

    [Fact]
    public async Task PreviewRejectsUnknownBuiltInIconNameBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            NewGestures(server).PreviewAsync(
                "home",
                TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "front-door" }),
                Ct));

        Assert.Contains("Nom d’icône Anytype inconnu", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewRejectsUnknownIconColorBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            NewGestures(server).PreviewAsync(
                "home",
                TypeManifest(new JsonObject
                {
                    ["format"] = "icon",
                    ["name"] = "home",
                    ["color"] = "green",
                }),
                Ct));

        Assert.Contains("Couleur d’icône Anytype inconnue", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewReportsExistingIconAsSkippedConflict()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(icon: new JsonObject
            {
                ["format"] = "icon",
                ["name"] = "home",
                ["color"] = "grey",
            }),
        }));
        server.OnListProperties(EmptyList());

        string digest = await NewGestures(server).PreviewAsync(
            "home",
            TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "bed" }),
            Ct);

        Assert.Contains("Conflits ignorés (additif seulement)", digest);
        Assert.Contains("icône existante icon:home:grey, demandée icon:bed", digest);
        Assert.DoesNotContain("Actions :\n- set_icon", digest);
        Assert.DoesNotContain(server.Requests, request => request.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewStaysSilentWhenTheExistingIconIsTheRequestedOne()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(icon: new JsonObject
            {
                ["format"] = "icon",
                ["name"] = "home",
                ["color"] = "blue",
            }),
        }));
        server.OnListProperties(EmptyList());

        string digest = await NewGestures(server).PreviewAsync(
            "home",
            TypeManifest(new JsonObject
            {
                ["format"] = "icon",
                ["name"] = "home",
                ["color"] = "blue",
            }),
            Ct);

        Assert.Contains("Rien à faire", digest);
        Assert.DoesNotContain("Conflits ignorés", digest);
    }

    [Fact]
    public async Task InspectIncludesCurrentTypeIcon()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(icon: new JsonObject { ["format"] = "emoji", ["emoji"] = "🚪" }),
        }));
        server.OnListProperties(EmptyList());

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        Assert.Contains("piece · Pièce · basic · emoji:🚪", digest);
    }

    static JsonObject PriorityProperty() => new()
    {
        ["id"] = "prop-prio",
        ["key"] = "priorite",
        ["name"] = "Priorité",
        ["format"] = "select",
    };

    // The object_type document v2 serves for a type: one dataview block whose
    // views carry what the app stores, default fields omitted (measured shape,
    // 2026-11-04).
    static JsonObject V2TypeList(params (string Key, string Name)[] types) => new()
    {
        ["data"] = new JsonArray(types
            .Select(t => (JsonNode)new JsonObject { ["key"] = t.Key, ["name"] = t.Name })
            .ToArray()),
        ["has_more"] = false,
    };

    static JsonObject PieceTypeDocument(string id = "bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") => new()
    {
        ["kind"] = "object_type",
        ["id"] = id,
        ["blocks"] = new JsonArray
        {
            new JsonObject
            {
                ["id"] = "dataview",
                ["type"] = "dataview",
                ["views"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["id"] = "all",
                        ["name"] = "Tous",
                        ["wrap_content"] = true,
                        ["sorts"] = new JsonArray
                        {
                            new JsonObject { ["property"] = "created_date", ["direction"] = "desc", ["empty_placement"] = "end" },
                        },
                        ["filters"] = new JsonArray
                        {
                            new JsonObject { ["property"] = "done", ["condition"] = "equal", ["value"] = false },
                            new JsonObject
                            {
                                ["operator"] = "or",
                                ["filters"] = new JsonArray
                                {
                                    new JsonObject { ["property"] = "etat_identification", ["condition"] = "in", ["value"] = new JsonArray { "Confirmé" } },
                                    new JsonObject { ["property"] = "due_date", ["condition"] = "less", ["date_preset"] = "today" },
                                },
                            },
                        },
                        ["columns"] = new JsonArray
                        {
                            new JsonObject { ["property"] = "name", ["width"] = 300 },
                            new JsonObject { ["property"] = "etat_identification", ["hidden"] = true },
                            new JsonObject { ["property"] = "priorite" },
                            new JsonObject { ["property"] = "tag" },
                        },
                    },
                    new JsonObject
                    {
                        ["id"] = "00a25",
                        ["type"] = "kanban",
                        ["name"] = "Par priorité",
                        ["group_by"] = "priorite",
                        ["card_size"] = "medium",
                        ["sorts"] = new JsonArray { new JsonObject { ["property"] = "name" } },
                        ["columns"] = new JsonArray { new JsonObject { ["property"] = "name" } },
                        ["groups"] = new JsonArray
                        {
                            new JsonObject { ["id"] = "empty", ["hidden"] = true },
                            new JsonObject { ["id"] = "opt-5", ["background_color"] = "red" },
                            new JsonObject { ["id"] = "opt-gone" },
                        },
                        ["object_orders"] = new JsonArray { new JsonObject { ["group_id"] = "opt-5" } },
                    },
                },
            },
        },
    };

    [Fact]
    public async Task InspectRendersOptionsViewsAndWhatTheApiLeavesOut()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), PriorityProperty() }));
        server.OnListPropertyTags("prop-etat", Page(new JsonArray { ExistingTag() }));
        server.OnListPropertyTags("prop-prio", Page(new JsonArray
        {
            new JsonObject { ["id"] = "opt-5", ["key"] = "5", ["name"] = "5", ["color"] = "red" },
            new JsonObject { ["id"] = "opt-0", ["key"] = "zero", ["name"] = "0", ["color"] = "grey" },
        }));
        server.OnV2Get("types", V2TypeList(("piece", "Pièce")));
        server.OnV2Get("types/piece", PieceTypeDocument());
        server.OnV2Search(new JsonObject
        {
            ["data"] = new JsonArray { new JsonObject { ["id"] = "q1", ["name"] = "Archives", ["type"] = "query" } },
            ["has_more"] = false,
        });
        server.OnV2Search(new JsonObject { ["data"] = new JsonArray(), ["has_more"] = false });
        server.OnV2Get("queries/q1/views", new JsonObject
        {
            ["data"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "default", ["type"] = "list", ["name"] = "Tous",
                    ["columns"] = new JsonArray { new JsonObject { ["property"] = "name" } },
                },
            },
            ["has_more"] = false,
        });

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        string[] lines = digest.Split('\n');
        Assert.Contains("- priorite · Priorité · select", lines);
        Assert.Contains("  - 5 · 5 · red", lines);
        Assert.Contains("  - zero · 0 · grey", lines);
        Assert.Contains("  - (sans clé) · Confirmé · grey", lines);
        Assert.True(
            Array.IndexOf(lines, "  - 5 · 5 · red") < Array.IndexOf(lines, "  - zero · 0 · grey"),
            "Options keep the order v1 serves.");

        Assert.Contains("- piece · Pièce · 2 vues", lines);
        Assert.Contains("  1. Tous · table", lines);
        Assert.Contains("     filtres : done equal false ; (etat_identification in [Confirmé] or due_date less (today))", lines);
        Assert.Contains("     tris : created_date desc, vides en fin", lines);
        Assert.Contains("     colonnes affichées : name, priorite, tag · 1 masquée", lines);
        Assert.Contains("     réglages : wrap_content=true", lines);
        Assert.Contains("  2. Par priorité · kanban · groupé par priorite", lines);
        Assert.Contains("     tris : name asc", lines);
        Assert.Contains("     groupes : (vide) masqué · 5 red · opt-gone", lines);
        Assert.Contains("     ordre manuel des cartes : 1 groupe", lines);
        Assert.Contains("     réglages : card_size=medium", lines);

        Assert.Contains("Ensembles et collections : 1", lines);
        Assert.Contains("- Archives · query · q1 · 1 vue", lines);
        Assert.Contains("  1. Tous · list", lines);

        Assert.Contains("Non rendu par l'API :", lines);
        Assert.Contains("Colonnes dont la propriété est absente de la liste : name, tag", lines);
        Assert.DoesNotContain(server.Requests, r => r.Method != "GET" && !r.Path.EndsWith("/search", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InspectStopsReadingViewsOnceV2RefusesTheKey()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(), OtherType() }));
        server.OnListProperties(EmptyList());
        server.OnV2Get("types", V2TypeList(("autre", "Autre"), ("piece", "Pièce")));
        server.OnV2Get(
            "types/autre",
            new JsonObject { ["status"] = 403, ["code"] = "forbidden", ["message"] = "v1 key" },
            status: 403);

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        Assert.Contains("non lues : l'API v2 refuse cette clé (HTTP 403 forbidden)", digest);
        Assert.DoesNotContain(server.Requests, r => r.Path.EndsWith("/types/piece", StringComparison.Ordinal));
        Assert.DoesNotContain(server.Requests, r => r.Path.StartsWith("/v2/", StringComparison.Ordinal) && r.Path.EndsWith("/search", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InspectNamesATypeWhoseViewsCannotBeReadAndGoesOn()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(), OtherType() }));
        server.OnListProperties(EmptyList());
        server.OnV2Get("types", V2TypeList(("autre", "Autre"), ("piece", "Pièce")));
        server.OnV2Get("types/autre", new JsonObject { ["code"] = "not_found" }, status: 404);
        server.OnV2Get("types/piece", PieceTypeDocument());

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        Assert.Contains("- autre · Autre · vues illisibles : HTTP 404 not_found", digest);
        Assert.Contains("- piece · Pièce · 2 vues", digest);
    }

    // Measured on dev, 2026-11-04: the v1 key `contact` is ambiguous on v2,
    // whose own key for the space's Contact is a hex id. The views are read by
    // the v2 key and shown under the v1 key the document's id points back to.
    [Fact]
    public async Task InspectReadsViewsByTheV2KeyAndShowsItBesideTheV1Key()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { OtherType() }));
        server.OnListProperties(EmptyList());
        server.OnV2Get("types", V2TypeList(("698c39e0341c163a60acc2e9", "Autre")));
        server.OnV2Get("types/698c39e0341c163a60acc2e9", PieceTypeDocument(id: "type-autre"));

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        Assert.Contains("- autre (clé v2 698c39e0341c163a60acc2e9) · Autre · 2 vues", digest);
        Assert.DoesNotContain(server.Requests, r => r.Path.EndsWith("/v2/spaces/test-space/types/autre", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InspectSaysOnceThatV2RefusedTheKeyWhenTheTypeListIsRefused()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnV2Get("types", new JsonObject { ["code"] = "forbidden" }, status: 403);

        string digest = await NewGestures(server).InspectAsync("home", Ct);

        Assert.Contains("non lues : l'API v2 refuse cette clé (HTTP 403 forbidden)", digest);
        Assert.DoesNotContain(server.Requests, r => r.Path.EndsWith("/types/piece", StringComparison.Ordinal));
        Assert.DoesNotContain("Ensembles et collections", digest);
    }

    [Fact]
    public async Task PreviewRejectsNonStringTypeLayoutBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["types"] = new JsonArray
            {
                new JsonObject { ["key"] = "piece", ["name"] = "Pièce", ["layout"] = 42 },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("doit être une string", ex.Message);
        Assert.Empty(server.Requests);
    }


    [Fact]
    public async Task ApplyRequiresConfirmTrueBeforeLookingUpPreview()
    {
        using var server = new FakeAnytypeServer();

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server).ApplyAsync(
                "home", "deadbeef", Manifest(), confirm: false, Ct));

        Assert.Contains("confirm:true", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task ApplyCreatesMissingSchemaAndAttachesProperties()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPostProperty(new JsonObject
        {
            ["id"] = "prop-etat",
            ["key"] = "etat_identification",
            ["name"] = "État d'identification",
            ["format"] = "select",
        });
        server.OnPostPropertyTag("prop-etat", new JsonObject
        {
            ["id"] = "tag-confirme",
            ["key"] = "confirme",
            ["name"] = "Confirmé",
            ["color"] = "grey",
        });
        server.OnPostType(new JsonObject
        {
            ["id"] = "bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            ["key"] = "piece",
            ["name"] = "Pièce",
            ["plural_name"] = "Pièces",
            ["layout"] = "basic",
        });

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync("home", Manifest(), Ct);
        string previewId = PreviewId(preview);

        // A fresh gesture instance proves that apply depends only on the
        // manifest + deterministic preview contract, not process memory.
        string digest = await NewGestures(server).ApplyAsync(
            "home", previewId, Manifest(), confirm: true, Ct);

        Assert.Contains("propriété créée etat_identification", digest);
        Assert.Contains("tag créé etat_identification:Confirmé", digest);
        Assert.Contains("type créé piece", digest);
        Assert.DoesNotContain("propriétés attachées à piece", digest);

        JsonObject property = server.Requests
            .Where(r => r.Method == "POST" && r.Path.EndsWith("/properties", StringComparison.Ordinal))
            .Select(r => (JsonObject)JsonNode.Parse(r.Body)!)
            .Single();
        Assert.Equal("etat_identification", property["key"]!.GetValue<string>());
        Assert.Equal("select", property["format"]!.GetValue<string>());

        // A tag whose key the manifest declares is created under that key, so
        // the key the code speaks is the one the space holds.
        JsonObject tag = server.Requests
            .Where(r => r.Method == "POST" && r.Path.EndsWith("/tags", StringComparison.Ordinal))
            .Select(r => (JsonObject)JsonNode.Parse(r.Body)!)
            .Single();
        Assert.Equal("confirme", tag["key"]!.GetValue<string>());
        Assert.Equal("Confirmé", tag["name"]!.GetValue<string>());

        JsonObject typeCreate = server.Requests
            .Where(r => r.Method == "POST" && r.Path.EndsWith("/types", StringComparison.Ordinal))
            .Select(r => (JsonObject)JsonNode.Parse(r.Body)!)
            .Single();
        Assert.Equal("basic", typeCreate["layout"]!.GetValue<string>());
        Assert.Equal("Pièces", typeCreate["plural_name"]!.GetValue<string>());
        JsonArray links = Assert.IsType<JsonArray>(typeCreate["properties"]);
        JsonObject link = Assert.IsType<JsonObject>(Assert.Single(links));
        Assert.Equal("etat_identification", link["key"]!.GetValue<string>());
        Assert.Equal("État d'identification", link["name"]!.GetValue<string>());
        Assert.Equal("select", link["format"]!.GetValue<string>());
        Assert.DoesNotContain(server.Requests, r => r.Method == "PATCH");
    }

    [Fact]
    public async Task ApplyRenamesAnExistingTypeToTheManifestNameBeforeAttachingProperties()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(name: "Nom live") }));
        server.OnListProperties(EmptyList());
        server.OnPostProperty(new JsonObject
        {
            ["id"] = "prop-etat",
            ["key"] = "etat_identification",
            ["name"] = "État d'identification",
            ["format"] = "select",
        });
        server.OnPostPropertyTag("prop-etat", new JsonObject
        {
            ["id"] = "tag-confirme",
            ["key"] = "confirme",
            ["name"] = "Confirmé",
            ["color"] = "grey",
        });
        server.OnPatchType("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", ExistingType(name: "Nom live"));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync("home", Manifest(), Ct);
        string previewId = PreviewId(preview);

        await gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct);

        // The rename goes first, then the property attach carries the new name.
        Assert.Equal(2, server.Requests.Count(r => r.Method == "PATCH"));
        JsonObject typePatch = server.LastBodyFor("PATCH");
        Assert.Equal("Pièce", typePatch["name"]!.GetValue<string>());
        Assert.Equal("Pièces", typePatch["plural_name"]!.GetValue<string>());
        JsonArray links = Assert.IsType<JsonArray>(typePatch["properties"]);
        JsonObject link = Assert.IsType<JsonObject>(Assert.Single(links));
        Assert.Equal("etat_identification", link["key"]!.GetValue<string>());
        Assert.Equal("État d'identification", link["name"]!.GetValue<string>());
        Assert.Equal("select", link["format"]!.GetValue<string>());
    }

    [Fact]
    public async Task PreviewPlansARenameForAnExistingTypeAndPropertyWhoseNameDiffers()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(name: "Piece", pluralName: "Pieces", properties: new JsonArray { "prop-etat", "prop-notes" }),
        }));
        server.OnListProperties(Page(new JsonArray
        {
            new JsonObject
            {
                ["id"] = "prop-etat", ["key"] = "etat_identification", ["name"] = "Status", ["format"] = "select",
            },
            NotesProperty(),
        }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", OrderedManifest(), Ct);

        Assert.Contains("rename · property:etat_identification · État d'identification", digest);
        Assert.Contains("rename · type:piece · Pièce", digest);
        Assert.DoesNotContain("rename · property:notes", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task ApplyRenamesAnExistingPropertyToTheManifestName()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(properties: new JsonArray { "prop-etat", "prop-notes" }),
        }));
        server.OnListProperties(Page(new JsonArray
        {
            new JsonObject
            {
                ["id"] = "prop-etat", ["key"] = "etat_identification", ["name"] = "Status", ["format"] = "select",
            },
            NotesProperty(),
        }));
        server.OnListPropertyTags("prop-etat", EmptyList());
        server.OnPatchProperty("prop-etat", ExistingProperty());

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", OrderedManifest(), Ct));
        string outcome = await gestures.ApplyAsync("home", previewId, OrderedManifest(), confirm: true, Ct);

        JsonObject patch = server.LastBodyFor("PATCH");
        Assert.Equal("État d'identification", patch["name"]!.GetValue<string>());
        Assert.Contains("propriété renommée etat_identification", outcome);
    }

    // On a space a person created, the bot is an editor and Anytype refuses it the
    // rename of a native property (403, « PM trial 2026-11-15 », 2026-11-15): the
    // first write of the build, which stopped the whole run before anything was
    // written.
    [Fact, Trait("Category", "regression")]
    public async Task ApplyGoesOnWhenTheServerRefusesToRenameANativeProperty()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(properties: new JsonArray { "prop-etat", "prop-notes" }),
        }));
        server.OnListProperties(Page(new JsonArray
        {
            new JsonObject
            {
                ["id"] = "prop-etat", ["key"] = "etat_identification", ["name"] = "Status", ["format"] = "select",
            },
            NotesProperty(),
        }));
        server.OnListPropertyTags("prop-etat", EmptyList());
        server.OnPatchProperty("prop-etat",
            new JsonObject { ["message"] = "failed to update property", ["code"] = "forbidden" }, status: 403);

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", OrderedManifest(), Ct));
        string outcome = await gestures.ApplyAsync("home", previewId, OrderedManifest(), confirm: true, Ct);

        Assert.Contains("refusé (403) : renommer la propriété etat_identification · Status → État d'identification", outcome);
        Assert.DoesNotContain("propriété renommée", outcome);
    }

    [Fact, Trait("Category", "regression")]
    public async Task ApplyStillCreatesWhatComesAfterARefusedTypeRename()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(name: "Nom live") }));
        server.OnListProperties(EmptyList());
        server.OnPostProperty(new JsonObject
        {
            ["id"] = "prop-etat",
            ["key"] = "etat_identification",
            ["name"] = "État d'identification",
            ["format"] = "select",
        });
        server.OnPostPropertyTag("prop-etat", new JsonObject
        {
            ["id"] = "tag-confirme",
            ["key"] = "confirme",
            ["name"] = "Confirmé",
            ["color"] = "grey",
        });
        server.OnPatchType("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", new JsonObject { ["message"] = "failed to update type" }, status: 403);

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", Manifest(), Ct));
        string outcome = await gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct);

        Assert.Contains("refusé (403) : renommer le type piece", outcome);
        Assert.Contains("propriété créée etat_identification", outcome);
        Assert.Contains("tag créé etat_identification:Confirmé", outcome);
        Assert.Contains("refusé (403) : aligner le type piece", outcome);
    }

    [Fact]
    public async Task ApplyStopsWhenTheServerRefusesACreation()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnPostProperty(new JsonObject { ["message"] = "forbidden" }, status: 403);

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", Manifest(), Ct));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct));
        Assert.Contains("Rien n'a été écrit avant l'erreur", ex.Message);
    }

    [Fact]
    public async Task PreviewRefusesToCreateANativeTypeTheSpaceNoLongerHolds()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        string nativeKey = SchemaPlanner.NativeTypeKeys.First();
        var manifest = new JsonObject
        {
            ["types"] = new JsonArray { new JsonObject { ["key"] = nativeKey, ["name"] = "Tâche" } },
        };

        SchemaPreviewResult preview = await NewGestures(server).PreviewResultAsync("home", manifest, Ct);

        string conflict = Assert.Single(preview.Conflicts);
        Assert.Contains($"type {nativeKey}", conflict);
        Assert.DoesNotContain(preview.Actions, a => a.Kind == "create_type");
    }

    [Fact]
    public async Task ApplyStopsWhenAnytypeKeepsAnotherKeyThanTheOneAsked()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPostProperty(ExistingProperty());
        server.OnPostPropertyTag("prop-etat", ExistingTag());
        server.OnPostType(new JsonObject
        {
            ["id"] = "bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", ["key"] = "piece_2", ["name"] = "Pièce",
            ["plural_name"] = "Pièces", ["layout"] = "basic",
        });

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", Manifest(), Ct));
        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct));

        Assert.Contains("piece_2", ex.Message);
        Assert.Contains("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", ex.Message);
        Assert.DoesNotContain(server.Requests, r => r.Method == "PATCH");
    }

    [Fact]
    public async Task ApplyThatFailsSaysWhatItWroteBeforeTheError()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPostProperty(ExistingProperty());
        server.OnPostPropertyTag("prop-etat", ExistingTag());
        // No route for POST /types: the type creation fails after two writes.

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", Manifest(), Ct));
        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct));

        Assert.Contains("propriété créée etat_identification", ex.Message);
        Assert.Contains("tag créé etat_identification:Confirmé", ex.Message);
        Assert.DoesNotContain("type créé", ex.Message);
        Assert.NotNull(ex.InnerException);
        Assert.Contains(ex.InnerException.Message, ex.Message);
    }

    [Fact]
    public async Task PreviewPlansNoRenameWhenTheNamesAlreadyMatch()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-etat", "prop-notes" }) }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), NotesProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", OrderedManifest(), Ct);

        Assert.DoesNotContain("rename", digest);
    }

    [Fact]
    public async Task ApplyCreatesTypeWithThePreviewedIcon()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPostType(ExistingType(icon: new JsonObject
        {
            ["format"] = "icon",
            ["name"] = "home",
        }));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync(
            "home",
            TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "home" }),
            Ct);
        string previewId = PreviewId(preview);

        string digest = await gestures.ApplyAsync(
            "home", previewId,
            TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "home" }),
            confirm: true, Ct);

        Assert.Contains("set_icon · piece · icon:home", preview);
        Assert.Contains("icône définie piece · icon:home", digest);
        JsonObject create = server.Requests
            .Where(request => request.Method == "POST" && request.Path.EndsWith("/types", StringComparison.Ordinal))
            .Select(request => (JsonObject)JsonNode.Parse(request.Body)!)
            .Single();
        JsonObject icon = Assert.IsType<JsonObject>(create["icon"]);
        Assert.Equal("icon", icon["format"]!.GetValue<string>());
        Assert.Equal("home", icon["name"]!.GetValue<string>());
        Assert.Null(icon["color"]);
        Assert.DoesNotContain(server.Requests, request => request.Method == "PATCH");
    }

    [Fact]
    public async Task ApplySetsIconOnlyWhenExistingTypeHasNone()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPatchType("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", ExistingType(icon: new JsonObject
        {
            ["format"] = "emoji",
            ["emoji"] = "🚪",
        }));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync(
            "home",
            TypeManifest(new JsonObject { ["format"] = "emoji", ["emoji"] = "🚪" }),
            Ct);
        string previewId = PreviewId(preview);

        string digest = await gestures.ApplyAsync(
            "home", previewId,
            TypeManifest(new JsonObject { ["format"] = "emoji", ["emoji"] = "🚪" }),
            confirm: true, Ct);

        Assert.Contains("set_icon · piece · emoji:🚪", preview);
        Assert.Contains("icône définie piece · emoji:🚪", digest);
        JsonObject patchBody = server.LastBodyFor("PATCH");
        JsonObject icon = Assert.IsType<JsonObject>(patchBody["icon"]);
        Assert.Equal("emoji", icon["format"]!.GetValue<string>());
        Assert.Equal("🚪", icon["emoji"]!.GetValue<string>());
        Assert.Single(server.Requests, request => request.Method == "PATCH");
    }

    [Fact]
    public async Task ApplyReplacesADifferingIconWhenTheRunReplacesWhatDiffers()
    {
        using var server = new FakeAnytypeServer();
        JsonObject live = ExistingType(icon: new JsonObject
        {
            ["format"] = "icon",
            ["name"] = "hammer",
            ["color"] = "orange",
        });
        server.OnListTypes(Page(new JsonArray { live.DeepClone() }));
        server.OnListTypes(Page(new JsonArray { live.DeepClone() }));
        server.OnListProperties(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPatchType("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", live.DeepClone().AsObject());

        var gestures = NewGestures(server);
        JsonObject manifest = TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "bed" });
        SchemaPreviewResult preview = await gestures.PreviewResultAsync("home", manifest, Ct, replaceDiffering: true);

        string digest = await gestures.ApplyAsync(
            "home", preview.PreviewId, manifest, confirm: true, Ct, replaceDiffering: true);

        Assert.Contains("icône définie piece · icon:bed", digest);
        JsonObject icon = Assert.IsType<JsonObject>(server.LastBodyFor("PATCH")["icon"]);
        Assert.Equal("bed", icon["name"]!.GetValue<string>());
        Assert.Single(server.Requests, request => request.Method == "PATCH");
    }

    [Fact]
    public async Task PreviewListsADifferingIconAndDescriptionAsActionsOnlyWhenTheRunReplacesWhatDiffers()
    {
        static FakeAnytypeServer Server()
        {
            var server = new FakeAnytypeServer();
            server.OnListTypes(Page(new JsonArray
            {
                ExistingType(icon: new JsonObject { ["format"] = "icon", ["name"] = "home", ["color"] = "grey" }),
            }));
            server.OnListProperties(EmptyList());
            server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace("Ancien texte"));
            return server;
        }
        JsonObject manifest = TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "bed" });
        manifest["types"]![0]!["description"] = "Nouveau texte";

        using (FakeAnytypeServer server = Server())
        {
            SchemaPreviewResult kept = await NewGestures(server).PreviewResultAsync("home", manifest, Ct);
            Assert.DoesNotContain(kept.Actions, a => a.Kind is "set_icon" or "set_description");
            Assert.Equal(2, kept.SkippedConflicts.Count);
        }
        using (FakeAnytypeServer server = Server())
        {
            SchemaPreviewResult replaced = await NewGestures(server).PreviewResultAsync(
                "home", manifest, Ct, replaceDiffering: true);
            Assert.Contains(replaced.Actions, a => a.Kind == "set_icon" && a.Key == "piece");
            Assert.Contains(replaced.Actions, a => a.Kind == "set_description" && a.Key == "piece");
            Assert.Empty(replaced.SkippedConflicts);
        }
    }

    [Fact]
    public async Task ApplyRefusesWhenTheLivePlanChangedAfterPreview()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(icon: new JsonObject
            {
                ["format"] = "icon",
                ["name"] = "home",
                ["color"] = "grey",
            }),
        }));
        server.OnListProperties(EmptyList());
        server.OnListProperties(EmptyList());

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync(
            "home",
            TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "bed" }),
            Ct);
        string previewId = PreviewId(preview);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gestures.ApplyAsync(
                "home", previewId,
                TypeManifest(new JsonObject { ["format"] = "icon", ["name"] = "bed" }),
                confirm: true, Ct));

        Assert.Contains("set_icon · piece · icon:bed", preview);
        Assert.Contains("Relance schema_preview", error.Message);
        Assert.DoesNotContain(server.Requests, request => request.Method == "PATCH");
    }

    // ── Type descriptions ─────────────────────────────────────────────────────

    // The GET /objects/{id} face of the type, as the snapshot reader consults
    // it: a description only ever appears in the object's properties array —
    // the types surface has no such field in either direction.
    static JsonObject TypeObjectFace(string? description)
    {
        var properties = new JsonArray();
        if (description is not null)
            properties.Add(new JsonObject
            {
                ["key"] = "description",
                ["format"] = "text",
                ["name"] = "Description",
                ["text"] = description,
            });
        return new JsonObject
        {
            ["object"] = new JsonObject
            {
                ["id"] = "bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                ["properties"] = properties,
            },
        };
    }

    static JsonObject DescriptionManifest(string description) => new()
    {
        ["types"] = new JsonArray
        {
            new JsonObject
            {
                ["key"] = "piece",
                ["name"] = "Pièce",
                ["plural_name"] = "Pièces",
                ["description"] = description,
            },
        },
    };

    [Fact]
    public async Task PreviewPlansTheDescriptionWhenTheLiveTypeHasNone()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace(null));

        string digest = await NewGestures(server).PreviewAsync(
            "home", DescriptionManifest("Espace physique de la maison"), Ct);

        Assert.Contains("set_description · piece · Espace physique de la maison", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewSkipsADifferingLiveDescriptionAsConflict()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace("Autre texte, posé en app"));

        string digest = await NewGestures(server).PreviewAsync(
            "home", DescriptionManifest("Espace physique de la maison"), Ct);

        Assert.Contains("Conflits ignorés", digest);
        Assert.Contains(
            "set_description · piece · description existante « Autre texte, posé en app », "
            + "demandée « Espace physique de la maison »",
            digest);
        Assert.Contains("Rien à faire", digest);
    }

    [Fact]
    public async Task PreviewPlansNothingWhenTheLiveDescriptionMatches()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace("Espace physique de la maison"));

        string digest = await NewGestures(server).PreviewAsync(
            "home", DescriptionManifest("Espace physique de la maison"), Ct);

        Assert.Contains("Rien à faire", digest);
        Assert.DoesNotContain("set_description", digest);
    }

    [Fact]
    public async Task ApplyWritesTheDescriptionThroughTheObjectSurface()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListTypes(Page(new JsonArray { ExistingType() }));
        server.OnListProperties(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace(null));
        server.OnGetObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace(null));
        server.OnPatchObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace("Espace physique de la maison"));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync(
            "home", DescriptionManifest("Espace physique de la maison"), Ct);
        string previewId = PreviewId(preview);

        string digest = await gestures.ApplyAsync(
            "home", previewId, DescriptionManifest("Espace physique de la maison"),
            confirm: true, Ct);

        Assert.Contains("description définie piece", digest);
        JsonObject patch = server.LastBodyFor("PATCH");
        JsonArray properties = Assert.IsType<JsonArray>(patch["properties"]);
        JsonObject property = Assert.IsType<JsonObject>(Assert.Single(properties));
        Assert.Equal("description", property["key"]!.GetValue<string>());
        Assert.Equal("Espace physique de la maison", property["text"]!.GetValue<string>());
        Assert.Single(server.Requests, request => request.Method == "PATCH");
        Assert.EndsWith("/objects/bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", server.Requests.Single(r => r.Method == "PATCH").Path);
    }

    [Fact]
    public async Task ApplyWritesTheDescriptionOfAFreshlyCreatedType()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnPostType(ExistingType());
        server.OnPatchObject("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", TypeObjectFace("Espace physique de la maison"));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync(
            "home", DescriptionManifest("Espace physique de la maison"), Ct);

        string digest = await gestures.ApplyAsync(
            "home", PreviewId(preview), DescriptionManifest("Espace physique de la maison"),
            confirm: true, Ct);

        Assert.Contains("create_type · piece", preview);
        Assert.Contains("set_description · piece · Espace physique de la maison", preview);
        Assert.Contains("type créé piece", digest);
        Assert.Contains("description définie piece", digest);
        JsonObject patch = server.LastBodyFor("PATCH");
        JsonObject property = Assert.IsType<JsonObject>(
            Assert.Single(Assert.IsType<JsonArray>(patch["properties"])));
        Assert.Equal("description", property["key"]!.GetValue<string>());
        Assert.Equal("Espace physique de la maison", property["text"]!.GetValue<string>());
    }

    // ── Sections ──────────────────────────────────────────────────────────────

    const string SectionCollectionId = "bafyreicolstructureaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    // A section is one collection object (built-in type key "collection") whose
    // members are TYPE objects; the fixture declares the member type alongside.
    static JsonObject SectionManifest(bool declareType = true)
    {
        var manifest = new JsonObject
        {
            ["sections"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "Structure",
                    ["icon"] = new JsonObject
                    {
                        ["format"] = "emoji",
                        ["emoji"] = "🧱",
                    },
                    ["types"] = new JsonArray { "floor" },
                },
            },
        };
        if (declareType)
            manifest["types"] = new JsonArray
            {
                new JsonObject { ["key"] = "floor", ["name"] = "Espace" },
            };
        return manifest;
    }

    static JsonObject ExistingFloorType() => new()
    {
        ["id"] = "type-floor",
        ["key"] = "floor",
        ["name"] = "Espace",
        ["plural_name"] = "Espaces",
        ["layout"] = "basic",
        ["properties"] = new JsonArray(),
    };

    // Search hit for the section collection. The search filter asks for the
    // built-in "collection" type; the hit carries type.key like the live API.
    static JsonObject CollectionHit(
        string name = "Structure",
        string id = SectionCollectionId) => new()
    {
        ["id"] = id,
        ["name"] = name,
        ["type"] = new JsonObject { ["key"] = "collection" },
    };

    // Preview reads issue one POST /search for sections; only that POST is a read.
    static bool IsWrite(FakeAnytypeServer.Received request) =>
        request.Method == "PATCH"
        || (request.Method == "POST" && !request.Path.EndsWith("/search", StringComparison.Ordinal));

    [Fact]
    public async Task PreviewReportsSectionCreationWithoutWriting()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnSearch(EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", SectionManifest(), Ct);

        Assert.Contains("Sections :", digest);
        Assert.Contains("Structure · création", digest);
        Assert.Contains("create_section · Structure", digest);
        Assert.Contains("add_to_section · Structure:floor", digest);
        Assert.DoesNotContain(server.Requests, IsWrite);
    }

    [Fact]
    public async Task PreviewReportsSectionReuseWhenACollectionBearsTheExactName()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingFloorType() }));
        server.OnListProperties(EmptyList());
        server.OnSearch(Page(new JsonArray { CollectionHit() }));

        string digest = await NewGestures(server).PreviewAsync(
            "home", SectionManifest(declareType: false), Ct);

        Assert.Contains("Structure · réutilisation de la collection existante", digest);
        Assert.DoesNotContain("create_section", digest);
        Assert.Contains("add_to_section · Structure:floor", digest);
        Assert.DoesNotContain(server.Requests, IsWrite);
    }

    [Fact]
    public async Task PreviewIdChangesWhenTheReusedSectionTargetChanges()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingFloorType() }));
        server.OnListProperties(EmptyList());
        server.OnSearch(Page(new JsonArray { CollectionHit(id: "bafyreicollectionaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa") }));
        server.OnSearch(Page(new JsonArray { CollectionHit(id: "bafyreicollectionbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb") }));

        string first = await NewGestures(server).PreviewAsync(
            "home", SectionManifest(declareType: false), Ct);
        string second = await NewGestures(server).PreviewAsync(
            "home", SectionManifest(declareType: false), Ct);

        Assert.NotEqual(PreviewId(first), PreviewId(second));
    }

    [Fact]
    public async Task PreviewRejectsSectionTypeUnknownInManifestAndSpace()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnSearch(EmptyList());

        string digest = await NewGestures(server).PreviewAsync(
            "home", SectionManifest(declareType: false), Ct);

        Assert.Contains("Conflits :", digest);
        Assert.Contains("section Structure : type demandé inconnu floor", digest);
        Assert.DoesNotContain(server.Requests, IsWrite);
    }

    [Fact]
    public async Task PreviewWithoutSectionsDoesNotSearchCollections()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());

        await NewGestures(server).PreviewAsync("home", Manifest(), Ct);

        Assert.DoesNotContain(
            server.Requests,
            request => request.Path.EndsWith("/search", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PreviewRejectsSectionWithoutTypeKeysBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["sections"] = new JsonArray
            {
                new JsonObject { ["name"] = "Structure", ["types"] = new JsonArray() },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("au moins une clé de type", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task PreviewRejectsNamedIconOnSectionBeforeReadingAnytype()
    {
        using var server = new FakeAnytypeServer();
        JsonObject manifest = new()
        {
            ["sections"] = new JsonArray
            {
                new JsonObject
                {
                    ["name"] = "Structure",
                    ["icon"] = new JsonObject
                    {
                        ["format"] = "icon",
                        ["name"] = "cube",
                        ["color"] = "grey",
                    },
                    ["types"] = new JsonArray { "floor" },
                },
            },
        };

        ArgumentException ex = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server).PreviewAsync("home", manifest, Ct));

        Assert.Contains("icône nommée", ex.Message);
        Assert.Contains("emoji", ex.Message);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task ApplyCreatesSectionCollectionWithIconAndAddsMemberTypes()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(EmptyList());
        server.OnListProperties(EmptyList());
        server.OnSearch(EmptyList());
        server.OnPostType(ExistingFloorType());
        server.OnPostObject(new JsonObject
        {
            ["object"] = new JsonObject { ["id"] = SectionCollectionId, ["name"] = "Structure" },
        });
        server.OnPostListObjects(SectionCollectionId, "\"Objects added successfully\"");

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync("home", SectionManifest(), Ct);
        string previewId = preview.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];

        string digest = await gestures.ApplyAsync(
            "home", previewId, SectionManifest(), confirm: true, Ct);

        Assert.Contains("type créé floor", digest);
        Assert.Contains("section créée Structure", digest);
        Assert.Contains("icône définie Structure · emoji:🧱", digest);
        Assert.Contains("types ajoutés à Structure · floor", digest);

        JsonObject create = server.Requests
            .Where(r => r.Method == "POST" && r.Path.EndsWith("/objects", StringComparison.Ordinal)
                && !r.Path.Contains("/lists/", StringComparison.Ordinal))
            .Select(r => (JsonObject)JsonNode.Parse(r.Body)!)
            .Single();
        Assert.Equal("collection", create["type_key"]!.GetValue<string>());
        Assert.Equal("Structure", create["name"]!.GetValue<string>());
        JsonObject icon = Assert.IsType<JsonObject>(create["icon"]);
        Assert.Equal("emoji", icon["format"]!.GetValue<string>());
        Assert.Equal("🧱", icon["emoji"]!.GetValue<string>());

        FakeAnytypeServer.Received memberAdd = Assert.Single(
            server.Requests,
            r => r.Method == "POST"
                && r.Path.EndsWith($"/lists/{SectionCollectionId}/objects", StringComparison.Ordinal));
        JsonObject memberBody = Assert.IsType<JsonObject>(JsonNode.Parse(memberAdd.Body));
        JsonArray members = Assert.IsType<JsonArray>(memberBody["objects"]);
        Assert.Equal(["type-floor"], members.Select(node => node!.GetValue<string>()));
    }

    [Fact]
    public async Task SecondApplyReusesTheSectionAndOnlyReassertsMembers()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingFloorType() }));
        server.OnListProperties(EmptyList());
        server.OnSearch(Page(new JsonArray { CollectionHit() }));
        server.OnPostListObjects(SectionCollectionId, "\"Objects added successfully\"");

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync("home", SectionManifest(), Ct);
        string previewId = preview.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];

        string digest = await gestures.ApplyAsync(
            "home", previewId, SectionManifest(), confirm: true, Ct);

        Assert.DoesNotContain("section créée", digest);
        Assert.Contains("types ajoutés à Structure · floor", digest);
        Assert.DoesNotContain(
            server.Requests,
            r => r.Method == "POST" && r.Path.EndsWith("/objects", StringComparison.Ordinal)
                && !r.Path.Contains("/lists/", StringComparison.Ordinal));
        Assert.DoesNotContain(
            server.Requests,
            r => r.Method == "POST" && r.Path.EndsWith("/types", StringComparison.Ordinal));
        Assert.Single(
            server.Requests,
            r => r.Method == "POST"
                && r.Path.EndsWith($"/lists/{SectionCollectionId}/objects", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ApplyRefusesWhenLiveStateNeedsActionsThatWereNotPreviewed()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-etat" }) }));
        server.OnListTypes(EmptyList());
        server.OnListProperties(Page(new JsonArray { ExistingProperty() }));
        server.OnListProperties(EmptyList());
        server.OnListPropertyTags("prop-etat", Page(new JsonArray { ExistingTag() }));

        var gestures = NewGestures(server);
        string preview = await gestures.PreviewAsync("home", Manifest(), Ct);
        string previewId = PreviewId(preview);

        InvalidOperationException ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => gestures.ApplyAsync("home", previewId, Manifest(), confirm: true, Ct));

        Assert.Contains("Relance schema_preview", ex.Message);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }


    static JsonObject NotesProperty() => new()
    {
        ["id"] = "prop-notes",
        ["key"] = "notes",
        ["name"] = "Notes",
        ["format"] = "text",
    };

    static JsonObject ExtraProperty() => new()
    {
        ["id"] = "prop-extra",
        ["key"] = "extra",
        ["name"] = "Extra",
        ["format"] = "text",
    };

    static JsonObject OrderedManifest() => new()
    {
        ["properties"] = new JsonArray
        {
            new JsonObject
            {
                ["key"] = "etat_identification",
                ["name"] = "État d'identification",
                ["format"] = "select",
            },
            new JsonObject { ["key"] = "notes", ["name"] = "Notes", ["format"] = "text" },
        },
        ["types"] = new JsonArray
        {
            new JsonObject
            {
                ["key"] = "piece",
                ["name"] = "Pièce",
                ["plural_name"] = "Pièces",
                ["layout"] = "basic",
                ["properties"] = new JsonArray { "etat_identification", "notes" },
            },
        },
    };

    [Fact]
    public async Task PreviewPlansPropertyOrderWhenTheLiveTypeDiffersFromTheManifest()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-notes", "prop-etat" }) }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), NotesProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", OrderedManifest(), Ct);

        Assert.Contains("order_properties · piece · etat_identification notes", digest);
        Assert.DoesNotContain("attach_property", digest);
        Assert.DoesNotContain("detach_property", digest);
        Assert.DoesNotContain(server.Requests, r => r.Method is "POST" or "PATCH");
    }

    [Fact]
    public async Task PreviewPlansDetachForALivePropertyTheManifestOmits()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(properties: new JsonArray { "prop-etat", "prop-notes", "prop-extra" }),
        }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), NotesProperty(), ExtraProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", OrderedManifest(), Ct);

        Assert.Contains("detach_property · piece:extra", digest);
        Assert.DoesNotContain("order_properties", digest);
        Assert.DoesNotContain("attach_property", digest);
    }

    [Fact]
    public async Task PreviewStaysSilentWhenTheLiveListMatchesTheManifest()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray { ExistingType(properties: new JsonArray { "prop-etat", "prop-notes" }) }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), NotesProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());

        string digest = await NewGestures(server).PreviewAsync("home", OrderedManifest(), Ct);

        Assert.Contains("Rien à faire", digest);
        Assert.DoesNotContain("order_properties", digest);
        Assert.DoesNotContain("detach_property", digest);
    }

    [Fact]
    public async Task ApplyRewritesTheTypePropertyListInManifestOrder()
    {
        using var server = new FakeAnytypeServer();
        server.OnListTypes(Page(new JsonArray
        {
            ExistingType(properties: new JsonArray { "prop-extra", "prop-notes", "prop-etat" }),
        }));
        server.OnListProperties(Page(new JsonArray { ExistingProperty(), NotesProperty(), ExtraProperty() }));
        server.OnListPropertyTags("prop-etat", EmptyList());
        server.OnPatchType("bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", ExistingType(properties: new JsonArray { "prop-etat", "prop-notes" }));

        var gestures = NewGestures(server);
        string previewId = PreviewId(await gestures.PreviewAsync("home", OrderedManifest(), Ct));

        string digest = await gestures.ApplyAsync("home", previewId, OrderedManifest(), confirm: true, Ct);

        Assert.Contains("propriétés alignées sur le manifeste · piece", digest);
        JsonObject patch = server.Requests
            .Where(r => r.Method == "PATCH" && r.Path.EndsWith("/types/bafyreitypepieceaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", StringComparison.Ordinal))
            .Select(r => (JsonObject)JsonNode.Parse(r.Body)!)
            .Single();
        JsonArray links = Assert.IsType<JsonArray>(patch["properties"]);
        Assert.Equal(
            new[] { "etat_identification", "notes" },
            links.Select(link => link!["key"]!.GetValue<string>()).ToArray());
        Assert.All(links, link => Assert.False(string.IsNullOrEmpty(link!["format"]?.GetValue<string>())));
    }
    private static string PreviewId(string digest) =>
        digest.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1];
}
