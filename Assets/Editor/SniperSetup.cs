// The Sniper (Assets/Characters/Sniper): draft rig, clips, controller and prefab, then one of her in the Playground.
// Art and bone layout come from ArtSource/Characters/Sniper (Source/sources/source_transparent.psd, Rig). The rifle, the arms and the hair are
// posed at runtime (SniperRig), so the clips only move the body and legs.
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class AndroidClips
{
    const string SniperDir = "Assets/Characters/Sniper", SniperClips = SniperDir + "/Animations", SniperPrefab = SniperDir + "/Sniper.prefab";

    // Builds the draft rig only if there is no prefab yet: skinning tuned in the Skinning Editor is never overwritten.
    [MenuItem("Tools/Android/Set Up Sniper (clips and prefab, overwrites clips)")]
    public static string SetUpSniper()
    {
        if (!File.Exists(SniperPrefab)) PlayerRigBuilder.BuildDraftFor("Sniper");
        Idle("Sniper_Idle", SniperClips, SniperPrefab);
        Walk("Sniper_Walk", SniperClips, SniperPrefab);
        SniperAttackClip();
        AnimationClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{SniperClips}/{n}.anim");
        var ctrl = MakeController(SniperClips + "/Sniper.controller", Clip("Sniper_Idle"), Clip("Sniper_Walk"), Clip("Sniper_Attack"));

        var root = PrefabUtility.LoadPrefabContents(SniperPrefab);
        try
        {
            Need<Animator>(root.transform.Find("Model").gameObject).runtimeAnimatorController = ctrl;
            var rb = Need<Rigidbody2D>(root);
            rb.gravityScale = 3f; rb.freezeRotation = true; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var col = Need<CapsuleCollider2D>(root);
            col.size = new Vector2(0.55f, 2.7f); col.offset = new Vector2(0.12f, 1.37f);
            var android = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            col.sharedMaterial = android.GetComponent<CapsuleCollider2D>().sharedMaterial;
            bool isNew = root.GetComponent<AndroidEnemy>() == null;
            var e = Need<AndroidEnemy>(root);
            if (isNew)
            {
                e.sniper = true; e.maxHealth = 40f; e.sightRange = 11f; e.loseRange = 14f; e.sightHeight = 4f;
                e.attackCooldown = 1.6f; e.patrolDistance = 2f; e.chaseSpeed = 1.6f;
            }
            var srcFx = android.GetComponent<AndroidBreakFX>();
            if (srcFx != null && root.GetComponent<AndroidBreakFX>() == null) EditorUtility.CopySerialized(srcFx, root.AddComponent<AndroidBreakFX>());
            var rig = Need<SniperRig>(root);
            Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Weapons/{n}.png");
            rig.rifleSprite = S("SniperRifle"); rig.boltSprite = S("BoltRed"); rig.flashSprite = S("MuzzleFlashRed");
            Need<SniperExecution>(root);
            PrefabUtility.SaveAsPrefabAsset(root, SniperPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        return "Sniper ready: " + SniperPrefab;
    }

    // The stance of the shot: weight a little forward, feet apart, head down to the scope; a short kick back at Fire.
    static string SniperAttackClip()
    {
        Pose Aim(float lean)
        {
            var p = new Pose { shift = -0.02f, bob = -0.045f };   // bob: the far boot, drawn higher, carries the wide stance
            p.rot["waist"] = -2f; p.rot["chest"] = -6f + lean; p.rot["neck"] = 2f; p.rot["head"] = -4f - 0.5f * lean;
            p.rot["leg_front_upper"] = -6f; p.rot["leg_front_lower"] = -4f;
            p.rot["leg_rear_upper"] = 10f; p.rot["leg_rear_lower"] = -10f;
            return p;
        }
        var keys = new (float t, Pose p)[]
        {
            (0f, Rest()), (SniperShot.RaiseEnd, Aim(0f)), (SniperShot.Lock, Aim(0f)), (SniperShot.Fire, Aim(0f)),
            (SniperShot.Fire + 0.05f, Aim(6f)), (SniperShot.RecoilEnd, Aim(1f)), (SniperShot.Length, Rest())
        };
        return MakeClip("Sniper_Attack", keys, false, SniperClips, SniperPrefab);
    }

    // On Platform_High (x 13, top 2.3), so she shoots down at him as he comes from the left. Replaces an earlier one.
    [MenuItem("Tools/Android/Place Sniper In Playground")]
    public static string PlaceSniperInPlayground()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Playground.unity");
        foreach (var g in scene.GetRootGameObjects()) if (g.name == "Sniper") UnityEngine.Object.DestroyImmediate(g);
        var e = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SniperPrefab), scene);
        e.name = "Sniper";
        e.transform.position = new Vector3(13f, 2.32f, 0f);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        return "Sniper placed in " + scene.path;
    }
}
