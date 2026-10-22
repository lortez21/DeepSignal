using UnityEngine;

namespace DeepSignal.Prototype
{
    public sealed class PrototypeTarget : MonoBehaviour
    {
        public TextMesh counter;
        private int hits;
        private Renderer surface;
        private MaterialPropertyBlock properties;
        private float flashUntil;
        private void Awake() { surface = GetComponent<Renderer>(); properties = new MaterialPropertyBlock(); }
        public void Hit() { hits++; flashUntil = Time.unscaledTime + 0.12f; }
        private void Update()
        {
            properties.SetColor("_BaseColor", Time.unscaledTime < flashUntil ? Color.white : new Color(0.1f, 0.65f, 0.7f));
            surface.SetPropertyBlock(properties);
            counter.text = $"HITS {hits}";
        }
    }
}
