using UnityEngine;

namespace SmartFactory.Twin
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        public float yaw;
        public float pitch = 55f;
        public float distance = 320f;
        public Vector3 pivot;
        public float minDistance = 4f;
        public float maxDistance = 900f;
        public float rotateSpeed = 0.25f;
        public float keyPanSpeed = 120f;

        private float targetYaw, targetPitch, targetDistance;
        private Vector3 targetPivot;
        private Vector2 lastMouse;
        private Vector3[] presetPivots = new Vector3[3];
        private float[] presetPitch = { 55f, 89.9f, 40f };
        private float[] presetDistance = { 320f, 420f, 110f };
        private float[] presetYaw = { 0f, 0f, -25f };

        public Transform Follow { get; set; }

        public void Configure(float width, float depth, Vector3 inspectionFocus)
        {
            var center = new Vector3(width / 2f, 0, -depth / 2f);
            presetPivots[0] = center;
            presetPivots[1] = center;
            presetPivots[2] = inspectionFocus;
            float span = Mathf.Max(width, depth);
            presetDistance[0] = span * 0.85f;
            presetDistance[1] = span * 1.1f;
            maxDistance = span * 2.5f;
            ApplyPreset(0, true);
        }

        public void ApplyPreset(int index, bool snap = false)
        {
            Follow = null;
            targetPivot = presetPivots[index];
            targetYaw = presetYaw[index];
            targetPitch = presetPitch[index];
            targetDistance = presetDistance[index];
            if (snap)
            {
                pivot = targetPivot;
                yaw = targetYaw;
                pitch = targetPitch;
                distance = targetDistance;
                Place();
            }
        }

        public void SetView(Vector3 newPivot, float newYaw, float newPitch, float newDistance, bool snap = true)
        {
            Follow = null;
            targetPivot = newPivot;
            targetYaw = newYaw;
            targetPitch = Mathf.Clamp(newPitch, 2f, 89.9f);
            targetDistance = Mathf.Clamp(newDistance, minDistance, maxDistance);
            if (!snap) return;
            pivot = targetPivot;
            yaw = targetYaw;
            pitch = targetPitch;
            distance = targetDistance;
            Place();
        }

        private void Awake()
        {
            targetYaw = yaw;
            targetPitch = pitch;
            targetDistance = distance;
            targetPivot = pivot;
            lastMouse = TwinInput.MousePosition;
        }

        private void LateUpdate()
        {
            HandleInput();

            if (Follow != null) targetPivot = Follow.position;

            float t = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
            yaw = Mathf.LerpAngle(yaw, targetYaw, t);
            pitch = Mathf.Lerp(pitch, targetPitch, t);
            distance = Mathf.Lerp(distance, targetDistance, t);
            pivot = Vector3.Lerp(pivot, targetPivot, t);
            Place();
        }

        private void HandleInput()
        {
            Vector2 mouse = TwinInput.MousePosition;
            Vector2 delta = mouse - lastMouse;
            lastMouse = mouse;
            bool overHud = TwinHud.IsPointerOverHud(mouse);

            if (!TwinInput.TypingInGui)
            {
                if (TwinInput.KeyDown(TwinKey.Alpha1)) ApplyPreset(0);
                if (TwinInput.KeyDown(TwinKey.Alpha2)) ApplyPreset(1);
                if (TwinInput.KeyDown(TwinKey.Alpha3)) ApplyPreset(2);
            }

            if (TwinInput.MouseHeld(1) && !overHud)
            {
                targetYaw += delta.x * rotateSpeed;
                targetPitch = Mathf.Clamp(targetPitch - delta.y * rotateSpeed, 10f, 89.9f);
            }

            Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Vector3 forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;

            if (TwinInput.MouseHeld(2) && !overHud)
            {
                float k = distance * 0.0015f;
                MovePivot(-(right * delta.x + forward * delta.y) * k);
            }

            Vector2 keys = Vector2.zero;
            bool typing = TwinInput.TypingInGui;
            if (!typing && (TwinInput.KeyHeld(TwinKey.W) || TwinInput.KeyHeld(TwinKey.Up))) keys.y += 1;
            if (!typing && (TwinInput.KeyHeld(TwinKey.S) || TwinInput.KeyHeld(TwinKey.Down))) keys.y -= 1;
            if (!typing && (TwinInput.KeyHeld(TwinKey.D) || TwinInput.KeyHeld(TwinKey.Right))) keys.x += 1;
            if (!typing && (TwinInput.KeyHeld(TwinKey.A) || TwinInput.KeyHeld(TwinKey.Left))) keys.x -= 1;
            if (keys != Vector2.zero)
            {
                float k = keyPanSpeed * (distance / 300f) * Time.unscaledDeltaTime;
                MovePivot((right * keys.x + forward * keys.y) * k);
            }
            if (!typing && TwinInput.KeyHeld(TwinKey.Q)) targetYaw -= 60f * Time.unscaledDeltaTime;
            if (!typing && TwinInput.KeyHeld(TwinKey.E)) targetYaw += 60f * Time.unscaledDeltaTime;

            float scroll = overHud ? 0f : TwinInput.Scroll;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetDistance = Mathf.Clamp(targetDistance * Mathf.Pow(0.88f, scroll), minDistance, maxDistance);
            }
        }

        private void MovePivot(Vector3 offset)
        {
            Follow = null;
            targetPivot += offset;
        }

        private void Place()
        {
            var rot = Quaternion.Euler(pitch, yaw, 0);
            transform.SetPositionAndRotation(pivot - rot * Vector3.forward * distance, rot);
        }
    }
}
