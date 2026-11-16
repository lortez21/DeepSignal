using UnityEngine;
using UnityEngine.UI;

namespace DeepSignal.Gameplay
{
    public sealed class DivePausePanel : MonoBehaviour
    {
        public Button resume, mainMenu;
        public Text path, time, hull;
        public MenuLevelDisplay route;
        private DiveSession observedSession;
        private Text caption;
        private string normalCaption, shownNotice;
        private int normalFontSize, normalMinSize, normalMaxSize;
        private bool normalBestFit;

        public void Refresh(DiveSession session)
        {
            observedSession = session;
            path.text = $"{session.Progress * 100:0}%";
            time.text = $"{Mathf.FloorToInt(session.Elapsed / 60)}:{Mathf.FloorToInt(session.Elapsed % 60):00} / 8:00";
            hull.text = $"{session.Hull}%";
            route.SetValue(session.Progress);
            RefreshNotice();
        }

        private void LateUpdate()
        {
            // A second hardware failure can update the reason while this panel is open.
            if (observedSession) RefreshNotice();
        }

        private void RefreshNotice()
        {
            if (!caption)
            {
                caption = transform.Find("Russian title")?.GetComponent<Text>();
                if (!caption) return;
                normalCaption = caption.text;
                normalFontSize = caption.fontSize;
                normalBestFit = caption.resizeTextForBestFit;
                normalMinSize = caption.resizeTextMinSize;
                normalMaxSize = caption.resizeTextMaxSize;
            }

            string notice = observedSession ? observedSession.PauseNotice ?? "" : "";
            if (notice == shownNotice) return;
            shownNotice = notice;
            bool hasNotice = !string.IsNullOrEmpty(notice);
            caption.text = hasNotice ? notice : normalCaption;
            // The existing subtitle has a 1112 x 72 rect at half scale. Two wrapped
            // lines fit at 28-32 points without moving the approved menu elements.
            caption.resizeTextMinSize = hasNotice ? 28 : normalMinSize;
            caption.resizeTextMaxSize = hasNotice ? 32 : normalMaxSize;
            caption.resizeTextForBestFit = hasNotice || normalBestFit;
            caption.fontSize = hasNotice ? 32 : normalFontSize;
        }
    }
}
