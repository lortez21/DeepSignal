using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.XR;

namespace DeepSignal.Gameplay
{
    public sealed class DiveInterface : MonoBehaviour
    {
        public Canvas hud,menu;
        public DiveSceneGateway sceneGateway;
        public Text hull,score,chapter,clock,progress,hint;
        public Image[] hullSegments;
        public Image routeFill;
        public Text title,subtitle,menuScore,timeValue,pathValue,killsValue,hullValue,footnote;
        public Text primaryLabel,secondaryLabel,emblem,countdown;
        public GameObject statistics,scoreGroup,menuContent,countdownGroup;
        public Button primary,secondary;
        public DivePausePanel pausePanel;
        public Button ActivePrimary => Session && Session.State==DiveState.Paused && pausePanel ? pausePanel.resume : primary;
        public Button ActiveSecondary => Session && Session.State==DiveState.Paused && pausePanel ? pausePanel.mainMenu : secondary;
        public DivePlate menuPlate;
        public LineRenderer pointerLine;
        public Transform pointerDot;
        public DiveSession Session { get; private set; }
        public bool IsMenuOpen => Session && (Session.State==DiveState.Preparing || Session.State==DiveState.Paused || Session.State==DiveState.Victory || Session.State==DiveState.Defeat);
        private Button hovered,pressed;
        private bool armed,wasHeld;
        private InputAction fire,tracked;
        private EventSystem pointerSystem;
        private PointerEventData pointerData;
        private MenuPointerVisual pointerVisual;
        private int shownHull=-1,shownScore=-1,shownSecond=-1,shownPercent=-1,shownCountdown=-1;
        private Text countdownCaption;
        private string initialCountdownCaption;
        private float shownProgress=-1;
        private string shownHardware;
        private static readonly Color Cyan=new(.35f,.94f,.93f),Orange=new(1,.38f,.17f),White=new(.88f,.98f,1);
        public void Initialize(DiveSession session)
        {
            countdownCaption=countdownGroup.transform.Find("Countdown label")?.GetComponent<Text>();
            if(countdownCaption)initialCountdownCaption=countdownCaption.text;
            pointerVisual=gameObject.AddComponent<MenuPointerVisual>();
            pointerVisual.Configure(session.leftPose,session.rightPose,session.controls,pointerLine,pointerDot);
            Session=session;fire=session.controls.FindAction("Bench/RightFire",true);tracked=session.controls.FindAction("Tracking/RightTracked",true);
            primary.onClick.AddListener(Primary);secondary.onClick.AddListener(ReturnToMenu);
            if(pausePanel){pausePanel.resume.onClick.AddListener(Primary);pausePanel.mainMenu.onClick.AddListener(ReturnToMenu);}
        }
        void ReturnToMenu(){if(sceneGateway)sceneGateway.LoadMenu();else Session.ReturnToPreparation();}
        void Primary(){if(Session.State==DiveState.Paused)Session.Resume();else Session.BeginAttempt();}
        public void StateChanged()
        {
            shownHardware=null;
            CancelPointer();bool open=IsMenuOpen;
            bool customPause=Session.State==DiveState.Paused && pausePanel;
            menuContent.SetActive(open && !customPause);
            if(pausePanel){pausePanel.gameObject.SetActive(customPause);if(customPause)pausePanel.Refresh(Session);}
            countdownGroup.SetActive(Session.State==DiveState.Countdown);
            if(countdownCaption)countdownCaption.text=Session.IsResuming?"RESUMING":initialCountdownCaption;
            hud.gameObject.SetActive(!open);
            if(open || Session.State==DiveState.Countdown)
            {
                var forward=Vector3.ProjectOnPlane(Session.playerCamera.transform.forward,Vector3.up).normalized;
                if(forward.sqrMagnitude<.01f)forward=Session.ship.forward;
                menu.transform.SetPositionAndRotation(Session.playerCamera.transform.position+forward*2.05f+Vector3.up*.10f,Quaternion.LookRotation(forward,Vector3.up));
            }
            bool result=Session.State==DiveState.Victory || Session.State==DiveState.Defeat;
            bool dead=Session.State==DiveState.Defeat;var accent=dead?Orange:Cyan;
            title.color=emblem.color=accent;menuPlate.edge=accent*.75f;menuPlate.SetVerticesDirty();
            emblem.text=dead?"!":Session.State==DiveState.Victory?"✓":Session.State==DiveState.Paused?"Ⅱ":"DS";
            title.text=dead?"СВЯЗЬ ПОТЕРЯНА":Session.State==DiveState.Victory?"БАЗА ДОСТИГНУТА":Session.State==DiveState.Paused?"ПАУЗА":"ГЛУБИННЫЙ СИГНАЛ";
            subtitle.text=dead?"Корпус разрушен":Session.State==DiveState.Victory?"Аппарат в безопасности":Session.State==DiveState.Paused?"Заплыв приостановлен":"Доберись до базы. Защити аппарат.";
            statistics.SetActive(result || Session.State==DiveState.Paused);scoreGroup.SetActive(result);
            secondary.gameObject.SetActive(Session.State!=DiveState.Preparing);
            primaryLabel.text=result?"ПОВТОРИТЬ":Session.State==DiveState.Paused?"ПРОДОЛЖИТЬ":"НАЧАТЬ ЗАПЛЫВ";
            secondaryLabel.text="В МЕНЮ";
            bool ready=Session.State==DiveState.Preparing;
            ((RectTransform)primary.transform).anchoredPosition=new Vector2(ready?0:-197,ready?-190:-252);
            footnote.rectTransform.anchoredPosition=new Vector2(0,ready?-20:-177);
            footnote.rectTransform.sizeDelta=new Vector2(780,ready?180:62);
            footnote.text=result?(Session.Result.won?$"Бонус за возвращение: +{Session.Result.bonus}":"Новая попытка — с начала маршрута"):
                Session.State==DiveState.Paused?"X — продолжить с отсчётом":"8 минут • Автопилот • Две пушки\nКурки — огонь   /   X — пауза";
            if(result)
            {
                var r=Session.Result;menuScore.text=r.score.ToString("0000");
                Stats(r.time,r.progress,r.kills,r.hull);
            }
            else Stats(Session.Elapsed,Session.Progress,Session.Kills,Session.Hull);
            Refresh();
        }
        static string TimeLabel(float t)=>$"{Mathf.FloorToInt(t/60)}:{Mathf.FloorToInt(t%60):00}";
        void Stats(float t,float p,int kills,int hp)
        {timeValue.text=TimeLabel(t);pathValue.text=$"{p*100:0}%";killsValue.text=kills.ToString();hullValue.text=$"{hp}%";}
        public void Refresh()
        {
            if(!Session)return;
            if(Session.State==DiveState.Preparing && DeepSignal.Hardware.DiveHardware.Current)
            {
                string status=DeepSignal.Hardware.DiveHardware.Current.ReadinessSummary;
                if(status!=shownHardware)
                {shownHardware=status;footnote.text="8 минут • Автопилот • Две пушки\nКурки — огонь   /   X — пауза\n\n"+status;}
            }
            if(shownHull!=Session.Hull)
            {
                shownHull=Session.Hull;hull.text=shownHull+"%";hull.color=shownHull>35?White:Orange;
                for(int i=0;i<hullSegments.Length;i++)hullSegments[i].color=i<Mathf.CeilToInt(shownHull/10f)?(shownHull>35?Cyan:Orange):new Color(.08f,.2f,.23f);
            }
            if(shownScore!=Session.Score){shownScore=Session.Score;score.text=shownScore.ToString("0000");}
            int second=Mathf.FloorToInt(Session.Elapsed);
            if(shownSecond!=second){shownSecond=second;clock.text=TimeLabel(second)+" / 8:00";chapter.text=second>=435?"ПОДХОД К БАЗЕ":DiveRoute.Chapter(second);}
            float p=Session.Progress;int percent=Mathf.RoundToInt(p*100);
            if(shownPercent!=percent){shownPercent=percent;progress.text=percent+"%";}
            // Preserve the smooth route strip; only discrete labels are cached.
            if(shownProgress!=p){shownProgress=p;routeFill.rectTransform.anchorMax=new Vector2(p,1);}
            hint.text=Session.State==DiveState.Playing?(Session.Elapsed<30?"КУРКИ — ОГОНЬ    •    X — ПАУЗА":"X — ПАУЗА"):"";
            int number=Mathf.CeilToInt(Session.Countdown);
            if(shownCountdown!=number){shownCountdown=number;countdown.text=number.ToString();}
        }
        void Update()
        {
            if(!Session || Session.ManualSimulation)return;
            if(!IsMenuOpen || !Session.HasFocus){CancelPointer();return;}
            bool xr=XRSettings.isDeviceActive;
            Ray ray=xr?new Ray(Session.rightPose.position,Session.rightPose.forward):Session.playerCamera.ScreenPointToRay(Mouse.current!=null?(Vector3)Mouse.current.position.ReadValue():new Vector3(Screen.width*.5f,Screen.height*.5f));
            bool held=xr?fire.ReadValue<float>()>.5f:Mouse.current!=null && Mouse.current.leftButton.isPressed;
            ProcessRay(ray,held,!xr || tracked.ReadValue<float>()>.5f,xr);
        }
        // One ray path for the controller, desktop mouse and Editor interaction checks.
        public void ProcessRay(Ray ray,bool held,bool valid,bool showRay=false)
        {
            if(!IsMenuOpen || !Session.HasFocus || !valid){CancelPointer();return;}
            Button target=null;Vector3 point=ray.GetPoint(2.2f);
            var plane=new Plane(menu.transform.forward,menu.transform.position);
            bool intersects=plane.Raycast(ray,out float distance) && distance>0 && distance<=5;
            if(intersects)
            {
                point=ray.GetPoint(distance);
                if(HitButton(ActivePrimary,point))target=ActivePrimary;
                else if(HitButton(ActiveSecondary,point))target=ActiveSecondary;
            }
            var data=PointerData();
            if(target!=hovered)
            {if(hovered)ExecuteEvents.Execute(hovered.gameObject,data,ExecuteEvents.pointerExitHandler);hovered=target;if(hovered)ExecuteEvents.Execute(hovered.gameObject,data,ExecuteEvents.pointerEnterHandler);}
            if(!held && !wasHeld)armed=true;
            if(held && !wasHeld && armed){pressed=target;if(pressed)ExecuteEvents.Execute(pressed.gameObject,data,ExecuteEvents.pointerDownHandler);}
            bool released=!held && wasHeld;
            wasHeld=held;
            if(released)
            {
                var clicked=pressed;pressed=null;
                if(clicked)ExecuteEvents.Execute(clicked.gameObject,data,ExecuteEvents.pointerUpHandler);
                if(armed && clicked && clicked==target){ExecuteEvents.Execute(clicked.gameObject,data,ExecuteEvents.pointerClickHandler);return;}
                armed=true;
            }
            if(pointerVisual)pointerVisual.Draw(ray,point,intersects,showRay);
        }
        public void CancelPointer()
        {
            var data=(pressed||hovered)&&EventSystem.current?PointerData():null;
            if(pressed && data!=null)ExecuteEvents.Execute(pressed.gameObject,data,ExecuteEvents.pointerUpHandler);
            if(hovered && data!=null)ExecuteEvents.Execute(hovered.gameObject,data,ExecuteEvents.pointerExitHandler);
            pressed=hovered=null;armed=wasHeld=false;
            if(pointerLine)pointerLine.enabled=false;if(pointerDot)pointerDot.gameObject.SetActive(false);
            if(pointerVisual)pointerVisual.SetVisible(false);
        }
        static bool HitButton(Button b,Vector3 point)=>b && b.gameObject.activeInHierarchy && b.interactable && ((RectTransform)b.transform).rect.Contains(b.transform.InverseTransformPoint(point));
        PointerEventData PointerData()
        {
            if(pointerData==null||pointerSystem!=EventSystem.current){pointerSystem=EventSystem.current;pointerData=new PointerEventData(pointerSystem);}
            pointerData.Reset();pointerData.button=PointerEventData.InputButton.Left;return pointerData;
        }
        void OnDisable(){CancelPointer();}
    }
}
