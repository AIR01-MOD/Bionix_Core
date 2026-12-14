using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Bionix.Core;

/// <summary>Removes BioniXe save data before the mod is disabled, without touching the original save.</summary>
internal static class BionixSaveCleanup
{
    internal sealed class Result
    {
        public int ImplantsRemoved;
        public int NaturalPartsRestored;
        public int ObjectsRemoved;
        public int ReferencesRemoved;
    }

    private static bool IsBionixName(string value) =>
        value?.StartsWith("Bionix", StringComparison.OrdinalIgnoreCase) == true;

    private static bool IsBionixClass(XElement node) =>
        ((string)node.Attribute("Class"))?.StartsWith("Bionix.Core.", StringComparison.Ordinal) == true;

    private static bool IsBionixObject(XElement node) =>
        IsBionixClass(node) || IsBionixName((string)node.Element("def"));

    private static (string body, int index)? Part(XElement hediff)
    {
        XElement part = hediff.Element("part");
        if (part == null || !int.TryParse((string)part.Element("index"), out int index)) return null;
        string body = (string)part.Element("body");
        return string.IsNullOrEmpty(body) ? null : (body, index);
    }

    /// <summary>Transforms an XML document. The resolver returns the target body part and all its descendants.</summary>
    internal static Result Clean(XDocument document, Func<string, int, HashSet<int>> descendants,
        Func<string, int, bool> isEnergySocket)
    {
        if (document.Root?.Name.LocalName != "savegame") throw new InvalidDataException("Not a RimWorld savegame.");
        var result = new Result();
        var removedThingIds = new HashSet<string>(StringComparer.Ordinal);

        // AddedPart surgery marks its child parts missing. Clear those markers
        // with the implant so a removed BioniXe arm restores its natural fingers.
        foreach (XElement hediffs in document.Descendants("hediffs").ToList())
        {
            var restored = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            foreach (XElement hediff in hediffs.Elements("li").Where(h =>
                         (string)h.Attribute("Class") == "Bionix.Core.Hediff_BionixLimb"))
            {
                var part = Part(hediff) ?? throw new InvalidDataException("A BioniXe limb has no saved body part.");
                HashSet<int> indices = descendants(part.body, part.index)
                    ?? throw new InvalidDataException($"Unknown body part: {part.body} #{part.index}");
                if (!restored.TryGetValue(part.body, out HashSet<int> existing))
                    restored[part.body] = existing = new HashSet<int>();
                existing.UnionWith(indices);
                result.NaturalPartsRestored++;
            }
            foreach (XElement missing in hediffs.Elements("li").Where(h =>
                         (string)h.Element("def") == "MissingBodyPart").ToList())
            {
                var part = Part(missing);
                if (part.HasValue && restored.TryGetValue(part.Value.body, out HashSet<int> indices)
                    && indices.Contains(part.Value.index))
                { missing.Remove(); result.ReferencesRemoved++; }
            }
            // The mod adds this extra body part at load time. Any injury or
            // implant on it becomes an invalid body index after uninstalling.
            foreach (XElement hediff in hediffs.Elements("li").ToList())
            {
                var part = Part(hediff);
                if (part.HasValue && isEnergySocket(part.Value.body, part.Value.index))
                { hediff.Remove(); result.ReferencesRemoved++; }
            }
        }

        // Research progress is stored as parallel key/value arrays. Both entries
        // must be removed at the same index to keep the dictionary loadable.
        foreach (XElement keys in document.Descendants("keys").ToList())
        {
            XElement values = keys.Parent?.Element("values");
            if (values == null) continue;
            var keyItems = keys.Elements("li").ToList();
            var valueItems = values.Elements("li").ToList();
            foreach (int i in Enumerable.Range(0, keyItems.Count).Reverse())
            {
                if (!IsBionixName(keyItems[i].Value.Trim())) continue;
                if (i >= valueItems.Count) throw new InvalidDataException("Save dictionary has mismatched keys and values.");
                keyItems[i].Remove(); valueItems[i].Remove(); result.ReferencesRemoved++;
            }
        }

        foreach (XElement node in document.Descendants().Where(IsBionixObject).ToList())
        {
            if (node.Parent == null) continue;
            string id = (string)node.Element("id");
            if (!string.IsNullOrEmpty(id)) removedThingIds.Add(id);
            if (node.Parent.Name.LocalName == "hediffs") result.ImplantsRemoved++;
            else result.ObjectsRemoved++;
            node.Remove();
        }

        // Bills and drug policy entries refer to defs rather than owned Things.
        foreach (XElement node in document.Descendants().Where(e =>
                     (e.Name.LocalName == "recipe" || e.Name.LocalName == "drug")
                     && IsBionixName(e.Value.Trim())).ToList())
        {
            if (node.Parent?.Parent == null) continue;
            node.Parent.Remove(); result.ReferencesRemoved++;
        }

        // Remove optional def lists and clear references to removed buildings/items.
        foreach (XElement node in document.Descendants().Where(e => !e.HasElements).ToList())
        {
            if (node.Parent == null) continue;
            string value = node.Value.Trim();
            if (node.Name.LocalName == "li" && IsBionixName(value))
            { node.Remove(); result.ReferencesRemoved++; }
            else if (removedThingIds.Contains(value))
            {
                if (node.Name.LocalName == "li") node.Remove();
                else node.Value = "null";
                result.ReferencesRemoved++;
            }
        }

        XElement meta = document.Root.Element("meta");
        foreach (XElement id in meta?.Element("modIds")?.Elements("li").Where(e =>
                     string.Equals(e.Value.Trim(), "bionix.core", StringComparison.OrdinalIgnoreCase)).ToList()
                     ?? Enumerable.Empty<XElement>()) id.Remove();
        foreach (XElement name in meta?.Element("modNames")?.Elements("li").Where(e =>
                     string.Equals(e.Value.Trim(), "BioniXe Core", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(e.Value.Trim(), "BioniXe — Modular Bionics", StringComparison.OrdinalIgnoreCase)).ToList()
                     ?? Enumerable.Empty<XElement>()) name.Remove();

        // Refuse to create an apparently clean copy while a BioniXe def/class is
        // still serialized in an unknown structure. Future save formats fail safe.
        XElement leftover = document.Descendants().FirstOrDefault(e => IsBionixClass(e)
            || (!e.HasElements && IsBionixName(e.Value.Trim())));
        if (leftover != null)
            throw new InvalidDataException($"Unrecognized BioniXe reference: <{leftover.Name.LocalName}>.");
        return result;
    }

    internal static Result CreateCopy(string sourcePath, string destinationPath,
        Func<string, int, HashSet<int>> descendants, Func<string, int, bool> isEnergySocket)
    {
        var document = XDocument.Load(sourcePath, LoadOptions.PreserveWhitespace);
        Result result = Clean(document, descendants, isEnergySocket);
        string temporary = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(true), Indent = false, CloseOutput = false
            })) document.Save(writer);
            File.Move(temporary, destinationPath);
            return result;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
