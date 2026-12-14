using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace Bionix.Core;

/// <summary>Lets the player choose an existing save and writes a separate uninstall-ready copy.</summary>
internal sealed class Window_BionixSaveUninstaller : Window
{
    private Vector2 scroll;
    private string error;

    public Window_BionixSaveUninstaller()
    {
        doCloseX = true;
        draggable = true;
        absorbInputAroundWindow = true;
    }

    public override Vector2 InitialSize => new Vector2(700f, 600f);

    public override void DoWindowContents(Rect rect)
    {
        Widgets.DrawBoxSolid(rect, BionixMenuStyle.Background);
        BionixMenuStyle.Label(new Rect(rect.x + 10, rect.y + 8, rect.width - 20, 32),
            "BionixUninstallTitle".Translate(), BionixMenuStyle.Text, GameFont.Medium);
        BionixMenuStyle.Label(new Rect(rect.x + 10, rect.y + 46, rect.width - 20, 58),
            "BionixUninstallExplanation".Translate(), BionixMenuStyle.Muted);
        if (!string.IsNullOrEmpty(error))
            BionixMenuStyle.Label(new Rect(rect.x + 10, rect.y + 105, rect.width - 20, 42),
                error, BionixMenuStyle.Debug);

        string[] saves;
        try
        {
            saves = FindSaveFiles();
        }
        catch (Exception exception)
        {
            error = exception.Message;
            saves = Array.Empty<string>();
        }
        var viewport = new Rect(rect.x + 10, rect.y + 153, rect.width - 20, rect.height - 164);
        var view = new Rect(0, 0, viewport.width - 18, Math.Max(viewport.height, saves.Length * 52f));
        Widgets.BeginScrollView(viewport, ref scroll, view);
        for (int i = 0; i < saves.Length; i++)
        {
            string save = saves[i];
            var row = new Rect(0, i * 52f, view.width, 47f);
            BionixMenuStyle.Box(row, BionixMenuStyle.Card, BionixMenuStyle.Border);
            string name = Path.GetFileNameWithoutExtension(save);
            BionixMenuStyle.Label(new Rect(10, row.y + 4, row.width - 175, 22), name, BionixMenuStyle.Text);
            BionixMenuStyle.Label(new Rect(10, row.y + 25, row.width - 175, 18),
                File.GetLastWriteTime(save).ToString("g"), BionixMenuStyle.Muted);
            if (BionixMenuStyle.Button(new Rect(row.xMax - 155, row.y + 7, 145, 32),
                    "BionixUninstallSelect".Translate(), tint: BionixMenuStyle.Debug))
                Confirm(save);
        }
        Widgets.EndScrollView();
        if (saves.Length == 0 && string.IsNullOrEmpty(error))
            BionixMenuStyle.Label(new Rect(rect.x + 15, rect.y + 160, rect.width - 30, 30),
                "BionixUninstallNoSaves".Translate(), BionixMenuStyle.Muted);
    }

    private static string[] FindSaveFiles()
    {
        // Depending on the RimWorld build, SaveDataFolderPath can refer to
        // the persistent-data root or to its Saves child directory.
        string gameFolder = Application.persistentDataPath;
        string saveDataFolder = GenFilePaths.SaveDataFolderPath;
        var candidates = new[]
        {
            saveDataFolder,
            Path.Combine(saveDataFolder, "Saves"),
            Path.Combine(gameFolder, "Saves"),
            gameFolder
        };
        return candidates.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.rws", SearchOption.TopDirectoryOnly))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
    }

    private void Confirm(string source)
    {
        if (!File.Exists(source)) { error = "BionixUninstallMissingSave".Translate(); return; }
        string destination = DestinationFor(source);
        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "BionixUninstallConfirm".Translate(Path.GetFileName(source), Path.GetFileName(destination)),
            () => Convert(source, destination)));
    }

    private static string DestinationFor(string source)
    {
        string folder = Path.GetDirectoryName(source);
        string name = Path.GetFileNameWithoutExtension(source) + " uninstall bionixe";
        string candidate = Path.Combine(folder, name + ".rws");
        for (int index = 2; File.Exists(candidate); index++)
            candidate = Path.Combine(folder, name + " (" + index + ").rws");
        return candidate;
    }

    private static HashSet<int> Descendants(string bodyName, int index)
    {
        BodyDef body = DefDatabase<BodyDef>.GetNamedSilentFail(bodyName);
        if (body == null || index < 0 || index >= body.AllParts.Count) return null;
        BodyPartRecord root = body.AllParts[index];
        var indices = new HashSet<int>();
        for (int i = 0; i < body.AllParts.Count; i++)
            for (BodyPartRecord part = body.AllParts[i]; part != null; part = part.parent)
                if (part == root) { indices.Add(i); break; }
        return indices;
    }

    private static bool IsEnergySocket(string bodyName, int index)
    {
        BodyDef body = DefDatabase<BodyDef>.GetNamedSilentFail(bodyName);
        return body != null && index >= 0 && index < body.AllParts.Count
            && body.AllParts[index].def.defName == "BionixEnergySocket";
    }

    private void Convert(string source, string destination)
    {
        try
        {
            var result = BionixSaveCleanup.CreateCopy(source, destination, Descendants, IsEnergySocket);
            Messages.Message("BionixUninstallDone".Translate(Path.GetFileName(destination),
                result.NaturalPartsRestored, result.ObjectsRemoved), MessageTypeDefOf.TaskCompletion);
            Close();
        }
        catch (Exception exception)
        {
            error = "BionixUninstallFailed".Translate(exception.Message);
            Log.Error("BioniXe save uninstall failed: " + exception);
        }
    }
}
