using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml;
using Verse;

namespace Bionix.Core;

/// <summary>Builds shared BioniXe parts from alien surgery sites before defs are parsed.</summary>
public sealed class PatchOperation_BionixAlienRaces : PatchOperation
{
    private sealed class Site
    {
        public string Name;
        public string Label;
        public XmlElement Item;
        public XmlElement Hediff;
        public int Priority;
    }

    protected override bool ApplyWorker(XmlDocument xml)
    {
        var root = xml.DocumentElement;
        if (root == null) return false;
        BionixAlienOrigins.BeginGeneration();
        var definitions = root.ChildNodes.OfType<XmlElement>().ToList();
        var bodies = definitions.Where(n => n.Name == "BodyDef")
            .Where(n => !string.IsNullOrEmpty(Value(n, "defName")))
            .GroupBy(n => Value(n, "defName")).ToDictionary(g => g.Key, g => g.Last());
        var alienBodies = definitions.Where(IsHumanlikeRace)
            .Select(n => Value(n, "race/body"))
            .Where(n => !string.IsNullOrEmpty(n) && bodies.ContainsKey(n))
            .Distinct().Select(n => bodies[n]).ToList();
        if (alienBodies.Count == 0) return true;

        var parts = definitions.Where(n => n.Name == "BodyPartDef")
            .Where(n => !string.IsNullOrEmpty(Value(n, "defName")))
            .GroupBy(n => Value(n, "defName")).ToDictionary(g => g.Key, g => g.Last());
        var alienParts = new HashSet<string>(alienBodies.SelectMany(body => PartNames(body, definitions)));
        var vanillaParts = bodies.TryGetValue("Human", out var humanBody)
            ? new HashSet<string>(PartNames(humanBody, definitions)) : new HashSet<string>();
        foreach (var body in alienBodies)
        {
            // The existing HumanSocket patch owns the shared vanilla body.
            if (Value(body, "defName") == "Human") continue;
            if (PartNames(body, definitions).Contains("BionixEnergySocket")) continue;
            var core = body.SelectSingleNode("corePart") as XmlElement;
            if (core == null)
            {
                if (!body.HasAttribute("ParentName")) continue;
                core = xml.CreateElement("corePart");
                body.AppendChild(core);
            }
            var children = core.SelectSingleNode("parts") as XmlElement;
            if (children == null) { children = xml.CreateElement("parts"); core.AppendChild(children); }
            var socket = xml.CreateElement("li");
            Set(socket, "def", "BionixEnergySocket");
            Set(socket, "coverage", "0.001");
            Set(socket, "depth", "Inside");
            var groups = xml.CreateElement("groups");
            var torso = xml.CreateElement("li");
            torso.InnerText = "Torso";
            groups.AppendChild(torso);
            socket.AppendChild(groups);
            children.AppendChild(socket);
        }

        var items = definitions.Where(n => n.Name == "ThingDef")
            .Where(n => !string.IsNullOrEmpty(Value(n, "defName")))
            .GroupBy(n => Value(n, "defName")).ToDictionary(g => g.Key, g => g.Last());
        var hediffs = definitions.Where(n => n.Name == "HediffDef")
            .Where(n => !string.IsNullOrEmpty(Value(n, "defName")))
            .GroupBy(n => Value(n, "defName")).ToDictionary(g => g.Key, g => g.Last());
        var supported = new HashSet<string>(definitions.Where(n => n.Name == "RecipeDef"
                && Value(n, "defName")?.StartsWith("BionixInstall", StringComparison.Ordinal) == true)
            .SelectMany(n => n.SelectNodes("appliedOnFixedBodyParts/li")?.OfType<XmlElement>()
                .Select(p => p.InnerText.Trim()) ?? Enumerable.Empty<string>()));
        var itemInstallSites = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var installRecipe in definitions.Where(n => n.Name == "RecipeDef" && Value(n, "addsHediff") != null))
        {
            var targets = installRecipe.SelectNodes("appliedOnFixedBodyParts/li")?.OfType<XmlElement>()
                .Select(n => n.InnerText.Trim()).Where(n => n.Length > 0).ToList();
            if (targets == null || targets.Count == 0) continue;
            foreach (var ingredient in installRecipe.SelectNodes("ingredients/li/filter/thingDefs/li")?.OfType<XmlElement>()
                ?? Enumerable.Empty<XmlElement>())
            {
                string itemName = ingredient.InnerText.Trim();
                if (!itemInstallSites.TryGetValue(itemName, out var itemTargets))
                    itemInstallSites[itemName] = itemTargets = new HashSet<string>(StringComparer.Ordinal);
                itemTargets.UnionWith(targets);
            }
        }
        var sites = new Dictionary<string, List<Site>>(StringComparer.Ordinal);
        foreach (var recipe in definitions.Where(n => n.Name == "RecipeDef"))
        {
            string hediffName = Value(recipe, "addsHediff");
            if (string.IsNullOrEmpty(hediffName) || !hediffs.TryGetValue(hediffName, out var hediff)) continue;
            var targetParts = recipe.SelectNodes("appliedOnFixedBodyParts/li")?.OfType<XmlElement>()
                .Select(n => n.InnerText.Trim()).Where(n => alienParts.Contains(n) && !vanillaParts.Contains(n) && !supported.Contains(n)).ToList();
            if (targetParts == null || targetParts.Count == 0) continue;
            var candidates = recipe.SelectNodes("ingredients/li/filter/thingDefs/li")?.OfType<XmlElement>()
                .Select(n => n.InnerText.Trim()).Where(items.ContainsKey).Select(n => items[n])
                .Where(n => !Value(n, "defName").StartsWith("Bionix", StringComparison.Ordinal)
                    && itemInstallSites.TryGetValue(Value(n, "defName"), out var targets) && targets.Count == 1).ToList();
            if (candidates == null || candidates.Count == 0) continue;
            foreach (string partName in targetParts)
            {
                string label = parts.TryGetValue(partName, out var part) ? Value(part, "label") : null;
                label = string.IsNullOrWhiteSpace(label) ? partName.Split('_').Last() : label.Trim();
                string key = Key(label);
                if (key.Length == 0) continue;
                if (!sites.TryGetValue(key, out var group)) sites[key] = group = new List<Site>();
                foreach (var item in candidates)
                {
                    string name = Value(item, "defName");
                    string itemLabel = Value(item, "label") ?? name;
                    string parent = item.GetAttribute("ParentName");
                    bool bionic = name.IndexOf("bionic", StringComparison.OrdinalIgnoreCase) >= 0
                        || itemLabel.IndexOf("bionic", StringComparison.OrdinalIgnoreCase) >= 0
                        || parent.IndexOf("Bionic", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool bodyPart = parent.IndexOf("BodyPart", StringComparison.OrdinalIgnoreCase) >= 0
                        || item.SelectNodes("thingCategories/li")?.OfType<XmlElement>()
                            .Any(n => n.InnerText.Contains("BodyParts", StringComparison.OrdinalIgnoreCase)) == true;
                    int priority = bionic ? 2 : bodyPart ? 1 : 0;
                    if (priority > 0) group.Add(new Site { Name = partName, Label = label,
                        Item = item, Hediff = hediff, Priority = priority });
                }
            }
        }

        var bench = items.TryGetValue("BionixWorkbench", out var workbench) ? workbench : null;
        var benchRecipes = bench?.SelectSingleNode("recipes") as XmlElement;
        if (benchRecipes == null) return false;
        foreach (var pair in sites.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var group = pair.Value;
            if (group.Count == 0) continue;
            var model = group.FirstOrDefault(s => s.Priority == 2) ?? group[0];
            string suffix = Token(model.Label);
            if (suffix.Length == 0) continue;
            string name = "BionixAlien" + suffix + "Part";
            if (items.ContainsKey(name)) continue;
            string label = "BioniXe " + model.Label;
            string make = "BionixMakeAlien" + suffix + "Part";
            string install = "BionixInstallAlien" + suffix + "Part";
            var itemNode = Copy(items["BionixArm"], "BionixArm", name);
            Set(itemNode, "label", label);
            Set(itemNode, "description", "Shared BioniXe for alien " + model.Label + " sites. Base NiXe Energy: 100.");
            var graphic = EffectiveGraphic(model.Item, definitions);
            if (graphic != null)
            {
                var previous = itemNode.SelectSingleNode("graphicData");
                if (previous != null) itemNode.ReplaceChild(xml.ImportNode(graphic, true), previous);
            }
            Set(itemNode, "modExtensions/li/allowGenericModules", "false");
            var targetsByName = group.GroupBy(s => s.Name).ToList();
            AddOrigin(itemNode, targetsByName.Count > 1 ? "unified" : "both", group);
            BionixAlienOrigins.Register(name, targetsByName.Count > 1 ? "unified" : "both");
            root.AppendChild(itemNode);

            var hediffNode = Copy(hediffs["BionixArm"], "BionixArm", name);
            Set(hediffNode, "label", label);
            Set(hediffNode, "modExtensions/li/allowGenericModules", "false");
            root.AppendChild(hediffNode);

            var makeNode = Copy(definitions.First(n => n.Name == "RecipeDef" && Value(n, "defName") == "BionixMakeArm"), "BionixArm", name);
            Set(makeNode, "defName", make);
            Set(makeNode, "label", "make " + label);
            Set(makeNode, "jobString", "Making " + label + ".");
            root.AppendChild(makeNode);
            var entry = xml.CreateElement("li"); entry.InnerText = make; benchRecipes.AppendChild(entry);

            var installNode = Copy(definitions.First(n => n.Name == "RecipeDef" && Value(n, "defName") == "BionixInstallArm"), "BionixArm", name);
            Set(installNode, "defName", install);
            Set(installNode, "label", "install " + label);
            Set(installNode, "jobString", "Installing " + label + ".");
            var targets = installNode.SelectSingleNode("appliedOnFixedBodyParts") as XmlElement;
            targets.RemoveAll();
            foreach (string target in group.Select(s => s.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal))
            { var li = xml.CreateElement("li"); li.InnerText = target; targets.AppendChild(li); }
            root.AppendChild(installNode);

            var variants = new List<(string name, List<Site> sources)> { (name, group) };
            if (targetsByName.Count > 1)
            {
                foreach (var targetGroup in targetsByName)
                {
                    var sources = targetGroup.ToList();
                    var source = sources.FirstOrDefault(s => s.Priority == 2) ?? sources[0];
                    string specificName = "BionixAlien" + Token(targetGroup.Key) + "Part";
                    // A body part named exactly like its install site (e.g. Tail)
                    // must not replace the shared variant in DefDatabase.
                    if (specificName == name)
                        specificName = "BionixAlien" + Token(targetGroup.Key) + "IndividualPart";
                    string specificLabel = "BioniXe " + source.Label;
                    string specificMake = "BionixMake" + specificName.Substring("Bionix".Length);
                    string specificInstall = "BionixInstall" + specificName.Substring("Bionix".Length);
                    var specificItem = Copy(itemNode, name, specificName);
                    Set(specificItem, "label", specificLabel);
                    var specificGraphic = EffectiveGraphic(source.Item, definitions);
                    if (specificGraphic != null)
                        specificItem.ReplaceChild(xml.ImportNode(specificGraphic, true), specificItem.SelectSingleNode("graphicData"));
                    SetOrigin(specificItem, "individual", sources);
                    BionixAlienOrigins.Register(specificName, "individual");
                    root.AppendChild(specificItem);
                    var specificHediff = Copy(hediffNode, name, specificName);
                    Set(specificHediff, "label", specificLabel);
                    root.AppendChild(specificHediff);
                    var specificMakeNode = Copy(makeNode, name, specificName);
                    Set(specificMakeNode, "defName", specificMake);
                    Set(specificMakeNode, "label", "make " + specificLabel);
                    Set(specificMakeNode, "jobString", "Making " + specificLabel + ".");
                    root.AppendChild(specificMakeNode);
                    var specificEntry = xml.CreateElement("li"); specificEntry.InnerText = specificMake; benchRecipes.AppendChild(specificEntry);
                    var specificInstallNode = Copy(installNode, name, specificName);
                    Set(specificInstallNode, "defName", specificInstall);
                    Set(specificInstallNode, "label", "install " + specificLabel);
                    Set(specificInstallNode, "jobString", "Installing " + specificLabel + ".");
                    var specificTargets = specificInstallNode.SelectSingleNode("appliedOnFixedBodyParts") as XmlElement;
                    specificTargets.RemoveAll();
                    var specificTarget = xml.CreateElement("li"); specificTarget.InnerText = targetGroup.Key;
                    specificTargets.AppendChild(specificTarget);
                    root.AppendChild(specificInstallNode);
                    variants.Add((specificName, sources));
                }
            }
            foreach (var variant in variants)
            {
                AddModuleCompatibility(definitions, variant.name, variant.sources);
                int compatible = definitions.Count(module => module.Name == "ThingDef"
                    && Value(module, "modExtensions/li[@Class='Bionix.Core.BionixModuleExtension']/allowedParts")?
                        .Split(',').Contains(variant.name) == true);
                int maximum = compatible > 3 ? 5 : 3;
                foreach (var def in root.ChildNodes.OfType<XmlElement>().Where(n =>
                    (n.Name == "ThingDef" || n.Name == "HediffDef") && Value(n, "defName") == variant.name))
                {
                    Set(def, "modExtensions/li/defaultMaxSlots", maximum.ToString());
                    Set(def, "modExtensions/li/defaultInitialSlots", "2");
                }
            }
        }
        Log.Message($"BioniXe HAR: {alienBodies.Count} alien bodies checked, {sites.Count} shared site groups generated.");
        return true;
    }

    private static void AddOrigin(XmlElement item, string variant, List<Site> sources)
    {
        var extension = item.OwnerDocument.CreateElement("li");
        extension.SetAttribute("Class", "Bionix.Core.BionixAlienOriginExtension");
        item.SelectSingleNode("modExtensions").AppendChild(extension);
        SetOrigin(item, variant, sources);
    }

    private static void SetOrigin(XmlElement item, string variant, List<Site> sources)
    {
        var extension = item.SelectSingleNode("modExtensions/li[@Class='Bionix.Core.BionixAlienOriginExtension']") as XmlElement;
        Set(extension, "variant", variant);
        var list = extension.SelectSingleNode("sourceItems") as XmlElement;
        if (list == null) { list = item.OwnerDocument.CreateElement("sourceItems"); extension.AppendChild(list); }
        list.RemoveAll();
        foreach (string source in sources.Select(s => Value(s.Item, "defName")).Distinct())
        { var li = item.OwnerDocument.CreateElement("li"); li.InnerText = source; list.AppendChild(li); }
    }

    private static void AddModuleCompatibility(List<XmlElement> definitions, string name, List<Site> sources)
    {
        var sourceStats = new HashSet<string>(sources.SelectMany(s => s.Hediff.SelectNodes(".//statFactors/*|.//statOffsets/*")?
            .OfType<XmlElement>().Select(n => n.Name) ?? Enumerable.Empty<string>()));
        var sourceCaps = new HashSet<string>(sources.SelectMany(s => s.Hediff.SelectNodes(".//capMods/li/capacity")?
            .OfType<XmlElement>().Select(n => n.InnerText.Trim()) ?? Enumerable.Empty<string>()));
        foreach (var module in definitions.Where(n => n.Name == "ThingDef" && n.SelectSingleNode("modExtensions/li[@Class='Bionix.Core.BionixModuleExtension']") != null))
        {
            var ext = module.SelectSingleNode("modExtensions/li[@Class='Bionix.Core.BionixModuleExtension']") as XmlElement;
            bool matches = ext.SelectNodes("workStats/*")?.OfType<XmlElement>()
                .Any(n => sourceStats.Contains(n.Name)
                    || (n.Name == "MoveSpeed" && sourceCaps.Contains("Moving"))
                    || (n.Name == "MeleeDPS" && sourceStats.Contains("MeleeDamageFactor"))) == true
                || (Value(ext, "capacity")?.Split(',').Any(sourceCaps.Contains) == true)
                || (Value(ext, "armorPercent") != null && sourceStats.Any(s => s.StartsWith("ArmorRating_", StringComparison.Ordinal)));
            if (!matches) continue;
            string allowed = Value(ext, "allowedParts");
            if (!string.IsNullOrEmpty(allowed) && allowed.Split(',').Contains(name)) continue;
            Set(ext, "allowedParts", string.IsNullOrEmpty(allowed) ? name : allowed + "," + name);
        }
    }

    private static string Value(XmlElement node, string path) => node?.SelectSingleNode(path)?.InnerText.Trim();

    private static bool IsHumanlikeRace(XmlElement node)
    {
        if (node.Name == "AlienRace.ThingDef_AlienRace") return true;
        if (node.Name != "ThingDef" || Value(node, "race/body") == null) return false;
        return Value(node, "race/intelligence") == "Humanlike"
            || Value(node, "race/thinkTreeMain") == "Humanlike"
            || Value(node, "race/humanlike")?.Equals("true", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static IEnumerable<string> PartNames(XmlElement body, List<XmlElement> definitions)
    {
        foreach (var part in body.SelectNodes("corePart//def")?.OfType<XmlElement>() ?? Enumerable.Empty<XmlElement>())
            yield return part.InnerText.Trim();
        string parent = body.GetAttribute("ParentName");
        if (parent.Length == 0) yield break;
        var baseBody = definitions.FirstOrDefault(n => n.Name == "BodyDef" && n.GetAttribute("Name") == parent);
        if (baseBody != null && baseBody != body)
            foreach (string part in PartNames(baseBody, definitions)) yield return part;
    }

    private static void Set(XmlElement node, string path, string value)
    {
        XmlElement current = node;
        foreach (string segment in path.Split('/'))
        {
            var next = current.SelectSingleNode(segment) as XmlElement;
            if (next == null)
            {
                next = current.OwnerDocument.CreateElement(segment);
                current.AppendChild(next);
            }
            current = next;
        }
        current.InnerText = value;
    }

    private static XmlElement Copy(XmlElement source, string oldName, string newName)
    {
        var clone = (XmlElement)source.CloneNode(true);
        clone.InnerXml = clone.InnerXml.Replace(oldName, newName);
        return clone;
    }

    private static XmlElement EffectiveGraphic(XmlElement item, List<XmlElement> definitions)
    {
        var graphic = item.SelectSingleNode("graphicData") as XmlElement;
        if (graphic?.SelectSingleNode("texPath") != null) return graphic;
        string parent = item.GetAttribute("ParentName");
        if (parent.Length == 0) return graphic;
        var baseItem = definitions.FirstOrDefault(n => n.Name == "ThingDef" && n.GetAttribute("Name") == parent);
        return baseItem == null ? graphic : EffectiveGraphic(baseItem, definitions);
    }

    private static string Key(string value) => new string(value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static string Token(string value)
    {
        var result = new StringBuilder();
        bool upper = true;
        foreach (char c in value)
        {
            if (!char.IsLetterOrDigit(c)) { upper = true; continue; }
            result.Append(upper ? char.ToUpperInvariant(c) : c);
            upper = false;
        }
        return result.ToString();
    }
}
