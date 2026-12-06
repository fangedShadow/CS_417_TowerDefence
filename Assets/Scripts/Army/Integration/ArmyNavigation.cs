using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;

namespace TowerDefence.Army
{
    // Army adapter mirrors Navy's desktop movement; Navy's implementation is untouched.
    public sealed class ArmyDesktopNavigation : MonoBehaviour
    {
        public Camera View;
        public CharacterController Body;
        private float fallSpeed, pitch;
        private TrackedPoseDriver pose;
        private GravityProvider gravity;
        private bool Desktop => Application.platform != RuntimePlatform.Android && !XRSettings.isDeviceActive;
        private void Start()
        {
            if (View == null || Body == null) { enabled = false; return; }
            pose = View.GetComponent<TrackedPoseDriver>(); gravity = GetComponentInChildren<GravityProvider>();
            if (Desktop)
            {
                if (pose != null) pose.enabled = false;
                var origin = GetComponent<XROrigin>();
                origin.CameraYOffset = 1.7f; origin.CameraFloorOffsetObject.transform.localPosition = Vector3.up * 1.7f;
                View.transform.localPosition = Vector3.zero;
            }
        }
        private void Update()
        {
            if (pose != null && Application.platform != RuntimePlatform.Android) pose.enabled = !Desktop;
            if (!Desktop || Keyboard.current == null) return;
            var keys = Keyboard.current;
            var move = new Vector2((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
            var forward = Vector3.ProjectOnPlane(View.transform.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(View.transform.right, Vector3.up).normalized;
            if (gravity != null && gravity.isActiveAndEnabled) fallSpeed = 0;
            else if (Body.isGrounded) fallSpeed = -1; else fallSpeed += Physics.gravity.y * Time.deltaTime;
            Body.Move(((forward * move.y + right * move.x).normalized * 5 + Vector3.up * fallSpeed) * Time.deltaTime);
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                var delta = Mouse.current.delta.ReadValue(); transform.Rotate(0, delta.x * .15f, 0);
                pitch = Mathf.Clamp(pitch - delta.y * .15f, -65, 70); View.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
        }
    }
    [DefaultExecutionOrder(-10)]
    public sealed class ArmyJumpGate : MonoBehaviour, IXRInputButtonReader
    {
        public InputActionReference JumpAction;
        public System.Func<bool> Blocked;
        private bool suppressed;
        private void Update()
        {
            bool held = JumpAction != null && JumpAction.action.IsPressed();
            if (Blocked != null && Blocked() && held) suppressed = true;
            if (!held) suppressed = false;
        }
        public bool ReadIsPerformed() => !suppressed && (Blocked == null || !Blocked()) && JumpAction != null && JumpAction.action.IsPressed();
        public bool ReadWasPerformedThisFrame() => ReadIsPerformed() && JumpAction.action.WasPressedThisFrame();
        public bool ReadWasCompletedThisFrame() => JumpAction != null && JumpAction.action.WasReleasedThisFrame();
        public float ReadValue() => ReadIsPerformed() ? 1 : 0;
        public bool TryReadValue(out float value) { value = ReadValue(); return JumpAction != null; }
    }
}
