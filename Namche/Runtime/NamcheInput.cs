using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Keyboard, mouse and gamepad in one place. Set Scripted to drive the game from code (used by the tests).
public static class NamcheInput
{
    public static bool Scripted;
    public static Vector2 ScriptMove, ScriptLook;
    public static bool ScriptRun, ScriptJump, ScriptUse;

    static float quietUntil;
    static bool Quiet { get { return Time.unscaledTime < quietUntil; } }
    /// The key that closed a menu must not also do something in the game.
    public static void Swallow() { quietUntil = Time.unscaledTime + 0.2f; }
    static bool TakeUse() { bool u = ScriptUse; ScriptUse = false; return u; }

    /// The bike's own controls, read apart so throttle and brake can be used together.
    /// Keys give 0 or 1 and say so (the bike ramps them); the pad's stick and triggers are analog.
    public struct BikeControls
    {
        public float steer, throttle, brake;   // steer: -1 = left, 1 = right
        public float weight;                   // the rider's weight: 1 = back (nose up), -1 = forward (nose down)
        public bool steerKey, throttleKey, brakeKey;
    }

    /// Softer near the middle of the stick, full at the edge.
    static float Expo(float x) { return x * (0.45f + 0.55f * x * x); }
    static float Trigger(float t) { return t < 0.05f ? 0f : Mathf.Clamp01((t - 0.05f) / 0.95f); }
    static BikeControls ScriptBike() { BikeControls c = new BikeControls(); c.steer = ScriptMove.x; c.throttle = Mathf.Max(0f, ScriptMove.y); c.brake = Mathf.Max(0f, -ScriptMove.y); return c; }

#if ENABLE_INPUT_SYSTEM
    static bool Down(Key k) { return !Quiet && Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame; }
    static bool Held(Key k) { return Keyboard.current != null && Keyboard.current[k].isPressed; }
    static Gamepad Pad { get { return Gamepad.current; } }

    /// The big map is open: the movement keys slide the map, not the climber.
    public static bool MapUp;
    public static Vector2 Move { get { return MapUp ? Vector2.zero : Stick; } }
    public static Vector2 Stick
    {
        get
        {
            if (Scripted) return ScriptMove;
            Vector2 v = new Vector2((Held(Key.D) || Held(Key.RightArrow) ? 1 : 0) - (Held(Key.A) || Held(Key.LeftArrow) ? 1 : 0), (Held(Key.W) || Held(Key.UpArrow) ? 1 : 0) - (Held(Key.S) || Held(Key.DownArrow) ? 1 : 0));
            if (Pad != null)
            {
                v += Pad.leftStick.ReadValue();
                v.y += Pad.rightTrigger.ReadValue() - Pad.leftTrigger.ReadValue();
            }
            return new Vector2(Mathf.Clamp(v.x, -1, 1), Mathf.Clamp(v.y, -1, 1));
        }
    }
    public static Vector2 Look
    {
        get
        {
            if (Scripted) return ScriptLook;
            if (MapUp) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked) v += Mouse.current.delta.ReadValue() * 0.11f;
            if (Pad != null) v += Pad.rightStick.ReadValue() * (150f * Time.deltaTime);
            return v;
        }
    }
    /// Bike: A/D or the left stick (with expo) steer, W or RT is throttle, S or LT is brake, Shift/Ctrl or the stick's up-down move the rider's weight.
    public static BikeControls Bike
    {
        get
        {
            if (MapUp) return new BikeControls();
            if (Scripted) return ScriptBike();
            BikeControls c = new BikeControls();
            float kx = (Held(Key.D) || Held(Key.RightArrow) ? 1 : 0) - (Held(Key.A) || Held(Key.LeftArrow) ? 1 : 0);
            bool gas = Held(Key.W) || Held(Key.UpArrow), stop = Held(Key.S) || Held(Key.DownArrow);
            c.steer = kx;
            c.steerKey = kx != 0f;
            c.throttle = gas ? 1f : 0f;
            c.throttleKey = gas;
            c.brake = stop ? 1f : 0f;
            c.brakeKey = stop;
            c.weight = (Held(Key.LeftShift) ? 1f : 0f) - (Held(Key.LeftCtrl) ? 1f : 0f);
            if (Pad != null)
            {
                Vector2 s = Pad.leftStick.ReadValue();
                if (!c.steerKey) c.steer = Expo(Mathf.Clamp(s.x, -1f, 1f));
                float rt = Trigger(Pad.rightTrigger.ReadValue()), lt = Trigger(Pad.leftTrigger.ReadValue());
                if (rt > c.throttle) { c.throttle = rt; c.throttleKey = false; }
                if (lt > c.brake) { c.brake = lt; c.brakeKey = false; }
                if (Mathf.Abs(s.y) > Mathf.Abs(c.weight)) c.weight = -Mathf.Clamp(s.y, -1f, 1f);   // stick back = weight back
            }
            return c;
        }
    }
    public static bool Run { get { return Scripted ? ScriptRun : Held(Key.LeftShift) || (Pad != null && Pad.leftStickButton.isPressed); } }
    public static bool JumpHeld { get { return Scripted ? ScriptJump : !MapUp && !Quiet && (Held(Key.Space) || (Pad != null && Pad.buttonSouth.isPressed)); } }
    public static bool Use { get { return Scripted ? TakeUse() : !MapUp && !Quiet && (Down(Key.E) || (Pad != null && Pad.buttonNorth.wasPressedThisFrame)); } }
    public static bool ResetBike { get { return Down(Key.R) || (Pad != null && Pad.selectButton.wasPressedThisFrame); } }
    public static bool Lamp { get { return Down(Key.F); } }
    public static bool Quality { get { return Down(Key.G); } }
    public static bool Map { get { return Down(Key.M); } }
    public static float Zoom { get { return (Held(Key.Q) ? 1 : 0) - (Held(Key.Z) ? 1 : 0); } }
    public static float Scroll { get { return Mouse.current != null ? Mathf.Clamp(Mouse.current.scroll.ReadValue().y, -1, 1) : 0f; } }
    public static bool Horn { get { return Down(Key.B); } }
    public static int StepY { get { return (Down(Key.UpArrow) || Down(Key.W) || (Pad != null && (Pad.dpad.up.wasPressedThisFrame || Pad.leftStick.up.wasPressedThisFrame)) ? -1 : 0) + (Down(Key.DownArrow) || Down(Key.S) || (Pad != null && (Pad.dpad.down.wasPressedThisFrame || Pad.leftStick.down.wasPressedThisFrame)) ? 1 : 0); } }
    public static int StepX { get { return (Down(Key.LeftArrow) || Down(Key.A) || (Pad != null && Pad.dpad.left.wasPressedThisFrame) ? -1 : 0) + (Down(Key.RightArrow) || Down(Key.D) || (Pad != null && Pad.dpad.right.wasPressedThisFrame) ? 1 : 0); } }
    public static bool Enter { get { return Down(Key.Enter) || Down(Key.NumpadEnter) || Down(Key.Space) || Down(Key.E) || (Pad != null && Pad.buttonSouth.wasPressedThisFrame); } }
    public static bool Back { get { return Down(Key.Escape) || Down(Key.Backspace) || (Pad != null && Pad.buttonEast.wasPressedThisFrame); } }
    public static Vector2 Pointer { get { return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero; } }
    public static bool Help { get { return Down(Key.H); } }
    public static bool Escape { get { return Down(Key.Escape) || (!Quiet && Pad != null && Pad.startButton.wasPressedThisFrame); } }
    public static bool Quit { get { return Down(Key.Q); } }
    public static bool Any { get { return (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) || Click || (Pad != null && (Pad.buttonSouth.wasPressedThisFrame || Pad.startButton.wasPressedThisFrame)); } }
    /// 1 to 9 when a number key was pressed, otherwise 0.
    public static int Number { get { for (int i = 0; i < 9; i++) if (Down(Key.Digit1 + i)) return i + 1; return 0; } }
    public static bool Click { get { return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame; } }
#else
    public static bool MapUp;
    public static Vector2 Move { get { return MapUp ? Vector2.zero : Stick; } }
    public static Vector2 Stick { get { return Scripted ? ScriptMove : new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")); } }
    public static Vector2 Look { get { return Scripted ? ScriptLook : Cursor.lockState == CursorLockMode.Locked ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2.2f : Vector2.zero; } }
    public static BikeControls Bike
    {
        get
        {
            if (MapUp) return new BikeControls();
            if (Scripted) return ScriptBike();
            BikeControls c = new BikeControls();
            float kx = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            bool gas = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow), stop = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            c.steer = kx != 0f ? kx : Expo(Mathf.Clamp(Input.GetAxisRaw("Horizontal"), -1f, 1f));   // a joystick on the old input manager
            c.steerKey = kx != 0f;
            c.throttle = gas ? 1f : 0f;
            c.throttleKey = gas;
            c.brake = stop ? 1f : 0f;
            c.brakeKey = stop;
            c.weight = (Input.GetKey(KeyCode.LeftShift) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftControl) ? 1f : 0f);
            return c;
        }
    }
    public static bool Run { get { return Scripted ? ScriptRun : Input.GetKey(KeyCode.LeftShift); } }
    public static bool JumpHeld { get { return Scripted ? ScriptJump : !MapUp && !Quiet && Input.GetKey(KeyCode.Space); } }
    public static bool Use { get { return Scripted ? TakeUse() : !MapUp && !Quiet && Input.GetKeyDown(KeyCode.E); } }
    public static bool ResetBike { get { return Input.GetKeyDown(KeyCode.R); } }
    public static bool Lamp { get { return Input.GetKeyDown(KeyCode.F); } }
    public static bool Quality { get { return Input.GetKeyDown(KeyCode.G); } }
    public static bool Map { get { return Input.GetKeyDown(KeyCode.M); } }
    public static float Zoom { get { return (Input.GetKey(KeyCode.Q) ? 1 : 0) - (Input.GetKey(KeyCode.Z) ? 1 : 0); } }
    public static float Scroll { get { return Mathf.Clamp(Input.mouseScrollDelta.y, -1, 1); } }
    public static bool Horn { get { return Input.GetKeyDown(KeyCode.B); } }
    public static int StepY { get { return (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0) + (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : 0); } }
    public static int StepX { get { return (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1 : 0) + (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1 : 0); } }
    public static bool Enter { get { return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E); } }
    public static bool Back { get { return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Backspace); } }
    public static Vector2 Pointer { get { return Input.mousePosition; } }
    public static bool Help { get { return Input.GetKeyDown(KeyCode.H); } }
    public static bool Escape { get { return !Quiet && Input.GetKeyDown(KeyCode.Escape); } }
    public static bool Quit { get { return Input.GetKeyDown(KeyCode.Q); } }
    public static bool Any { get { return Input.anyKeyDown; } }
    public static int Number { get { for (int i = 0; i < 9; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i + 1; return 0; } }
    public static bool Click { get { return Input.GetMouseButtonDown(0); } }
#endif
}
