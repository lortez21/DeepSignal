using System.Collections;
using DeepSignal.Audio;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace DeepSignal.Gameplay
{
    public sealed class DiveSceneGateway : MonoBehaviour
    {
        public const string MenuScene="MainMenu",DiveScene="Dive";
        public Camera view;public DiveSession session;public MenuRayInput pointer;
        public bool Busy {get;private set;}

        public float FadeAlpha=>shade?shade.color.a:0;
        static bool entering,diveRequested;Image shade;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void ResetStatics(){entering=diveRequested=false;}
        void Awake()
        {
            if(session && session.ui)session.ui.sceneGateway=this;
            var go=new GameObject("Transition fade",typeof(RectTransform),typeof(Canvas));go.transform.SetParent(view.transform,false);
            go.transform.localPosition=new Vector3(0,0,.15f);go.transform.localScale=Vector3.one*.001f;
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.sortingOrder=30000;
            var r=new GameObject("Black fade",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));r.transform.SetParent(go.transform,false);
            shade=r.GetComponent<Image>();shade.rectTransform.sizeDelta=Vector2.one*4000;shade.material=Resources.Load<Material>("MenuFade");shade.raycastTarget=false;
            SetFade(entering?1:0);
        }
        IEnumerator Start()
        {
            bool begin=diveRequested&&session;bool fade=entering;entering=diveRequested=false;
            if(fade){Busy=true;if(session)while(!session.Initialized)yield return null;yield return Fade(1,0,.55f);Busy=false;}
            if(begin){while(!session.HasFocus)yield return null;session.BeginAttempt();}
        }
        public void LoadDive(){if(!Busy)StartCoroutine(Load(DiveScene,true));}
        public void LoadMenu(){if(!Busy)StartCoroutine(Load(MenuScene,false));}
        IEnumerator Load(string scene,bool begin)
        {
            if(!Application.CanStreamedLevelBeLoaded(scene)){Debug.LogError("Scene is missing from Build Settings: "+scene);yield break;}
            Busy=true;DiveAudioDirector.Current?.BeginTransition();if(pointer){pointer.Cancel();pointer.enabled=false;}
            if(session){if(session.State==DiveState.Playing||session.State==DiveState.Countdown)session.TogglePause();session.ui.CancelPointer();session.ui.enabled=false;}
            yield return Fade(0,1,.4f);entering=true;diveRequested=begin;
            yield return SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single);
        }
        IEnumerator Fade(float from,float to,float duration)
        {for(float t=0;t<duration;t+=Time.unscaledDeltaTime){SetFade(Mathf.Lerp(from,to,t/duration));yield return null;}SetFade(to);}
        void SetFade(float a){shade.color=new Color(0,0,0,a);shade.enabled=a>.001f;}
    }
}
