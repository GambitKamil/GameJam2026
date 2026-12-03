using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Phone controls by gesture, with almost nothing drawn on the screen:
//   hold the left / right half of the screen  -> walk that way; slide the finger back past its start to turn round
//   ...and slide the held finger further that way -> run (ease it back -> walk again; double-tap and hold also runs)
//   swipe up                                  -> jump (stand up first if crouched)
//   swipe down                                -> crouch (stays crouched until a swipe up)
//   tap the thing itself (door, bread, crate)  -> use it (E), if it is within reach; a tap never walks
//   in the water: swipe up / down and keep the finger down -> swim up / down;
//                 press and hold on the valve               -> hold E
// Small buttons remain only for what has no gesture: pause, R (restart), and Q / F in the scenes that use them.
// While a script aims with the pointer (bread throw, sheet rope), touches aim instead, except at the screen edges.
// GameInput reads the result as if the matching keys were pressed. Runs before every gameplay script each frame.
[DefaultExecutionOrder(-10000)]
public sealed class TouchControls : MonoBehaviour
{
    // Left..Crouch are made by gestures; Q..Restart are buttons on the screen.
    private enum Pad { Left, Right, Up, Down, Jump, Use, Crouch, Q, F, Pause, Restart }
    private const int PadCount = 11;
    private const int MouseFinger = -100;
    private const int NoFinger = int.MinValue;
    public const int InjectedFinger = 1000;
    private const float DoubleTapSeconds = 0.32f;
    private const float TapSeconds = 0.28f;
    private const float SwipeSeconds = 0.45f;
    private const float RunPull = 0.07f;       // screen-width share the held finger is slid in its direction to run
    private const float WalkPull = 0.045f;     // ...and eased back under to walk again
    private const float UseHoldSeconds = 0.35f;
    private const float EdgeBand = 0.14f;      // screen-width share that still walks while aiming
    private const float HitSlack = 1.2f;
    private const float HintSeconds = 7f;
    private const float TopBand = 0.2f;        // screen-height share at the top: a touch there shows the pause button
    private const float PauseShowSeconds = 3.5f;

    // Shows the controls off a phone too (editor tests); the mouse then acts as one finger.
    public static bool ForceOnDesktop { get; set; }

    private static TouchControls instance;
    private static readonly bool[] held = new bool[PadCount];
    private static readonly bool[] pressed = new bool[PadCount];
    private static readonly bool[] released = new bool[PadCount];
    private static bool running;       // double-tap and hold
    private static bool pulledToRun;   // a walking finger slid far enough in its direction

    public static bool Visible => instance != null && instance.shown;
    public static bool OwnsPointer => Visible;
    public static bool PointerDown { get; private set; }
    public static bool PointerHeld { get; private set; }
    public static bool PointerUp { get; private set; }
    public static Vector2 PointerPosition { get; private set; }
    public static bool CrouchLatched => instance != null && instance.crouchLatched;
    // The last gesture recognised, for tests and on-device debugging.
    public static string LastGesture { get; private set; } = "";

    private enum Kind { Button, Move, Swipe, Pointer, UseHold, Reveal }

    private sealed class Finger
    {
        public Kind kind;
        public Pad pad;          // Button
        public int side;         // Move: -1 left, +1 right
        public int vertical;     // Swipe while swimming: -1 down, +1 up
        public Vector2 start;
        public float startTime;
        public Vector2 flickFrom;
        public float flickTime;
        public float travel;     // furthest distance from the start, pixels
        public float anchor;     // Move: x the pull to run is measured from (the touch point, or where it turned)
        public bool pulled;      // Move: slid far enough to run
    }

    private sealed class Button
    {
        public Pad pad;
        public RectTransform rect;
        public Image fill;
        public Image ring;
        public bool visible = true;
    }

    private readonly Button[] buttons = new Button[PadCount];
    private readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
    private readonly HashSet<Pad> scripted = new HashSet<Pad>();
    private readonly HashSet<Pad> pulse = new HashSet<Pad>();
    private readonly float[] lastSideRelease = { -10f, -10f };
    private readonly bool[] resolved = new bool[PadCount];
    private readonly List<(int id, TouchPhase phase, Vector2 position)> touches = new List<(int, TouchPhase, Vector2)>();
    private readonly List<(int frame, int id, TouchPhase phase, Vector2 position)> injected = new List<(int, int, TouchPhase, Vector2)>();
    private Canvas canvas;
    private RectTransform safe;
    private Rect appliedSafeArea;
    private bool shown;
    private int pointerFinger = NoFinger;
    private float nextSceneScan;
    private bool sceneUsesQ;
    private bool sceneUsesF;
    private SwimmingController swimmer;
    private SideViewPlayer player;
    private Camera view;
    private bool crouchLatched;
    private float pauseShownUntil = -1f;
    private Image[] ripples;
    private float[] rippleAge;
    private int nextRipple;
    private Text hint;
    private float hintShownAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;
        var go = new GameObject("Touch Controls");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TouchControls>();
        instance.Build();
    }

    // ---------------------------------------------------------------- what GameInput reads

    public static bool Held(KeyCode key)
    {
        if (!Visible) return false;
        if (key == KeyCode.LeftShift || key == KeyCode.RightShift)
            return (running || pulledToRun) && (held[(int)Pad.Left] || held[(int)Pad.Right]);
        return TryPad(key, out Pad pad) && held[(int)pad];
    }

    public static bool Down(KeyCode key) => Visible && TryPad(key, out Pad pad) && pressed[(int)pad];

    public static bool Up(KeyCode key) => Visible && TryPad(key, out Pad pad) && released[(int)pad];

    public static float Axis(string axis)
    {
        if (!Visible) return 0f;
        if (axis == "Horizontal")
            return (held[(int)Pad.Right] ? 1f : 0f) - (held[(int)Pad.Left] ? 1f : 0f);
        if (axis == "Vertical")
            return (held[(int)Pad.Up] ? 1f : 0f) - (held[(int)Pad.Down] ? 1f : 0f);
        return 0f;
    }

    private static bool TryPad(KeyCode key, out Pad pad)
    {
        switch (key)
        {
            case KeyCode.Space: pad = Pad.Jump; return true;
            case KeyCode.E: pad = Pad.Use; return true;
            case KeyCode.LeftControl: case KeyCode.RightControl: pad = Pad.Crouch; return true;
            case KeyCode.Q: pad = Pad.Q; return true;
            case KeyCode.F: pad = Pad.F; return true;
            case KeyCode.Escape: pad = Pad.Pause; return true;
            case KeyCode.R: pad = Pad.Restart; return true;
            case KeyCode.LeftArrow: case KeyCode.A: pad = Pad.Left; return true;
            case KeyCode.RightArrow: case KeyCode.D: pad = Pad.Right; return true;
            case KeyCode.UpArrow: case KeyCode.W: pad = Pad.Up; return true;
            case KeyCode.DownArrow: case KeyCode.S: pad = Pad.Down; return true;
            default: pad = Pad.Pause; return false;
        }
    }

    // ---------------------------------------------------------------- test hooks

    // Holds a pad by name ("Right", "Jump", "Q", ...) as if a finger or gesture held it.
    public static void Press(string pad, bool on)
    {
        if (instance == null || !System.Enum.TryParse(pad, out Pad p)) return;
        if (on) instance.scripted.Add(p); else instance.scripted.Remove(p);
    }

    // Queues a fake touch for a later frame. x01 / y01 are screen fractions (0,0 = bottom left);
    // finger ids start at InjectedFinger.
    public static void Inject(int finger, string phase, float x01, float y01, int afterFrames)
    {
        if (instance == null || !System.Enum.TryParse(phase, out TouchPhase p)) return;
        instance.injected.Add((Time.frameCount + Mathf.Max(1, afterFrames), InjectedFinger + finger, p,
            new Vector2(x01 * Screen.width, y01 * Screen.height)));
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    // ---------------------------------------------------------------- per frame

    private void Update()
    {
        bool wanted = (Application.isMobilePlatform || ForceOnDesktop) && InGameplay();
        if (wanted != shown)
        {
            shown = wanted;
            canvas.enabled = wanted;
            ClearAll();
            // No gesture caption over the game: the gestures are shown in the menu's Controls page.
        }
        if (!shown)
            return;

        FitSafeArea();
        if (Time.unscaledTime >= nextSceneScan)
            ScanScene();
        bool swimming = Swimming;
        if (swimming)
            crouchLatched = false;
        SetVisible(Pad.Q, sceneUsesQ);
        SetVisible(Pad.F, sceneUsesF && !swimming);
        // The screen stays clean while playing: the pause button only comes up after a touch at the top.
        SetVisible(Pad.Pause, Time.unscaledTime < pauseShownUntil || HeldBy(Pad.Pause));
        SetVisible(Pad.Restart, false);

        ReadTouches();
        Track(swimming);
        Resolve(swimming);
        Paint();
    }

    private bool Swimming => swimmer != null && swimmer.IsSwimming;

    private static bool InGameplay()
    {
        if (GameOverScreen.Showing)
            return false;
        GameManager game = GameManager.Instance;
        if (game != null)
            return game.State == GameState.Playing;
        // A level played straight from the editor, without the Main scene.
        return SceneManager.GetActiveScene().name != "Main";
    }

    private void ScanScene()
    {
        nextSceneScan = Time.unscaledTime + 1f;
        bool vent = FindAnyObjectByType<VentilationPlayerActions>() != null;
        sceneUsesQ = vent;   // the cell's bread is taken with a tap on the loaf and thrown with a swipe
        sceneUsesF = vent;
        swimmer = FindAnyObjectByType<SwimmingController>();
        player = FindAnyObjectByType<SideViewPlayer>();
        if (view == null || !view.isActiveAndEnabled)
            view = Camera.main;
    }

    private void ReadTouches()
    {
        touches.Clear();
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            touches.Add((t.fingerId, t.phase, t.position));
        }
        for (int i = 0; i < injected.Count; i++)
        {
            if (injected[i].frame > Time.frameCount) continue;
            touches.Add((injected[i].id, injected[i].phase, injected[i].position));
            injected.RemoveAt(i--);
        }
        if (Input.touchCount == 0 && !Application.isMobilePlatform)
        {
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0)) touches.Add((MouseFinger, TouchPhase.Began, mouse));
            else if (Input.GetMouseButtonUp(0)) touches.Add((MouseFinger, TouchPhase.Ended, mouse));
            else if (Input.GetMouseButton(0)) touches.Add((MouseFinger, TouchPhase.Moved, mouse));
        }
    }

    private void Track(bool swimming)
    {
        PointerDown = PointerUp = false;
        bool aim = GameInput.AimWanted;
        float now = Time.unscaledTime;
        float swipeDistance = Screen.height * 0.07f;
        float tapDistance = Screen.height * 0.035f;
        float turnDistance = Screen.width * 0.03f;

        foreach (var (id, phase, position) in touches)
        {
            bool ended = phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
            fingers.TryGetValue(id, out Finger f);

            if (f == null)
            {
                Button hit = HitTest(position);
                // A touch along the top edge only brings up the pause button; it does not walk or jump.
                if (hit == null && !aim && position.y > Screen.height * (1f - TopBand))
                {
                    pauseShownUntil = now + PauseShowSeconds;
                    LastGesture = $"top touch: pause shown at {Time.frameCount}";
                    if (!ended)
                        fingers[id] = new Finger { kind = Kind.Reveal, start = position, startTime = now };
                    continue;
                }
                if (hit != null && hit.pad == Pad.Pause)
                    pauseShownUntil = now + PauseShowSeconds;
                if (ended)
                {
                    // A quick tap can begin and end inside one frame: Unity then shows only its end.
                    if (hit != null) pulse.Add(hit.pad);
                    else if (aim && !AtEdge(position)) { PointerPosition = position; PointerDown = PointerUp = true; }
                    else Tap(position);
                    continue;
                }
                f = new Finger { start = position, startTime = now, anchor = position.x, flickFrom = position, flickTime = now };
                fingers[id] = f;
                if (hit != null)
                {
                    f.kind = Kind.Button;
                    f.pad = hit.pad;
                }
                else if (aim && !AtEdge(position) && pointerFinger == NoFinger)
                {
                    f.kind = Kind.Pointer;
                    pointerFinger = id;
                    PointerPosition = position;
                    PointerDown = true;
                }
                else
                {
                    f.kind = Kind.Move;
                    f.side = position.x < Screen.width * 0.5f ? -1 : 1;
                    if (now - lastSideRelease[f.side < 0 ? 0 : 1] < DoubleTapSeconds)
                        running = true;
                }
                continue;
            }

            f.travel = Mathf.Max(f.travel, Vector2.Distance(position, f.start));
            if (f.kind == Kind.Pointer)
                PointerPosition = position;

            if (ended)
            {
                if (f.kind == Kind.Pointer)
                {
                    PointerUp = true;
                    pointerFinger = NoFinger;
                }
                else if (f.kind == Kind.Move)
                {
                    lastSideRelease[f.side < 0 ? 0 : 1] = now;
                    if (now - f.startTime < TapSeconds && f.travel < tapDistance)
                        Tap(position);
                }
                fingers.Remove(id);
                continue;
            }

            if (f.kind != Kind.Move)
                continue;

            // Like a small joystick around where the finger went down: a little way to the side walks, further
            // runs, easing back walks again, and sliding back past the start turns him round (and walks that
            // way). Past the run point the start point is dragged along, so turning back is never a long slide.
            float pull = (position.x - f.anchor) * f.side;
            float pullCap = Screen.width * (RunPull + 0.02f);
            if (pull > pullCap) { f.anchor = position.x - pullCap * f.side; pull = pullCap; }
            if (pull < -turnDistance)
            {
                f.side = -f.side;
                f.anchor = position.x;
                f.pulled = false;
                pull = 0f;
            }
            if (!f.pulled && pull > Screen.width * RunPull) { f.pulled = true; LastGesture = $"pulled to run at {Time.frameCount}"; }
            else if (f.pulled && pull < Screen.width * WalkPull) f.pulled = false;

            // A flick up or down, measured over the last moment only, so it also works mid-walk.
            if (now - f.flickTime > SwipeSeconds)
            {
                f.flickFrom = position;
                f.flickTime = now;
            }
            Vector2 flick = position - f.flickFrom;
            if (Mathf.Abs(flick.y) > swipeDistance && Mathf.Abs(flick.y) > Mathf.Abs(flick.x) * 1.3f)
            {
                f.flickFrom = position;
                f.flickTime = now;
                // A finger that went straight into a swipe is a swipe; one that was walking keeps walking.
                if (now - f.startTime < SwipeSeconds && f.travel < swipeDistance * 1.8f)
                    f.kind = Kind.Swipe;
                Swipe(flick.y > 0f ? 1 : -1, swimming, f);
            }
            else if (swimming && now - f.startTime > UseHoldSeconds && f.travel < tapDistance && OverOffer(position))
            {
                // Press and hold on the thing in the water (the rusted valve): keep heaving at it.
                f.kind = Kind.UseHold;
            }
        }

        // A finger the OS forgot about (app switch) must not stay pressed. Injected test fingers
        // (ids from InjectedFinger up) are left to their own Ended event.
        if (Input.touchCount == 0 && !Input.GetMouseButton(0) && fingers.Count > 0)
        {
            foreach (int id in new List<int>(fingers.Keys))
            {
                if (id >= InjectedFinger) continue;
                if (id == pointerFinger)
                {
                    PointerUp = true;
                    pointerFinger = NoFinger;
                }
                fingers.Remove(id);
            }
        }
        PointerHeld = pointerFinger != NoFinger;
    }

    private bool HeldBy(Pad pad)
    {
        foreach (Finger f in fingers.Values)
            if (f.kind == Kind.Button && f.pad == pad) return true;
        return false;
    }

    private static bool AtEdge(Vector2 screen) =>
        screen.x < Screen.width * EdgeBand || screen.x > Screen.width * (1f - EdgeBand);

    private void Swipe(int direction, bool swimming, Finger f)
    {
        LastGesture = (direction > 0 ? "swipe up" : "swipe down") + $" at {Time.frameCount}";
        if (swimming)
        {
            // Keep swimming that way while the finger stays down; up also climbs out at a ledge.
            f.vertical = direction;
            if (direction > 0) pulse.Add(Pad.Jump);
            return;
        }
        if (direction < 0)
            crouchLatched = true;
        else if (crouchLatched)
            crouchLatched = false;
        else
            pulse.Add(Pad.Jump);
    }

    // ---------------------------------------------------------------- tap to use

    // Something the prisoner can use right now (a door, the bread, a crate), offered by its script each frame.
    private struct Offer
    {
        public Transform target;
        public Vector3 point;
        public float radius;
        public int frame;
    }

    private readonly List<Offer> offers = new List<Offer>();

    public static void OfferUse(Transform target, Vector3 point, float radius)
    {
        if (instance == null || !instance.shown) return;
        int frame = Time.frameCount;
        List<Offer> list = instance.offers;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].target == target && list[i].point == point)
            {
                Offer o = list[i];
                o.frame = frame;
                list[i] = o;
                return;
            }
        }
        list.Add(new Offer { target = target, point = point, radius = radius, frame = frame });
    }

    // Tap: use the thing under the finger, if the prisoner can use it from where he stands.
    // A tap anywhere else does nothing, and a tap never walks him anywhere.
    private void Tap(Vector2 screen)
    {
        ShowRipple(screen);
        bool hit = OverOffer(screen);
        if (hit) { LastUseTarget = lastOverTarget; LastUseFrame = Time.frameCount; }
        LastGesture = $"tap {screen.x:F0},{screen.y:F0} {(hit ? "use" : "nothing")} at {Time.frameCount}";
        if (hit)
            pulse.Add(Pad.Use);
    }

    // The thing the last "use" tap landed on (several tappable things side by side, like a panel of switches).
    public static Transform LastUseTarget { get; private set; }
    public static int LastUseFrame { get; private set; } = -1;
    private Transform lastOverTarget;

    private bool OverOffer(Vector2 screen)
    {
        if (view == null || !view.isActiveAndEnabled) view = Camera.main;
        if (view == null) return false;
        int frame = Time.frameCount;
        offers.RemoveAll(o => frame - o.frame > 2 || (o.target == null && o.radius <= 0f));
        float pad = Screen.height * 0.05f;
        foreach (Offer o in offers)
        {
            Rect rect = o.target != null ? ScreenRect(o.target) : ScreenRect(o.point, o.radius);
            if (rect.width <= 0f) continue;
            rect.xMin -= pad; rect.yMin -= pad; rect.xMax += pad; rect.yMax += pad;
            if (rect.Contains(screen))
            {
                // Pick the offer whose centre is nearest the finger.
                Transform best = o.target;
                float bestDistance = (rect.center - screen).sqrMagnitude;
                foreach (Offer other in offers)
                {
                    if (other.target == null || other.target == o.target) continue;
                    Rect r2 = ScreenRect(other.target);
                    if (r2.width <= 0f) continue;
                    float d2 = (r2.center - screen).sqrMagnitude;
                    if (d2 < bestDistance) { bestDistance = d2; best = other.target; }
                }
                lastOverTarget = best;
                return true;
            }
        }
        return false;
    }

    private Rect ScreenRect(Transform target)
    {
        bool any = false;
        var bounds = new Bounds(target.position, Vector3.zero);
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any)
            foreach (Collider c in target.GetComponentsInChildren<Collider>())
            {
                if (!any) { bounds = c.bounds; any = true; }
                else bounds.Encapsulate(c.bounds);
            }
        if (!any) return ScreenRect(target.position, 0.3f);
        return ScreenRect(bounds);
    }

    private Rect ScreenRect(Vector3 point, float radius) =>
        ScreenRect(new Bounds(point, Vector3.one * radius * 2f));

    private Rect ScreenRect(Bounds b)
    {
        float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? b.min.x : b.max.x,
                (i & 2) == 0 ? b.min.y : b.max.y,
                (i & 4) == 0 ? b.min.z : b.max.z);
            Vector3 s = view.WorldToScreenPoint(corner);
            if (s.z <= 0f) return default;
            xMin = Mathf.Min(xMin, s.x); yMin = Mathf.Min(yMin, s.y);
            xMax = Mathf.Max(xMax, s.x); yMax = Mathf.Max(yMax, s.y);
        }
        return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
    }

    // Turns fingers and gestures into the pad states GameInput reads.
    private void Resolve(bool swimming)
    {
        System.Array.Clear(resolved, 0, PadCount);
        pulledToRun = false;
        foreach (Finger f in fingers.Values)
        {
            if (f.kind == Kind.Move && f.pulled) pulledToRun = true;
            switch (f.kind)
            {
                case Kind.Button: resolved[(int)f.pad] = true; break;
                case Kind.Move:
                    resolved[(int)(f.side < 0 ? Pad.Left : Pad.Right)] = true;
                    if (swimming && f.vertical != 0) resolved[(int)(f.vertical > 0 ? Pad.Up : Pad.Down)] = true;
                    break;
                case Kind.Swipe:
                    if (swimming && f.vertical != 0) resolved[(int)(f.vertical > 0 ? Pad.Up : Pad.Down)] = true;
                    break;
                case Kind.UseHold: resolved[(int)Pad.Use] = true; break;
            }
        }
        resolved[(int)Pad.Crouch] = crouchLatched;

        for (int i = 0; i < PadCount; i++)
        {
            bool on = resolved[i] || scripted.Contains((Pad)i) || pulse.Contains((Pad)i);
            if (buttons[i] != null && !buttons[i].visible) on = false;
            pressed[i] = on && !held[i];
            released[i] = !on && held[i];
            held[i] = on;
        }
        pulse.Clear();   // a tap or swipe is held for exactly one frame
        if (!held[(int)Pad.Left] && !held[(int)Pad.Right])
            running = false;
    }

    private Button HitTest(Vector2 screen)
    {
        Button best = null;
        float bestDistance = float.MaxValue;
        foreach (Button b in buttons)
        {
            if (b == null || !b.visible) continue;
            Vector2 center = b.rect.position;
            float radius = b.rect.rect.width * 0.5f * b.rect.lossyScale.x * HitSlack;
            float distance = Vector2.Distance(screen, center);
            if (distance < radius && distance < bestDistance)
            {
                best = b;
                bestDistance = distance;
            }
        }
        return best;
    }

    private void ClearAll()
    {
        fingers.Clear();
        scripted.Clear();
        pulse.Clear();
        injected.Clear();
        pointerFinger = NoFinger;
        PointerDown = PointerHeld = PointerUp = false;
        running = false;
        pulledToRun = false;
        crouchLatched = false;
        for (int i = 0; i < PadCount; i++)
            held[i] = pressed[i] = released[i] = false;
    }

    private void SetVisible(Pad pad, bool visible)
    {
        Button b = buttons[(int)pad];
        if (b == null || b.visible == visible) return;
        b.visible = visible;
        b.rect.gameObject.SetActive(visible);
        if (!visible)
            foreach (var key in new List<int>(fingers.Keys))
                if (fingers[key].kind == Kind.Button && fingers[key].pad == pad) fingers.Remove(key);
    }

    private void Paint()
    {
        foreach (Button b in buttons)
        {
            if (b == null || !b.visible) continue;
            bool on = held[(int)b.pad];
            b.fill.color = on ? new Color(1f, 1f, 1f, 0.32f) : new Color(0.05f, 0.05f, 0.06f, 0.3f);
            b.ring.color = new Color(1f, 1f, 1f, on ? 0.8f : 0.4f);
            b.rect.localScale = Vector3.one * (on ? 0.93f : 1f);
        }
        for (int i = 0; i < ripples.Length; i++)
        {
            if (!ripples[i].enabled) continue;
            rippleAge[i] += Time.unscaledDeltaTime;
            float k = rippleAge[i] / 0.4f;
            if (k >= 1f) { ripples[i].enabled = false; continue; }
            ripples[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.2f, k);
            ripples[i].color = new Color(1f, 1f, 1f, 0.6f * (1f - k));
        }
        if (hintShownAt >= 0f)
        {
            float t = Time.unscaledTime - hintShownAt;
            float a = Mathf.Clamp01(t / 0.4f) * Mathf.Clamp01((HintSeconds - t) / 0.8f);
            hint.color = new Color(1f, 1f, 1f, 0.85f * a);
            if (t > HintSeconds)
            {
                hintShownAt = -1f;
                hint.color = Color.clear;
            }
        }
    }

    private void ShowRipple(Vector2 screen)
    {
        Image ripple = ripples[nextRipple];
        rippleAge[nextRipple] = 0f;
        nextRipple = (nextRipple + 1) % ripples.Length;
        ripple.rectTransform.position = screen;
        ripple.enabled = true;
    }

    private void FitSafeArea()
    {
        Rect area = Screen.safeArea;
        if (area == appliedSafeArea || Screen.width <= 0 || Screen.height <= 0)
            return;
        appliedSafeArea = area;
        safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
        safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------------- building

    private void Build()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        canvas.enabled = false;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
        safe.SetParent(transform, false);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = safe.offsetMax = Vector2.zero;

        Sprite disc = MakeDisc(false);
        Sprite ring = MakeDisc(true);
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var bottomRight = new Vector2(1f, 0f);
        var topRight = new Vector2(1f, 1f);

        Add(Pad.Q, bottomRight, new Vector2(-150f, 170f), 140f, disc, ring, font, "Q");
        Add(Pad.F, bottomRight, new Vector2(-150f, 340f), 140f, disc, ring, font, "F");
        Add(Pad.Pause, topRight, new Vector2(-90f, -90f), 110f, disc, ring, font, "II");
        Add(Pad.Restart, topRight, new Vector2(-230f, -90f), 110f, disc, ring, font, "R");

        ripples = new Image[4];
        rippleAge = new float[ripples.Length];
        for (int i = 0; i < ripples.Length; i++)
        {
            ripples[i] = Child((RectTransform)transform, "Tap Ripple", ring, 130f);
            ripples[i].enabled = false;
        }

        hint = new GameObject("Gesture Hint", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        hint.rectTransform.SetParent(safe, false);
        hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        hint.rectTransform.sizeDelta = new Vector2(1500f, 90f);
        hint.rectTransform.anchoredPosition = new Vector2(0f, -80f);
        hint.font = font;
        hint.fontSize = 30;
        hint.alignment = TextAnchor.MiddleCenter;
        hint.color = Color.clear;
        hint.raycastTarget = false;
        hint.text = "Hold left or right to walk, slide further to run     Swipe up to jump     Swipe down to crouch     Tap a thing to use it     Touch the top for pause";
    }

    private void Add(Pad pad, Vector2 anchor, Vector2 position, float size, Sprite disc, Sprite ring, Font font, string label)
    {
        var rect = new GameObject(pad.ToString(), typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(safe, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = position;

        var button = new Button { pad = pad, rect = rect };
        button.fill = Child(rect, "Fill", disc, size);
        button.ring = Child(rect, "Ring", ring, size);
        var text = new GameObject(label, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(rect, false);
        text.rectTransform.sizeDelta = new Vector2(size, size * 0.5f);
        text.font = font;
        text.fontSize = Mathf.RoundToInt(size * 0.3f);
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1f, 1f, 1f, 0.8f);
        text.text = label;
        text.raycastTarget = false;
        buttons[(int)pad] = button;
    }

    private static Image Child(RectTransform parent, string name, Sprite sprite, float size)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        image.rectTransform.sizeDelta = new Vector2(size, size);
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static Sprite MakeDisc(bool ringOnly)
    {
        const int n = 128;
        var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[n * n];
        float r = n * 0.5f - 1f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
            float a = Mathf.Clamp01(r - d + 0.5f);
            if (ringOnly)
                a *= Mathf.Clamp01(d - (r - 4f) + 0.5f);
            pixels[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
