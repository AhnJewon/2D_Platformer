using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;

// Builds Assets/Scenes/FilterCompare.unity (overwrites that scene only): three lanes with the Player as set up in
// Playground - as it is / pixel filter / pixel filter + poses at a low frame rate. See FilterCompareStage.
public static class FilterCompareBuilder
{
    const string ScenePath = "Assets/Scenes/FilterCompare.unity";
    const string Playground = "Assets/Scenes/Playground.unity";

    [MenuItem("Tools/Player Rig/Build Filter Compare Scene")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var source = EditorSceneManager.OpenScene(Playground, OpenSceneMode.Additive);   // read only: the Player's set-up is copied from it
        EditorSceneManager.SetActiveScene(scene);
        PlayerController2D original = null;
        foreach (var root in source.GetRootGameObjects()) if (original == null) original = root.GetComponentInChildren<PlayerController2D>();

        // clears the screen; the lanes render into textures that the stage draws on top
        var main = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        main.orthographic = true; main.cullingMask = 0; main.clearFlags = CameraClearFlags.SolidColor; main.backgroundColor = new Color(0.1f, 0.11f, 0.14f);
        main.gameObject.AddComponent<AudioListener>();

        var stage = new GameObject("FilterCompare").AddComponent<FilterCompareStage>();
        stage.lanes = new[] { MakeLane("원본", 0, false, original), MakeLane("픽셀 필터", 1, true, original), MakeLane("픽셀 필터 + 12프레임", 2, true, original) };
        stage.stepper = stage.lanes[2].player.gameObject.AddComponent<PoseStepper>();

        EditorSceneManager.CloseScene(source, true);
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[FilterCompareBuilder] Built " + ScenePath);
    }

    [MenuItem("Tools/Player Rig/Play Filter Compare Scene")]
    public static void Play()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.EnterPlaymode();
    }

    static FilterCompareStage.Lane MakeLane(string title, int index, bool pixel, PlayerController2D original)
    {
        var lane = new GameObject("Lane_" + (index + 1)).transform;
        lane.position = new Vector3(0f, -40f * index, 0f);       // far apart: the lanes never see or touch each other

        var square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Placeholder/Square.png");
        void Block(string name, float x, float y, float w, float h, Color c, int order, bool solid)
        {
            var go = new GameObject(name); go.transform.SetParent(lane, false);
            go.transform.localPosition = new Vector3(x, y, 0f); go.transform.localScale = new Vector3(w, h, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = square; sr.color = c; sr.sortingOrder = order;
            if (solid) go.AddComponent<BoxCollider2D>();
        }
        const float half = 30f;
        Block("Ground", 0f, -1f, half * 2f, 2f, new Color(0.35f, 0.38f, 0.45f), -10, true);
        Block("Wall_Left", -half, 3f, 1f, 10f, new Color(0.35f, 0.38f, 0.45f), -10, true);
        Block("Wall_Right", half, 3f, 1f, 10f, new Color(0.35f, 0.38f, 0.45f), -10, true);
        // marks to judge foot sliding and scrolling by
        for (int i = -29; i < 30; ++i) Block("Mark", i, -0.06f, 0.05f, 0.12f, new Color(0.6f, 0.64f, 0.72f), -9, false);
        for (int i = -14; i < 15; ++i) Block("Pillar", i * 2f, 2.2f, 0.35f, 4.4f, new Color(0.71f, 0.77f, 0.84f), -120, false);

        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Officer/Player.prefab"));
        player.transform.SetParent(lane, false);
        foreach (var c in original.GetComponents<Component>())
        {
            if (c is Transform || c is Animator || c is Crosshair || c is PlayerHurt) continue;
            var copy = player.GetComponent(c.GetType()); if (copy == null) copy = player.AddComponent(c.GetType());
            ComponentUtility.CopyComponent(c); ComponentUtility.PasteComponentValues(copy);
        }
        player.GetComponent<PlayerCombat>().weapons = new[] {
            AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Weapons/Sabre.asset"), AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Weapons/Pistol.asset") };

        var cam = new GameObject("Camera").AddComponent<Camera>(); cam.transform.SetParent(lane, false);
        cam.transform.localPosition = new Vector3(0f, 2f, -10f);
        cam.orthographic = true; cam.orthographicSize = 2.3f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.78f, 0.84f, 0.9f);
        return new FilterCompareStage.Lane { title = title, player = player.GetComponent<PlayerController2D>(), cam = cam, pixel = pixel };
    }
}
