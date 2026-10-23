using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Gameplay
{
    // Each block is an editable Image; values come from the existing game state.
    public sealed class MenuLevelDisplay : MonoBehaviour
    {
        public Image[] segments;
        public Color active = new(.82f, .87f, .90f), inactive = new(.13f, .19f, .23f);
        public void SetValue(float value)
        {
            int count = Mathf.RoundToInt(Mathf.Clamp01(value) * segments.Length);
            for (int i = 0; i < segments.Length; i++) segments[i].color = i < count ? active : inactive;
        }
    }
}
