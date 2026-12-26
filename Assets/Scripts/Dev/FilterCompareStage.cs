using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Assets/Scenes/FilterCompare.unity: the same character doing the same thing three times, side by side -
// as it is / pixel filter / pixel filter + poses held at a low frame rate (PoseStepper).
// Every lane is its own copy of the level far apart from the others, with its own camera rendering into a texture.
// The pixel filter lives here only (no renderer feature, no project setting): the lane is rendered at 4x the pixel
// grid, averaged down, and drawn enlarged with hard pixels. The camera moves in whole pixels and the leftover is
// added when drawing, so the background does not shimmer while scrolling.
// Plays a demo loop; any move key takes over and all three follow the same input.
[DefaultExecutionOrder(-100)]
public class FilterCompareStage : MonoBehaviour
{
    [Serializable] public class Lane
    {
        public string title;
        public PlayerController2D player;
        public Camera cam;
        public bool pixel;
        [NonSerialized] public RenderTexture hi, mid, low;
        [NonSerialized] public Rect panel, uv;
        [NonSerialized] public float camX, camV;
        public RenderTexture Shown => pixel ? low : hi;
    }
    public Lane[] lanes;
    public PoseStepper stepper;

    [Tooltip("pixel grid, pixels per world unit (she is about 2.9 units tall)")]
    public int[] pixelSteps = { 48, 64 };     // chosen: 48 (she is 139 pixels tall); 64 (186) kept as the finer option
    public int pixelStep = 0;
    public float[] fpsSteps = { 8f, 12f, 15f, 24f };
    public int fpsStep = 1;
    [Tooltip("12 for idle and walking, 15 for the rest (PoseStepper); off = fpsSteps for every move")]
    public bool perMove = true;
    public float[] speedSteps = { 1f, 0.5f, 0.25f };
    public int speedStep;
    public bool gameZoom;     // false = close-up, true = as large as in the game (Playground camera)
    public bool demo = true;

    const int Super = 4;
    public string Move { get; private set; } = "";
    public int DemoLoops { get; private set; }
    Coroutine demoRun;
    float aimSide = 1f;
    float unit;               // screen pixels per world unit, the same in all three panels
    GUIStyle title, text, button;
    float Ui => Screen.height / 1080f;

    void OnEnable() { RenderPipelineManager.endCameraRendering += Downsample; }
    void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= Downsample;
        Time.timeScale = 1f;
        foreach (var l in lanes) Release(l);
    }

    void Start() { SetDemo(demo); }

    void SetDemo(bool on)
    {
        demo = on;
        if (demoRun != null) StopCoroutine(demoRun);
        demoRun = null;
        foreach (var l in lanes) { l.player.scriptedMove = null; l.player.scriptedDown = l.player.scriptedJumpHeld = false; }
        if (on) demoRun = StartCoroutine(Demo());
        else Move = "직접 조작";
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.tabKey.wasPressedThisFrame) SetDemo(!demo);
            else if (demo && (kb.aKey.isPressed || kb.dKey.isPressed || kb.wKey.isPressed || kb.sKey.isPressed || kb.spaceKey.isPressed
                || kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed || kb.upArrowKey.isPressed || kb.downArrowKey.isPressed)) SetDemo(false);
            if (kb.pKey.wasPressedThisFrame) Next(ref pixelStep, pixelSteps.Length);
            if (kb.fKey.wasPressedThisFrame) NextFps();
            if (kb.oKey.wasPressedThisFrame) NextSpeed();
            if (kb.zKey.wasPressedThisFrame) gameZoom = !gameZoom;
        }
        stepper.fps = fpsSteps[fpsStep]; stepper.perMove = perMove;
        Aim();
        Layout();
    }

    static void Next(ref int i, int n) => i = (i + 1) % n;
    // per move -> 8 -> 12 -> 15 -> 24 -> per move
    void NextFps()
    {
        if (perMove) { perMove = false; fpsStep = 0; }
        else if (fpsStep == fpsSteps.Length - 1) perMove = true;
        else fpsStep++;
    }
    void NextSpeed() { Next(ref speedStep, speedSteps.Length); Time.timeScale = speedSteps[speedStep]; }

    // the same aim (relative to the character) in every lane
    void Aim()
    {
        Vector2 aim = new Vector2(3f * aimSide, 1.9f);
        var mouse = Mouse.current;
        if (!demo && mouse != null)
        {
            Vector2 m = mouse.position.ReadValue(); m.y = Screen.height - m.y;
            foreach (var l in lanes)
            {
                if (!l.panel.Contains(m)) continue;
                Vector2 world = new Vector2(l.camX, CamY(l)) + new Vector2(m.x - l.panel.center.x, l.panel.center.y - m.y) / unit;
                aim = world - (Vector2)l.player.transform.position;
                if (mouse.leftButton.wasPressedThisFrame) Each(p => p.GetComponent<PlayerCombat>().PressAttack());
                lastAim = aim;
            }
            aim = lastAim;
        }
        foreach (var l in lanes) l.player.GetComponent<PlayerCombat>().scriptedAim = (Vector2)l.player.transform.position + aim;
    }
    Vector2 lastAim = new Vector2(3f, 1.9f);

    // ---- cameras and textures ----
    float LaneY(Lane l) => l.player.transform.parent.position.y;
    float CamY(Lane l) => LaneY(l) - 0.45f + l.panel.height / unit * 0.5f + 0.8f * Mathf.Max(0f, l.player.transform.position.y - LaneY(l));   // rises with a jump

    void Layout()
    {
        float s = Ui, gap = 12f * s, top = 92f * s, bottom = 118f * s;
        float w = (Screen.width - gap * (lanes.Length + 1)) / lanes.Length, h = Screen.height - top - bottom;
        int ppu = pixelSteps[pixelStep];
        float want = gameZoom ? Screen.height / 8.4f : h / 4.7f;
        int block = Mathf.Max(1, Mathf.RoundToInt(want / ppu));      // whole screen pixels per art pixel, so all blocks are equal
        unit = block * ppu;
        for (int i = 0; i < lanes.Length; ++i)
        {
            var l = lanes[i];
            l.panel = new Rect(Mathf.Round(gap + i * (w + gap)), Mathf.Round(top), Mathf.Round(w), Mathf.Round(h));
            int px = l.pixel ? block : 1;
            // two spare pixels: room to slide the image by the part of a pixel the camera skipped
            int tw = Mathf.CeilToInt(l.panel.width / px) + 2, th = Mathf.CeilToInt(l.panel.height / px) + 2;
            Textures(l, tw, th);
            l.cam.orthographicSize = th * px / unit * 0.5f;
            l.cam.aspect = tw / (float)th;
        }
    }

    void Textures(Lane l, int w, int h)
    {
        int k = l.pixel ? Super : 1;
        if (l.hi != null && l.hi.width == w * k && l.hi.height == h * k) return;
        Release(l);
        l.hi = New(w * k, h * k, FilterMode.Bilinear);
        if (l.pixel) { l.mid = New(w * 2, h * 2, FilterMode.Bilinear); l.low = New(w, h, FilterMode.Point); }
        l.cam.targetTexture = l.hi;
    }
    static RenderTexture New(int w, int h, FilterMode f) => new RenderTexture(w, h, 24) { filterMode = f, wrapMode = TextureWrapMode.Clamp };
    static void Release(Lane l)
    {
        if (l.cam != null) l.cam.targetTexture = null;
        foreach (var t in new[] { l.hi, l.mid, l.low }) if (t != null) { t.Release(); Destroy(t); }
        l.hi = l.mid = l.low = null;
    }

    void LateUpdate()
    {
        foreach (var l in lanes)
        {
            l.camX = Mathf.SmoothDamp(l.camX, l.player.transform.position.x, ref l.camV, 0.03f);
            float px = l.pixel ? 1f / pixelSteps[pixelStep] : 1f / unit;
            Vector2 want = new Vector2(l.camX, CamY(l));
            var snapped = new Vector2(Mathf.Round(want.x / px) * px, Mathf.Round(want.y / px) * px);
            l.cam.transform.position = new Vector3(snapped.x, snapped.y, -10f);
            float tw = l.cam.orthographicSize * 2f * l.cam.aspect, th = l.cam.orthographicSize * 2f;
            Vector2 size = new Vector2(l.panel.width / unit / tw, l.panel.height / unit / th), off = want - snapped;
            l.uv = new Rect(0.5f + off.x / tw - size.x * 0.5f, 0.5f + off.y / th - size.y * 0.5f, size.x, size.y);
        }
    }

    void Downsample(ScriptableRenderContext ctx, Camera c)
    {
        foreach (var l in lanes)
            if (l.pixel && l.cam == c && l.low != null) { Graphics.Blit(l.hi, l.mid); Graphics.Blit(l.mid, l.low); }
    }

    // ---- demo ----
    void Each(Action<PlayerController2D> a) { foreach (var l in lanes) a(l.player); }
    void Go(float move, bool run = true, bool down = false)
    {
        Each(p => { p.scriptedMove = move; p.scriptedRun = run; p.scriptedDown = down; p.scriptedJumpHeld = false; });
        if (Mathf.Abs(move) > 0f) aimSide = Mathf.Sign(move);
    }

    IEnumerator Demo()
    {
        Go(0f);
        while (true)
        {
            foreach (var l in lanes)      // back to the middle, all three exactly alike
            {
                var p = new Vector2(0f, LaneY(l));
                l.player.transform.position = p;
                var rb = l.player.GetComponent<Rigidbody2D>(); rb.position = p; rb.linearVelocity = Vector2.zero;
                l.camX = 0f; l.camV = 0f;
            }
            aimSide = 1f;
            Move = "대기"; Go(0f); yield return new WaitForSeconds(1.6f);
            Move = "걷기"; Go(1f, false); yield return new WaitForSeconds(2.2f);
            Move = "달리기"; Go(1f); yield return new WaitForSeconds(1.8f);
            Move = "뒤돌아 달리기"; Go(-1f); yield return new WaitForSeconds(1.8f);
            Move = "달리며 점프"; Each(p => p.PressJump()); yield return new WaitForSeconds(1.2f);
            Move = "대쉬"; Each(p => p.PressDash()); yield return new WaitForSeconds(0.7f);
            Move = "앉기"; Go(0f, true, true); yield return new WaitForSeconds(0.8f);
            Move = "앉아 걷기"; Go(1f, true, true); yield return new WaitForSeconds(1.6f);
            Move = "달리기"; Go(1f); yield return new WaitForSeconds(0.6f);
            Move = "슬라이딩"; Go(1f, true, true); yield return null; Each(p => p.PressDash());   // Down must be read first, or it is a dash
            yield return new WaitForSeconds(0.5f);
            Go(0f); yield return new WaitForSeconds(0.7f);
            Move = "3연속 베기";
            for (int n = 0; n < 2; ++n)
            {
                for (int i = 0; i < 3; ++i) { Each(p => p.GetComponent<PlayerCombat>().PressAttack()); yield return new WaitForSeconds(0.27f); }
                yield return new WaitForSeconds(1.1f);
            }
            Move = "뒷걸음질"; Go(-1f); aimSide = 1f; yield return new WaitForSeconds(1.4f);
            Go(0f); aimSide = 1f; yield return new WaitForSeconds(0.4f);
            DemoLoops++;
        }
    }

    // ---- screen ----
    void OnGUI()
    {
        float s = Ui;
        if (title == null)
        {
            title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            button = new GUIStyle(GUI.skin.button);
            title.normal.textColor = Color.white; text.normal.textColor = new Color(0.8f, 0.84f, 0.9f);
        }
        title.fontSize = Mathf.RoundToInt(30f * s); text.fontSize = Mathf.RoundToInt(20f * s); button.fontSize = Mathf.RoundToInt(20f * s);

        foreach (var l in lanes)
        {
            if (Event.current.type == EventType.Repaint && l.Shown != null) GUI.DrawTextureWithTexCoords(l.panel, l.Shown, l.uv, false);
            bool stepped = l.player.gameObject == stepper.gameObject;
            string head = !stepped ? l.title : perMove ? "픽셀 필터 + 동작별 프레임" : $"픽셀 필터 + {fpsSteps[fpsStep]:0}프레임";
            string sub = !l.pixel ? "지금 게임 그대로" : stepped ? $"지금 포즈 초당 {stepper.CurrentFps:0}장, 이동은 부드럽게" : "포즈는 매 프레임";
            GUI.Label(new Rect(l.panel.x, 8f * s, l.panel.width, 44f * s), head, title);
            GUI.Label(new Rect(l.panel.x, 50f * s, l.panel.width, 34f * s), sub, text);
        }

        float y = Screen.height - 108f * s, h = 46f * s, w = 300f * s, g = 14f * s, x = (Screen.width - w * 5f - g * 4f) / 2f;
        bool B(string label) { bool hit = GUI.Button(new Rect(x, y, w, h), label, button); x += w + g; return hit; }
        if (B(demo ? "Tab  자동 시연 중" : "Tab  직접 조작 중")) SetDemo(!demo);
        if (B($"P  픽셀: 캐릭터 키 약 {Mathf.RoundToInt(pixelSteps[pixelStep] * 2.9f)}칸")) Next(ref pixelStep, pixelSteps.Length);
        if (B(perMove ? $"F  포즈: 걷기 {stepper.slowFps:0} / 그 외 {stepper.fastFps:0}" : $"F  포즈: 모두 {fpsSteps[fpsStep]:0}장")) NextFps();
        if (B($"O  재생 속도: {speedSteps[speedStep] * 100f:0}%")) NextSpeed();
        if (B(gameZoom ? "Z  크기: 실제 게임" : "Z  크기: 확대")) gameZoom = !gameZoom;
        GUI.Label(new Rect(0f, Screen.height - 52f * s, Screen.width, 40f * s),
            $"[{Move}]   A/D 달리기 (Ctrl 걷기) · Space 점프 · Shift 대쉬 · S 앉기 · S+Shift 슬라이딩 · 마우스 조준/클릭 공격 · Q 무기", text);
    }
}
