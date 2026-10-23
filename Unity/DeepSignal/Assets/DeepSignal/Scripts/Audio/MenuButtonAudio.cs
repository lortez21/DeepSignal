using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace DeepSignal.Audio
{
    [RequireComponent(typeof(Button))]
    public sealed class MenuButtonAudio : MonoBehaviour,IPointerEnterHandler
    {
        public bool back;
        void Awake(){GetComponent<Button>().onClick.AddListener(Clicked);}
        void OnDestroy(){GetComponent<Button>().onClick.RemoveListener(Clicked);}
        public void OnPointerEnter(PointerEventData data){if(GetComponent<Button>().IsInteractable())DiveAudioDirector.Current?.Hover();}
        void Clicked()=>DiveAudioDirector.Current?.Click(back);
    }
}
