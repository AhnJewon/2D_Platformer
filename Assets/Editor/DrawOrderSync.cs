// Change a rigged character's draw order in the Unity GUI and keep layer_order.json the single source of truth.
//
//   1. Open the character's prefab (e.g. Assets/Characters/Android/Android.prefab) or select an instance of it in a scene.
//   2. Change "Order in Layer" on its sprites (higher = in front).
//   3. Tools > Player Rig > Save Draw Order To layer_order.json
//
// The menu reads the sprites' Order in Layer, writes them front-first to ArtSource/Characters/<Name>/Rig/layer_order.json,
// removes the Order in Layer overrides from the prefab (and the selected scene instance), then rebuilds the PSB with
// Tools/update_parts.py so the importer gives every sprite that order itself. Bones, meshes and weights are kept.
// Why: the PSD Importer re-assigns Order in Layer from the PSB layer order on every import, so a prefab override would
// silently disagree with layer_order.json the next time the order is edited there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class DrawOrderSync
{
    static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    [MenuItem("Tools/Player Rig/Save Draw Order To layer_order.json")]
    public static void SaveFromSelection()
    {
        var stage = PrefabStageUtility.GetCurrentPrefabStage();
        GameObject root = stage != null ? stage.prefabContentsRoot : Selection.activeGameObject;
        if (root == null) { EditorUtility.DisplayDialog("Draw order", "Open the character prefab, or select it in the scene.", "OK"); return; }
        if (stage != null && stage.scene.isDirty) stage.ClearDirtiness();  // the values are read below; the overrides are removed anyway
        string result = Save(root, stage != null ? stage.assetPath : null);
        Debug.Log("[DrawOrderSync] " + result);
        if (stage != null) StageUtility.GoToMainStage();
        EditorUtility.DisplayDialog("Draw order", result, "OK");
    }

    // Reads the sprites under root, writes layer_order.json, clears the overrides and rebuilds. prefabPath: the prefab
    // asset when root is the open prefab stage (null when root is a scene instance or the prefab asset itself).
    public static string Save(GameObject root, string prefabPath = null)
    {
        var renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        // the PSB model the sprites come from: Assets/Characters/<Name>/<file>.psb
        string psb = renderers.Select(r => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(r))
                              .FirstOrDefault(p => p != null && p.EndsWith(".psb", StringComparison.OrdinalIgnoreCase));
        if (psb == null && renderers.Length > 0)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderers[0]);
            if (src != null) psb = AssetDatabase.GetAssetPath(src);
        }
        if (psb == null || !psb.EndsWith(".psb", StringComparison.OrdinalIgnoreCase)) return "no PSB character found under " + root.name;
        string character = Path.GetFileName(Path.GetDirectoryName(psb));
        string orderFile = Path.Combine(ProjectRoot, "ArtSource", "Characters", character, "Rig", "layer_order.json");
        if (!File.Exists(orderFile)) return "not found: " + orderFile;

        var old = ReadOrder(orderFile);
        var byName = renderers.GroupBy(r => r.name).ToDictionary(g => g.Key, g => g.First());
        var missing = old.Where(n => !byName.ContainsKey(n)).ToList();
        if (missing.Count > 0) return "sprites missing under " + root.name + ": " + string.Join(", ", missing);
        // higher Order in Layer = in front; equal values keep their current relative order
        var order = old.Select((n, i) => (n, i)).OrderByDescending(x => byName[x.n].sortingOrder).ThenBy(x => x.i)
                       .Select(x => x.n).ToList();
        bool changed = !order.SequenceEqual(old);

        // overrides: the prefab asset (or the one the selected instance comes from) and the selected scene instance
        string prefab = prefabPath;
        if (prefab == null && PrefabUtility.IsPartOfPrefabAsset(root)) prefab = AssetDatabase.GetAssetPath(root);
        if (prefab == null && PrefabUtility.IsPartOfPrefabInstance(root)) prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
        int cleared = 0;
        if (prefab != null && prefab != psb)
        {
            var contents = PrefabUtility.LoadPrefabContents(prefab);
            cleared += RevertSortingOrder(contents);
            PrefabUtility.SaveAsPrefabAsset(contents, prefab);
            PrefabUtility.UnloadPrefabContents(contents);
        }
        if (root.scene.IsValid() && !EditorSceneManager.IsPreviewScene(root.scene))
        {
            cleared += RevertSortingOrder(root);
            EditorSceneManager.MarkSceneDirty(root.scene);
        }

        if (!changed) return $"{character}: draw order unchanged ({cleared} Order in Layer overrides removed)";
        WriteOrder(orderFile, order);
        string log = RunUpdateParts(character);
        AssetDatabase.ImportAsset(psb, ImportAssetOptions.ForceUpdate);
        return $"{character}: saved the new draw order to {Path.GetFileName(orderFile)} and rebuilt {Path.GetFileName(psb)} " +
               $"({cleared} overrides removed)\n" + log;
    }

    static int RevertSortingOrder(GameObject root)
    {
        int n = 0;
        foreach (var r in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!PrefabUtility.IsPartOfPrefabInstance(r)) continue;
            var so = new SerializedObject(r);
            var p = so.FindProperty("m_SortingOrder");
            if (p == null || !p.prefabOverride) continue;
            PrefabUtility.RevertPropertyOverride(p, InteractionMode.AutomatedAction);
            n++;
        }
        return n;
    }

    // layer_order.json: {"_note": "...", "order": ["a", "b", ...]}; the note is kept
    static List<string> ReadOrder(string file)
    {
        string json = File.ReadAllText(file);
        int k = json.IndexOf("\"order\"", StringComparison.Ordinal);
        int open = json.IndexOf('[', k), close = json.IndexOf(']', open);
        return json.Substring(open + 1, close - open - 1).Split(',').Select(s => s.Trim().Trim('"')).Where(s => s.Length > 0).ToList();
    }

    static void WriteOrder(string file, List<string> order)
    {
        string json = File.ReadAllText(file);
        int k = json.IndexOf("\"order\"", StringComparison.Ordinal);
        int open = json.IndexOf('[', k), close = json.IndexOf(']', open);
        string list = "[\n" + string.Join(",\n", order.Select(n => "  \"" + n + "\"")) + "\n ]";
        File.WriteAllText(file, json.Substring(0, open) + list + json.Substring(close + 1));
    }

    // Tools/update_parts.py for this character, without its own Unity reimport (the Editor is busy running this menu)
    static string RunUpdateParts(string character)
    {
        string uv = FindOnPath("uv.exe") ?? FindOnPath("uv");
        if (uv == null) return "uv not found on PATH: run Tools/update_parts.py yourself (CHARACTER=" + character + ")";
        var psi = new ProcessStartInfo(uv, "run --no-project --with numpy --with pillow python Tools/update_parts.py --no-unity")
        {
            WorkingDirectory = ProjectRoot, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        psi.EnvironmentVariables["CHARACTER"] = character;
        psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        EditorUtility.DisplayProgressBar("Draw order", "Rebuilding " + character + " PSB...", 0.5f);
        try
        {
            using var p = Process.Start(psi);
            string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) Debug.LogError("[DrawOrderSync] update_parts.py failed:\n" + output);
            return output.Trim();
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static string FindOnPath(string exe)
    {
        var dirs = new[] { EnvironmentVariableTarget.Process, EnvironmentVariableTarget.User, EnvironmentVariableTarget.Machine }
            .SelectMany(t => (Environment.GetEnvironmentVariable("PATH", t) ?? "").Split(Path.PathSeparator))
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"));
        foreach (var d in dirs)
        {
            if (string.IsNullOrWhiteSpace(d)) continue;
            try { var f = Path.Combine(d.Trim(), exe); if (File.Exists(f)) return f; } catch (ArgumentException) { }
        }
        return null;
    }
}
