using System.Xml;
using System.Xml.Linq;

namespace Deckle.Projects;

internal static class MsBuildManifest
{
    private static readonly XmlReaderSettings Settings = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
    };

    public static string? Version(string text)
    {
        using var reader = XmlReader.Create(new StringReader(text.TrimStart('﻿')), Settings);
        XDocument document = XDocument.Load(reader);
        XElement? project = document.Root;
        if (project is null || project.Name.LocalName != "Project") return null;

        List<XElement> properties = [.. project.Elements()
            .Where(e => e.Name.LocalName == "PropertyGroup")
            .SelectMany(g => g.Elements())];

        return First(properties, "Version") ?? First(properties, "VersionPrefix");
    }

    private static string? First(List<XElement> properties, string name) =>
        properties
            .Where(p => p.Name.LocalName == name)
            .Select(p => VersionText.Plain(p.Value))
            .FirstOrDefault(v => v is not null);
}
