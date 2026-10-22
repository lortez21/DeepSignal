using DeepSignal.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeepSignal.Prototype
{
    public sealed class FoundationBench : MonoBehaviour
    {
        public Transform previewChair;
        public TextMesh statusLabel;
        public InputActionAsset controls;
        public bool IsPaused { get; private set; }
        public bool IsPreviewRunning => output != null && output.IsRunning;
        public long PreviewFrameCount => output?.Latest.Count ?? 0;
        private FutuRiftMemoryOutput output;
        private readonly PreviewLimiter limiter = new PreviewLimiter();
        private InputAction previewAction;
        private InputAction pauseAction;
        private float routeTime;
        private float lastPacketAt;
        private float nextLabelAt;
        private long lastCount;
        private string status = "PREVIEW OFF";
        private bool previewRequested;
        private bool pauseRequested;

        private void Awake()
        {
            output = new FutuRiftMemoryOutput();
            previewAction = controls.FindAction("Bench/Preview", true);
            pauseAction = controls.FindAction("Bench/Pause", true);
        }
        private void OnEnable()
        {
            previewAction.performed += RequestPreview;
            pauseAction.performed += RequestPause;
            controls.Enable();
        }
        private void OnDisable()
        {
            StopPreview("PREVIEW OFF");
            previewAction.performed -= RequestPreview;
            pauseAction.performed -= RequestPause;
            controls.Disable();
            previewRequested = pauseRequested = false;
        }
        private void RequestPreview(InputAction.CallbackContext context) { previewRequested = true; }
        private void RequestPause(InputAction.CallbackContext context) { pauseRequested = true; }
        private void OnDestroy() { output?.End(); }
        private void OnApplicationQuit() { output?.End(); }
        private void OnApplicationPause(bool paused) { if (paused) Pause(); }
        private void OnApplicationFocus(bool focused) { if (!focused) Pause(); }

        private void Update()
        {
            if (pauseRequested)
            {
                pauseRequested = false;
                if (IsPaused) { IsPaused = false; status = "PREVIEW OFF"; }
                else Pause();
            }
            if (previewRequested && !IsPaused)
            {
                if (IsPreviewRunning) StopPreview("PREVIEW OFF");
                else StartPreview();
            }
            previewRequested = false;
            if (IsPreviewRunning)
            {
                routeTime += Time.unscaledDeltaTime;
                var desired = new MotionCommand(3f * Mathf.Sin(routeTime * 0.5f),
                    2f * Mathf.Sin(routeTime * 0.7f));
                if (!limiter.TryStep(desired, Time.unscaledDeltaTime, out MotionCommand limited))
                    StopPreview("INVALID INPUT / STOPPED");
                else output.Submit(limited);

                PreviewPacket packet = output.Latest;
                if (packet.Error != null) StopPreview("FRAME ERROR / STOPPED");
                if (packet.Count != lastCount)
                {
                    lastCount = packet.Count;
                    lastPacketAt = Time.realtimeSinceStartup;
                    previewChair.localRotation = Quaternion.Euler(packet.Command.Pitch, 0f, packet.Command.Roll);
                }
                if (Time.realtimeSinceStartup - lastPacketAt > 1f)
                    StopPreview("NO LOCAL FRAMES / STOPPED");
            }
            if (Time.unscaledTime >= nextLabelAt)
            {
                nextLabelAt = Time.unscaledTime + 0.1f;
                PreviewPacket packet = output.Latest;
                statusLabel.text = $"{(IsPaused ? "PAUSED" : status)}\n" +
                    $"PITCH {packet.Command.Pitch:+0.0;-0.0;0.0}   ROLL {packet.Command.Roll:+0.0;-0.0;0.0}\n" +
                    $"LOCAL FRAMES {packet.Count}\nNO UDP / NO SERIAL";
            }
        }
        public void StartPreview()
        {
            if (IsPaused || !isActiveAndEnabled) return;
            output.Submit(limiter.Current);
            output.Begin();
            lastCount = output.Latest.Count;
            lastPacketAt = Time.realtimeSinceStartup;
            status = "LOCAL PREVIEW RUNNING";
        }
        public void StopPreview(string reason)
        {
            output?.End();
            status = reason;
        }
        public void Pause()
        {
            previewRequested = pauseRequested = false;
            IsPaused = true;
            StopPreview("PAUSED");
        }
    }
}
