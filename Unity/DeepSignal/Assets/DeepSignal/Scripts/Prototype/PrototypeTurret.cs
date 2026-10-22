using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSignal.Prototype
{
    public sealed class PrototypeTurret : MonoBehaviour
    {
        public FoundationBench bench;
        public Transform aimSource;
        public Transform muzzle;
        public InputActionAsset controls;
        public string hand = "Left";
        public LineRenderer tracer;
        private InputAction fire;
        private InputAction tracked;
        private float nextShot;
        private float hideTracerAt;
        private Quaternion restRotation;

        private void Awake()
        {
            fire = controls.FindAction($"Bench/{hand}Fire", true);
            tracked = controls.FindAction($"Tracking/{hand}Tracked", true);
            restRotation = transform.localRotation;
        }
        private void Update()
        {
            if (bench.IsPaused) { tracer.enabled = false; return; }
            bool hasController = tracked.ReadValue<float>() > 0.5f;
            if (hasController)
            {
                Vector3 local = transform.parent.InverseTransformDirection(aimSource.forward);
                float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -50f, 50f);
                float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude)
                    * Mathf.Rad2Deg, -35f, 35f);
                transform.localRotation = restRotation * Quaternion.Euler(pitch, yaw, 0);
            }
            bool desktopShot = Mouse.current != null &&
                (hand == "Left" ? Mouse.current.leftButton.isPressed : Mouse.current.rightButton.isPressed);
            if (((hasController && fire.ReadValue<float>() > 0.5f) || desktopShot)
                && Time.unscaledTime >= nextShot)
            {
                nextShot = Time.unscaledTime + 0.25f;
                Vector3 end = muzzle.position + muzzle.forward * 30f;
                if (Physics.Raycast(muzzle.position, muzzle.forward, out RaycastHit hit, 30f))
                {
                    end = hit.point;
                    hit.collider.GetComponent<PrototypeTarget>()?.Hit();
                }
                tracer.SetPosition(0, muzzle.position);
                tracer.SetPosition(1, end);
                tracer.enabled = true;
                hideTracerAt = Time.unscaledTime + 0.06f;
            }
            if (Time.unscaledTime > hideTracerAt) tracer.enabled = false;
        }
    }
}
