using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Gameplay
{
    public sealed class DivePausePanel : MonoBehaviour
    {
        public Button resume, mainMenu;
        public Text path, time, hull;
        public MenuLevelDisplay route;
        public void Refresh(DiveSession session)
        {
            path.text = $"{session.Progress * 100:0}%";
            time.text = $"{Mathf.FloorToInt(session.Elapsed / 60)}:{Mathf.FloorToInt(session.Elapsed % 60):00} / 8:00";
            hull.text = $"{session.Hull}%";
            route.SetValue(session.Progress);
        }
    }
}
