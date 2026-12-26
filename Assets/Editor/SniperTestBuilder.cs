using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds Assets/Scenes/SniperTest.unity (overwrites that scene only): a level to try the Sniper in, with the Player, camera
// and weapon pickup exactly as Playground has them.
//   start      flat ground and the sabre, out of sight; a few steps to the right and the first Sniper sees him (level shots)
//   covers     one on each side of her: right behind one the line to him is blocked. She cannot cross them, he jumps over
//   barrier    a wall with a step on both sides: hides him from the second Sniper until he climbs it
//   right end  the second Sniper on a high ledge, reached over a step (shots from above)
// Everything stands on the ground: no gaps under platforms to get stuck in.
// A broken Sniper comes back after 3 s; when the Player dies the scene restarts.
public static class SniperTestBuilder
{
    const string ScenePath = "Assets/Scenes/SniperTest.unity", Playground = "Assets/Scenes/Playground.unity";

    [MenuItem("Tools/Android/Build Sniper Test Scene")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        // Playground is only read: the changed scene is saved under the new name
        var scene = EditorSceneManager.OpenScene(Playground);
        Transform player = null, pickup = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            var pc = root.GetComponentInChildren<PlayerController2D>();
            var weapon = root.GetComponentInChildren<WeaponPickup>();
            if (pc != null) player = pc.transform;
            else if (weapon != null) pickup = weapon.transform;
            else if (root.GetComponentInChildren<Camera>() == null) Object.DestroyImmediate(root);
        }

        var square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Placeholder/Square.png");
        var level = new GameObject("Level").transform;
        void Block(string name, float left, float right, float bottom, float top, Color c)
        {
            var go = new GameObject(name); go.transform.SetParent(level);
            go.transform.position = new Vector3((left + right) / 2f, (bottom + top) / 2f, 0f);
            go.transform.localScale = new Vector3(right - left, top - bottom, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = square; sr.color = c; sr.sortingOrder = -10;
            go.AddComponent<BoxCollider2D>();
        }
        var ground = new Color(0.35f, 0.38f, 0.45f); var plat = new Color(0.45f, 0.5f, 0.58f);
        Block("Ground", -14f, 36f, -2f, 0f, ground);
        Block("Wall_Left", -15f, -14f, -2f, 8f, ground);
        Block("Wall_Right", 36f, 37f, -2f, 8f, ground);
        Block("Cover_Left", 0.5f, 1.5f, 0f, 1.25f, plat);   // jumpable (1.4), too high for a Sniper's hop; at 1.2 her line grazed the top
        Block("Cover_Right", 13f, 14f, 0f, 1.25f, plat);
        Block("Barrier_StepL", 17f, 18f, 0f, 1.2f, plat);
        Block("Barrier", 18f, 19f, 0f, 2.3f, ground);
        Block("Barrier_StepR", 19f, 20f, 0f, 1.2f, plat);
        Block("Step", 23.5f, 26f, 0f, 1.2f, plat);
        Block("Ledge", 26f, 36f, 0f, 2.3f, plat);

        player.position = new Vector3(-8f, 0f, player.position.z);
        if (pickup != null) pickup.position = new Vector3(-6f, pickup.position.y, pickup.position.z);
        var cam = Camera.main.transform; cam.position = new Vector3(-8f, cam.position.y, cam.position.z);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Sniper/Sniper.prefab");
        void Sniper(string name, float x, float y)
        {
            var s = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            s.name = name; s.transform.position = new Vector3(x, y, 0f);
        }
        Sniper("Sniper_Flat", 8f, 0.02f);     // patrols 6..10, sees 11 far: not the sabre at -6
        Sniper("Sniper_Ledge", 28.5f, 2.32f);

        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[SniperTestBuilder] Built " + ScenePath);
    }

    [MenuItem("Tools/Android/Play Sniper Test Scene")]
    public static void Play()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath);
        EditorApplication.EnterPlaymode();
    }
}
