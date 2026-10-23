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
        private static readonly Color Cyan=new(.35f,.94f,.93f),Orange=new(1,.38f,.17f),White=new(.88f,.98f,1);
        public void Initialize(DiveSession session)
        {
            Session=session;fire=session.controls.FindAction("Bench/RightFire",true);tracked=session.controls.FindAction("Tracking/RightTracked",true);
            primary.onClick.AddListener(Primary);secondary.onClick.AddListener(ReturnToMenu);
            if(pausePanel){pausePanel.resume.onClick.AddListener(Primary);pausePanel.mainMenu.onClick.AddListener(ReturnToMenu);}
        }
        void ReturnToMenu(){if(sceneGateway)sceneGateway.LoadMenu();else Session.ReturnToPreparation();}
        void Primary(){if(Session.State==DiveState.Paused)Session.Resume();else Session.BeginAttempt();}
        public void StateChanged()
        {
            CancelPointer();bool open=IsMenuOpen;
            bool customPause=Session.State==DiveState.Paused && pausePanel;
            menuContent.SetActive(open && !customPause);
            if(pausePanel){pausePanel.gameObject.SetActive(customPause);if(customPause)pausePanel.Refresh(Session);}
            countdownGroup.SetActive(Session.State==DiveState.Countdown);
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
            hull.text=Session.Hull+"%";hull.color=Session.Hull>35?White:Orange;
            for(int i=0;i<hullSegments.Length;i++)hullSegments[i].color=i<Mathf.CeilToInt(Session.Hull/10f)?(Session.Hull>35?Cyan:Orange):new Color(.08f,.2f,.23f);
            score.text=Session.Score.ToString("0000");chapter.text=Session.Elapsed>=435?"ПОДХОД К БАЗЕ":DiveRoute.Chapter(Session.Elapsed);
            clock.text=TimeLabel(Session.Elapsed)+" / 8:00";progress.text=$"{Session.Progress*100:0}%";
            routeFill.rectTransform.anchorMax=new Vector2(Session.Progress,1);
            hint.text=Session.State==DiveState.Playing?(Session.Elapsed<45?"КУРКИ — ОГОНЬ    •    X — ПАУЗА":"X — ПАУЗА"):"";
            countdown.text=Mathf.CeilToInt(Session.Countdown).ToString();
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
            bool intersects=plane.Raycast(ray,out float distance) && distance<=5;
            if(intersects)
            {
                point=ray.GetPoint(distance);
                foreach(var b in new[]{ActivePrimary,ActiveSecondary})if(b.gameObject.activeInHierarchy && b.interactable && ((RectTransform)b.transform).rect.Contains(b.transform.InverseTransformPoint(point))){target=b;break;}
            }
            var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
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
            pointerLine.enabled=showRay;pointerDot.gameObject.SetActive(showRay && intersects);
            if(showRay){pointerLine.SetPosition(0,ray.origin);pointerLine.SetPosition(1,point);pointerDot.position=point-ray.direction*.005f;}
        }
        public void CancelPointer()
        {
            var data=EventSystem.current?new PointerEventData(EventSystem.current):null;
            if(pressed && data!=null)ExecuteEvents.Execute(pressed.gameObject,data,ExecuteEvents.pointerUpHandler);
            if(hovered && data!=null)ExecuteEvents.Execute(hovered.gameObject,data,ExecuteEvents.pointerExitHandler);
            pressed=hovered=null;armed=wasHeld=false;
            if(pointerLine)pointerLine.enabled=false;if(pointerDot)pointerDot.gameObject.SetActive(false);
        }
        void OnDisable(){CancelPointer();}
    }
}
