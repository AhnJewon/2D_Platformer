// Art Sync: runs the art watcher (Tools/watch_parts.py) from inside Unity, so GIMP saves reach the game without a
// terminal, environment variables or typing commands.
//
//   Tools > Art Sync opens the window:
//     - Characters: whose Rig/Parts to watch (one watcher per character, each with its own CHARACTER)
//     - Sprite sets: which Sprites/ folders to watch (hands, faces, weapons and effects, props)
//     - Start with Unity: start the watchers when the Editor opens; they always stop when the Editor quits
//     - Start / Stop / Restart, the state of each watcher and its log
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
    }

    // ---- settings (EditorPrefs, per project) ----
    public static bool AutoStart { get => EditorPrefs.GetBool(Key("auto"), false); set => EditorPrefs.SetBool(Key("auto"), value); }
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
        return Directory.GetDirectories(dir).Where(d => Directory.Exists(Path.Combine(d, "Rig", "Parts")))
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

    public static string Start()
    {
        StopAll();
        string uv = FindOnPath("uv.exe") ?? FindOnPath("uv");
        if (uv == null) return "uv was not found on PATH (install uv, or add it to PATH)";
        var state = new State();
        void Launch(string name, string args)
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
        var chars = Characters.Where(c => AllCharacters().Contains(c)).ToList();
        foreach (var c in chars) Launch(c, "--character " + c + " --no-sprites");
        var sets = Sets.Where(s => AllSets().Contains(s)).ToList();
        if (sets.Count > 0) Launch("Sprites", "--no-parts --sets \"" + string.Join(",", sets) + "\"");
        Save(state);
        string msg = state.procs.Count == 0 ? "nothing selected to watch" : "watching: " + string.Join(", ", state.procs.Select(p => p.name));
        Debug.Log("[ArtSync] " + msg);
        return msg;
    }

    public static void StopAll()
    {
        foreach (var p in Load().procs)
        {
            if (!Alive(p)) continue;
            try   // uv starts Python as a child: end the whole tree
            {
                var k = Process.Start(new ProcessStartInfo("taskkill", "/PID " + p.pid + " /T /F") { UseShellExecute = false, CreateNoWindow = true });
                k?.WaitForExit(3000);
            }
            catch (Exception e) { Debug.LogWarning("[ArtSync] could not stop " + p.name + ": " + e.Message); }
        }
        if (File.Exists(StateFile)) File.Delete(StateFile);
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
        EditorGUILayout.LabelField("Watch GIMP saves and push them into Unity", EditorStyles.boldLabel);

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
