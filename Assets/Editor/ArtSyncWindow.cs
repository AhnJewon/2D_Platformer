// Art Sync: runs the art watcher (Tools/watch_parts.py) from inside Unity, so GIMP (.xcf) and PSD saves reach the game without a
// terminal, environment variables or typing commands.
//
//   Tools > Art Sync opens the window:
//     - Characters: whose Rig/Parts to watch (one watcher per character, each with its own CHARACTER)
//     - Sprite sets: which Sprites/ folders to watch (hands, faces, weapons and effects, props)
//     - Start with Unity: start the watchers when the Editor opens; they always stop when the Editor quits
//     - Watch new folders: a character (Rig/Parts + parts_source.json) or sprite set (Sprites/sprites.json) that appears
//       in ArtSource is ticked and, while the watchers run, watched at once (checked every 3 s). Only folders never seen
//       before are added, so one you untick stays unticked.
//     - Start / Stop / Restart, the state of each watcher and its log
//   A part painted outside its old outline needs its mesh fitted again (Rig/pending_refit.json, written by update_parts.py).
//   Without the `unity` command line tool the open Editor does that itself, within 3 s (ApplyPending).
//
// The watchers are separate processes (uv + Python). Their ids are kept in Library/ArtSync/state.json, so a script
// recompile (domain reload) finds them again instead of starting duplicates. Each writes its log to Library/ArtSync.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class ArtSync
{
    public static string Root => Path.GetDirectoryName(Application.dataPath);
    static string StateDir => Path.Combine(Root, "Library", "ArtSync");
    static string StateFile => Path.Combine(StateDir, "state.json");
    static string Key(string k) => "ArtSync." + PlayerSettings.productGUID + "." + k;   // per project

    [Serializable] public class Proc { public string name; public int pid; public string log; }
    [Serializable] class State { public List<Proc> procs = new List<Proc>(); }

    static ArtSync()
    {
        EditorApplication.quitting += StopAll;
        // after the Editor opens (not after every recompile: running watchers are found again from the state file)
        EditorApplication.delayCall += () => { if (AutoStart && !Running().Any()) Start(); };
        EditorApplication.update += ScanTick;
    }

    // ---- settings (EditorPrefs, per project) ----
    public static bool AutoStart { get => EditorPrefs.GetBool(Key("auto"), false); set => EditorPrefs.SetBool(Key("auto"), value); }
    public static bool AutoAdd { get => EditorPrefs.GetBool(Key("autoadd"), true); set => EditorPrefs.SetBool(Key("autoadd"), value); }
    public static HashSet<string> Characters
    {
        get => new HashSet<string>(EditorPrefs.GetString(Key("chars"), "Officer").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        set => EditorPrefs.SetString(Key("chars"), string.Join(",", value));
    }
    public static HashSet<string> Sets   // project-relative folders
    {
        get
        {
            if (!EditorPrefs.HasKey(Key("sets"))) return new HashSet<string>(AllSets());   // first time: every set
            return new HashSet<string>(EditorPrefs.GetString(Key("sets"), "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        }
        set => EditorPrefs.SetString(Key("sets"), string.Join(",", value));
    }

    // characters with a rig to watch: ArtSource/Characters/<Name>/Rig/Parts
    public static List<string> AllCharacters()
    {
        var dir = Path.Combine(Root, "ArtSource", "Characters");
        if (!Directory.Exists(dir)) return new List<string>();
        return Directory.GetDirectories(dir).Where(d => Directory.Exists(Path.Combine(d, "Rig", "Parts")) && File.Exists(Path.Combine(d, "Rig", "parts_source.json")))
                        .Select(Path.GetFileName).OrderBy(n => n).ToList();
    }

    // every Sprites/ folder with a sprites.json (as Tools/project_paths.sprite_sets finds them)
    public static List<string> AllSets()
    {
        var art = Path.Combine(Root, "ArtSource");
        if (!Directory.Exists(art)) return new List<string>();
        return Directory.GetFiles(art, "sprites.json", SearchOption.AllDirectories)
                        .Select(f => Path.GetDirectoryName(f)).Where(d => Path.GetFileName(d) == "Sprites")
                        .Select(d => d.Substring(Root.Length + 1).Replace('\\', '/')).OrderBy(n => n).ToList();
    }

    // ---- processes ----
    static State Load()
    {
        try { return File.Exists(StateFile) ? JsonUtility.FromJson<State>(File.ReadAllText(StateFile)) ?? new State() : new State(); }
        catch { return new State(); }
    }
    static void Save(State s) { Directory.CreateDirectory(StateDir); File.WriteAllText(StateFile, JsonUtility.ToJson(s, true)); }

    public static bool Alive(Proc p)
    {
        try
        {
            var pr = Process.GetProcessById(p.pid);
            return !pr.HasExited && pr.ProcessName.IndexOf("uv", StringComparison.OrdinalIgnoreCase) >= 0;   // not a reused id
        }
        catch { return false; }
    }

    public static List<Proc> Running() => Load().procs.Where(Alive).ToList();
    public static List<Proc> All() => Load().procs;

    static string Uv => FindOnPath("uv.exe") ?? FindOnPath("uv");

    static void Launch(State state, string uv, string name, string args)
    {
        string log = Path.Combine(StateDir, name + ".log");
        Directory.CreateDirectory(StateDir);
        File.WriteAllText(log, $"[{DateTime.Now:HH:mm:ss}] starting {name}\n");
        var psi = new ProcessStartInfo(uv, "run --no-project --with numpy --with pillow --with scipy python Tools/watch_parts.py " + args +
                                           " --log \"" + log + "\"")
        { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true };
        psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
        psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
        try
        {
            var p = Process.Start(psi);
            state.procs.Add(new Proc { name = name, pid = p.Id, log = log });
        }
        catch (Exception e) { File.AppendAllText(log, "could not start: " + e.Message + "\n"); }
    }

    static void LaunchCharacter(State state, string uv, string c) => Launch(state, uv, c, "--character " + c + " --no-sprites");
    static void LaunchSprites(State state, string uv)
    {
        var sets = Sets.Where(s => AllSets().Contains(s)).ToList();
        if (sets.Count > 0) Launch(state, uv, "Sprites", "--no-parts --sets \"" + string.Join(",", sets) + "\"");
    }

    static void Stop(Proc p)
    {
        if (!Alive(p)) return;
        try   // uv starts Python as a child: end the whole tree
        {
            var k = Process.Start(new ProcessStartInfo("taskkill", "/PID " + p.pid + " /T /F") { UseShellExecute = false, CreateNoWindow = true });
            k?.WaitForExit(3000);
        }
        catch (Exception e) { Debug.LogWarning("[ArtSync] could not stop " + p.name + ": " + e.Message); }
    }

    public static string Start()
    {
        StopAll();
        string uv = Uv;
        if (uv == null) return "uv was not found on PATH (install uv, or add it to PATH)";
        var state = new State();
        RememberKnown();
        foreach (var c in Characters.Where(c => AllCharacters().Contains(c))) LaunchCharacter(state, uv, c);
        LaunchSprites(state, uv);
        Save(state);
        string msg = state.procs.Count == 0 ? "nothing selected to watch" : "watching: " + string.Join(", ", state.procs.Select(p => p.name));
        Debug.Log("[ArtSync] " + msg);
        return msg;
    }

    public static void StopAll()
    {
        foreach (var p in Load().procs) Stop(p);
        if (File.Exists(StateFile)) File.Delete(StateFile);
    }

    // ---- new folders ----
    // every character and set seen so far; one not in here is new: ticked once, after that the user's choice
    static HashSet<string> Known
    {
        get => new HashSet<string>(EditorPrefs.GetString(Key("known"), "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
        set => EditorPrefs.SetString(Key("known"), string.Join("|", value));
    }
    static void RememberKnown()
    {
        var k = Known; k.UnionWith(AllCharacters().Select(c => "char:" + c)); k.UnionWith(AllSets().Select(s => "set:" + s)); Known = k;
    }

    // every 3 s: a new character or sprite set is ticked, and watched at once if the watchers are running
    static double nextScan;
    static void ScanTick()
    {
        if (EditorApplication.timeSinceStartup < nextScan) return;
        nextScan = EditorApplication.timeSinceStartup + 3.0;
        ApplyPending();
        if (!AutoAdd) return;
        if (!EditorPrefs.HasKey(Key("known"))) { RememberKnown(); return; }   // first run: what is there now is not "new"
        var known = Known;
        var newChars = AllCharacters().Where(c => !known.Contains("char:" + c)).ToList();
        var newSets = AllSets().Where(s => !known.Contains("set:" + s)).ToList();
        if (newChars.Count == 0 && newSets.Count == 0) return;
        if (newChars.Count > 0) { var c = Characters; c.UnionWith(newChars); Characters = c; }
        if (newSets.Count > 0) { var st = Sets; st.UnionWith(newSets); Sets = st; }
        RememberKnown();
        Debug.Log("[ArtSync] new folder: " + string.Join(", ", newChars.Concat(newSets)));
        var state = Load();
        if (!state.procs.Any(Alive)) return;   // not running: watched from the next Start
        string uv = Uv;
        if (uv == null) return;
        foreach (var c in newChars) LaunchCharacter(state, uv, c);
        if (newSets.Count > 0)
        {
            foreach (var p in state.procs.Where(p => p.name == "Sprites").ToList()) { Stop(p); state.procs.Remove(p); }
            LaunchSprites(state, uv);
        }
        Save(state);
    }

    // what Tools/reimport_player.cs does through the command line tool: import the PSB, then skin new parts and refit grown ones
    public static void ApplyPending()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        foreach (var c in AllCharacters())
        {
            string rig = Path.Combine(Root, "ArtSource", "Characters", c, "Rig");
            string skin = Path.Combine(rig, "pending_skin.json"), refit = Path.Combine(rig, "pending_refit.json");
            if (!File.Exists(skin) && !File.Exists(refit)) continue;
            string psb = $"Assets/Characters/{c}/{(c == "Officer" ? "Player" : c)}.psb";
            try
            {
                AssetDatabase.ImportAsset(psb, ImportAssetOptions.ForceUpdate);
                if (File.Exists(skin)) { var s = PlayerRigBuilder.SkinNewParts(psb, skin); File.Delete(skin); Debug.Log("[ArtSync] " + s); }
                if (File.Exists(refit)) { var s = PlayerRigBuilder.RefitGrownParts(psb, refit); File.Delete(refit); Debug.Log("[ArtSync] " + s); }
            }
            catch (Exception e)
            {
                // set aside, or it would fail again every 3 s
                foreach (var f in new[] { skin, refit }) if (File.Exists(f)) { File.Delete(f + ".failed"); File.Move(f, f + ".failed"); }
                Debug.LogError($"[ArtSync] {c}: could not fit the repainted parts ({psb}): {e}");
            }
        }
    }

    public static string Tail(string file, int lines)
    {
        try
        {
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            var all = sr.ReadToEnd().Split('\n');
            return string.Join("\n", all.Skip(Math.Max(0, all.Length - lines)));
        }
        catch { return ""; }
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

public class ArtSyncWindow : EditorWindow
{
    Vector2 scroll, logScroll;
    int logIndex;
    double nextRepaint;
    string message = "";

    [MenuItem("Tools/Art Sync")]
    static void Open() => GetWindow<ArtSyncWindow>("Art Sync");

    void OnEnable() => EditorApplication.update += Tick;
    void OnDisable() => EditorApplication.update -= Tick;
    void Tick() { if (EditorApplication.timeSinceStartup >= nextRepaint) { nextRepaint = EditorApplication.timeSinceStartup + 1.0; Repaint(); } }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Watch GIMP (.xcf) and PSD saves and push them into Unity", EditorStyles.boldLabel);

        // what is running now
        var procs = ArtSync.All();
        if (procs.Count == 0) EditorGUILayout.HelpBox("Not running.", MessageType.None);
        foreach (var p in procs)
            EditorGUILayout.LabelField(p.name, ArtSync.Alive(p) ? "running (pid " + p.pid + ")" : "stopped");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Characters (Rig/Parts)", EditorStyles.boldLabel);
        var chars = ArtSync.Characters;
        bool changed = false;
        foreach (var c in ArtSync.AllCharacters())
        {
            bool on = EditorGUILayout.ToggleLeft(c, chars.Contains(c));
            if (on != chars.Contains(c)) { if (on) chars.Add(c); else chars.Remove(c); changed = true; }
        }
        if (changed) ArtSync.Characters = chars;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Sprite sets (Sprites/)", EditorStyles.boldLabel);
        var sets = ArtSync.Sets;
        changed = false;
        foreach (var s in ArtSync.AllSets())
        {
            bool on = EditorGUILayout.ToggleLeft(s, sets.Contains(s));
            if (on != sets.Contains(s)) { if (on) sets.Add(s); else sets.Remove(s); changed = true; }
        }
        if (changed) ArtSync.Sets = sets;

        EditorGUILayout.Space();
        ArtSync.AutoStart = EditorGUILayout.ToggleLeft("Start with Unity (stops when Unity quits)", ArtSync.AutoStart);
        ArtSync.AutoAdd = EditorGUILayout.ToggleLeft("Watch new folders automatically", ArtSync.AutoAdd);

        EditorGUILayout.BeginHorizontal();
        bool running = ArtSync.Running().Count > 0;
        if (GUILayout.Button(running ? "Restart (apply selection)" : "Start")) message = ArtSync.Start();
        using (new EditorGUI.DisabledScope(!running))
            if (GUILayout.Button("Stop")) { ArtSync.StopAll(); message = "stopped"; }
        EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);

        // log of one watcher
        if (procs.Count > 0)
        {
            EditorGUILayout.Space();
            logIndex = Mathf.Clamp(logIndex, 0, procs.Count - 1);
            logIndex = EditorGUILayout.Popup("Log", logIndex, procs.Select(p => p.name).ToArray());
            logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.MinHeight(220));
            EditorGUILayout.TextArea(ArtSync.Tail(procs[logIndex].log, 60), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }
        EditorGUILayout.EndScrollView();
    }
}
