using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace DeepSignal.Prototype
{
    // Presentation controls for stage 04. No ship steering, firing or motion output.
    public sealed class ArtStagePreview : MonoBehaviour
    {
        public InputActionAsset controls;
        public Transform view;
        private float yaw, pitch;
        private void OnEnable() { controls?.Enable(); }
        private void OnDisable() { controls?.Disable(); }
        private void Update()
        {
            if (XRSettings.isDeviceActive || !view) return;
            if (Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                yaw = Mathf.Clamp(yaw + delta.x * .075f, -100, 100);
                pitch = Mathf.Clamp(pitch - delta.y * .075f, -55, 55);
                view.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                yaw = pitch = 0; view.localRotation = Quaternion.identity;
            }
        }
    }
}
