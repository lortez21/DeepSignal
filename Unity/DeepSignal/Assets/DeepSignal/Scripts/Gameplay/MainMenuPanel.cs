using UnityEngine;
using UnityEngine.UI;
namespace DeepSignal.Gameplay
{
    public sealed class MainMenuPanel : MonoBehaviour
    {
        public GameObject home,settings;public Button start,options,exit,back,musicDown,musicUp,effectsDown,effectsUp;
        public Text musicValue,effectsValue;public MenuRayInput pointer;public DiveSceneGateway gateway;
        public MenuLevelDisplay musicLevel,effectsLevel;
        public static float Music=>PlayerPrefs.GetFloat("DeepSignal.Music",.65f);
        public static float Effects=>PlayerPrefs.GetFloat("DeepSignal.Effects",.8f);
        void Start()
        {
            start.onClick.AddListener(()=>gateway.LoadDive());options.onClick.AddListener(()=>ShowSettings(true));back.onClick.AddListener(()=>ShowSettings(false));
            exit.onClick.AddListener(()=>{
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            });
            musicDown.onClick.AddListener(()=>Change("DeepSignal.Music",Music,-.1f));musicUp.onClick.AddListener(()=>Change("DeepSignal.Music",Music,.1f));
            effectsDown.onClick.AddListener(()=>Change("DeepSignal.Effects",Effects,-.1f));effectsUp.onClick.AddListener(()=>Change("DeepSignal.Effects",Effects,.1f));ShowSettings(false);
        }
        void Change(string key,float value,float delta){PlayerPrefs.SetFloat(key,Mathf.Clamp01(Mathf.Round((value+delta)*100)/100));PlayerPrefs.Save();Refresh();}
        public void ShowSettings(bool value){pointer.Cancel();home.SetActive(!value);settings.SetActive(value);Refresh();}
        public void Refresh(){musicValue.text=$"{Music*100:0}%";effectsValue.text=$"{Effects*100:0}%";musicLevel?.SetValue(Music);effectsLevel?.SetValue(Effects);}
    }
}
