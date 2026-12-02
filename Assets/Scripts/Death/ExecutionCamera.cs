using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The camera side of a finisher (AndroidExecution, EliteExecution): it follows the victim and the tension builds as
// red creeps in from the screen edges (a URP Vignette on a global Volume) while the view closes in.
// The level restarts at the end of a death scene, which clears the volume; Release() is for a scene that goes on.
public class ExecutionCamera
{
    readonly Camera cam;
    readonly float size0;
    Vignette vignette;
    GameObject volume;

    public ExecutionCamera(Transform follow, Vector2 offset)
    {
        cam = Camera.main;
        size0 = cam != null ? cam.orthographicSize : 4f;
        var f = cam != null ? cam.GetComponent<CameraFollow2D>() : null;
        if (f != null && follow != null) { f.target = follow; f.offset = offset; }
    }

    // red edges: made on first use, so a finisher can hold back the vignette until its tension starts
    public void Vignette(float intensity, Color color)
    {
        if (vignette == null)
        {
            if (cam == null) return;
            var camData = cam.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            volume = new GameObject("ExecutionVolume");
            var vol = volume.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 100;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>(true);
            vignette.color.Override(color); vignette.smoothness.Override(0.55f);
            vol.profile = profile;
        }
        vignette.intensity.Override(intensity);
    }

    // the view at `relative` of its size when the finisher began (1 = as it was)
    public void Zoom(float relative) { if (cam != null) cam.orthographicSize = size0 * relative; }

    public void Release()
    {
        if (volume != null) Object.Destroy(volume);
        volume = null; vignette = null;
        if (cam != null) cam.orthographicSize = size0;
    }
}
