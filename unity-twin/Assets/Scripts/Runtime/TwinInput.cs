using UnityEngine;
#if !ENABLE_LEGACY_INPUT_MANAGER && TWIN_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SmartFactory.Twin
{
    public enum TwinKey
    {
        W, A, S, D, Q, E, Up, Down, Left, Right, Alpha1, Alpha2, Alpha3, F, H, Escape, Space,
    }

    /// <summary>구 Input Manager 와 Input System 패키지 중 프로젝트에서 켜진 쪽을 쓴다.</summary>
    public static class TwinInput
    {
        /// <summary>HUD 입력란에 포커스가 있으면 단축키를 무시한다.</summary>
        public static bool TypingInGui => GUIUtility.keyboardControl != 0;

#if ENABLE_LEGACY_INPUT_MANAGER
        public static Vector2 MousePosition => Input.mousePosition;
        public static bool MouseHeld(int button) => Input.GetMouseButton(button);
        public static bool MouseDown(int button) => Input.GetMouseButtonDown(button);
        /// <summary>휠 한 칸 ≈ 1</summary>
        public static float Scroll => Input.mouseScrollDelta.y;
        public static bool KeyHeld(TwinKey key) => Input.GetKey(ToKeyCode(key));
        public static bool KeyDown(TwinKey key) => Input.GetKeyDown(ToKeyCode(key));

        private static KeyCode ToKeyCode(TwinKey key)
        {
            switch (key)
            {
                case TwinKey.W: return KeyCode.W;
                case TwinKey.A: return KeyCode.A;
                case TwinKey.S: return KeyCode.S;
                case TwinKey.D: return KeyCode.D;
                case TwinKey.Q: return KeyCode.Q;
                case TwinKey.E: return KeyCode.E;
                case TwinKey.Up: return KeyCode.UpArrow;
                case TwinKey.Down: return KeyCode.DownArrow;
                case TwinKey.Left: return KeyCode.LeftArrow;
                case TwinKey.Right: return KeyCode.RightArrow;
                case TwinKey.Alpha1: return KeyCode.Alpha1;
                case TwinKey.Alpha2: return KeyCode.Alpha2;
                case TwinKey.Alpha3: return KeyCode.Alpha3;
                case TwinKey.F: return KeyCode.F;
                case TwinKey.H: return KeyCode.H;
                case TwinKey.Escape: return KeyCode.Escape;
                default: return KeyCode.Space;
            }
        }
#elif TWIN_INPUT_SYSTEM
        public static Vector2 MousePosition => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public static bool MouseHeld(int button) => Button(button)?.isPressed ?? false;
        public static bool MouseDown(int button) => Button(button)?.wasPressedThisFrame ?? false;
        public static float Scroll => Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
        public static bool KeyHeld(TwinKey key) => Keyboard.current != null && Keyboard.current[ToKey(key)].isPressed;
        public static bool KeyDown(TwinKey key) => Keyboard.current != null && Keyboard.current[ToKey(key)].wasPressedThisFrame;

        private static UnityEngine.InputSystem.Controls.ButtonControl Button(int button)
        {
            var m = Mouse.current;
            if (m == null) return null;
            return button == 0 ? m.leftButton : button == 1 ? m.rightButton : m.middleButton;
        }

        private static Key ToKey(TwinKey key)
        {
            switch (key)
            {
                case TwinKey.W: return Key.W;
                case TwinKey.A: return Key.A;
                case TwinKey.S: return Key.S;
                case TwinKey.D: return Key.D;
                case TwinKey.Q: return Key.Q;
                case TwinKey.E: return Key.E;
                case TwinKey.Up: return Key.UpArrow;
                case TwinKey.Down: return Key.DownArrow;
                case TwinKey.Left: return Key.LeftArrow;
                case TwinKey.Right: return Key.RightArrow;
                case TwinKey.Alpha1: return Key.Digit1;
                case TwinKey.Alpha2: return Key.Digit2;
                case TwinKey.Alpha3: return Key.Digit3;
                case TwinKey.F: return Key.F;
                case TwinKey.H: return Key.H;
                case TwinKey.Escape: return Key.Escape;
                default: return Key.Space;
            }
        }
#else
        public static Vector2 MousePosition => Vector2.zero;
        public static bool MouseHeld(int button) => false;
        public static bool MouseDown(int button) => false;
        public static float Scroll => 0f;
        public static bool KeyHeld(TwinKey key) => false;
        public static bool KeyDown(TwinKey key) => false;
#endif
    }
}
