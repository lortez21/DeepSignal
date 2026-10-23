using System;
using System.IO;
using DeepSignal.Gameplay;
using DeepSignal.Review;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DeepSignal.Editor
{
    [InitializeOnLoad]
    public static class Stage11WhiteReview
    {
        const string Folder="Assets/DeepSignal/Review/UI_v06";
        const string Captures="../../Captures/Stage11_White_v06";
        static readonly Color Ivory=new(.91f,.94f,.96f),Accent=new(.82f,.87f,.90f),Muted=new(.59f,.65f,.69f),Dark=new(.035f,.055f,.07f);
        static Stage11WhiteReview(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            const string request="Library/DeepSignal.WhiteReview.request";
            if(!File.Exists(request)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            File.Delete(request);
            if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty){Debug.LogWarning("Save the active scene before portrait review.");return;}
            string old=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            try{Build();File.WriteAllText("Logs/Stage11_WhiteReview.json","{\"success\":true,\"source\":\"original portrait menu\",\"productionScenesModified\":false}");}
            catch(Exception e){Debug.LogException(e);File.WriteAllText("Logs/Stage11_WhiteReview.json",JsonUtility.ToJson(new Error{error=e.ToString()}));}
            finally{EditorSceneManager.OpenScene(string.IsNullOrEmpty(old)?MainMenuSetup.MenuPath:old);}
        }
        [Serializable]class Error{public bool success;public string error;}
        public static void Build()
        {
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Captures);
            EditorSceneManager.OpenScene(MainMenuSetup.MenuPath);
            var menu=Object.FindFirstObjectByType<MainMenuPanel>();
            foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if((b.GetType().Namespace??"").StartsWith("DeepSignal")&&!(b is Graphic))b.enabled=false;
            menu.home.SetActive(true);menu.settings.SetActive(false);
            var camera=Camera.main;camera.fieldOfView=52;camera.aspect=16f/9f;
            var cd=camera.GetUniversalAdditionalCameraData();cd.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;cd.antialiasingQuality=AntialiasingQuality.High;
            var ocean=Object.FindFirstObjectByType<OceanPreview>();
            if(ocean){var pos=ocean.vessel.position;var rot=ocean.vessel.rotation;ocean.SetTime(8);ocean.vessel.SetPositionAndRotation(pos,rot);}
            // Original Canvas transform, dimensions, eight corners and vertical button placement stay intact.
            var canvas=menu.GetComponent<Canvas>();canvas.gameObject.name="ART REVIEW v06 - original portrait menu";canvas.gameObject.tag="EditorOnly";
            foreach(var source in menu.GetComponentsInChildren<DivePlate>(true))
            {
                var obj=source.gameObject;var m=source.material;float corner=source.corner,border=source.border;bool hit=source.raycastTarget;
                Object.DestroyImmediate(source);
                if(!obj.GetComponent<CanvasRenderer>())obj.AddComponent<CanvasRenderer>();
                var plate=obj.AddComponent<PortraitReviewGraphic>();plate.material=m;plate.corner=corner;plate.border=Mathf.Max(2,border);plate.raycastTarget=hit;
                var button=obj.GetComponent<Button>();
                if(button){button.targetGraphic=plate;var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1.12f,1.12f,1.12f);colors.pressedColor=new Color(.76f,.78f,.80f);colors.selectedColor=Color.white;button.colors=colors;plate.top=new Color(.17f,.175f,.18f);plate.bottom=new Color(.09f,.095f,.10f);plate.edge=new Color(.38f,.42f,.45f);}
            }
            foreach(var text in menu.GetComponentsInChildren<Text>(true))text.color=Ivory;
            SetText(menu,"Station ID",Muted,17);
            SetText(menu,"Title",Ivory,57);
            SetText(menu,"Russian title",Accent,24);
            SetText(menu,"Footer",Muted,16);
            SetText(menu.home,"Mission detail",Muted,21);
            SetText(menu.home,"Pointer hint",Muted,19);
            var frame=menu.transform.Find("Panel frame").GetComponent<PortraitReviewGraphic>();frame.edge=new Color(.39f,.43f,.46f);
            var start=menu.start.GetComponent<PortraitReviewGraphic>();start.top=new Color(.81f,.87f,.91f);start.bottom=new Color(.49f,.58f,.64f);start.edge=new Color(.94f,.97f,1f);start.border=2.5f;
            var label=menu.start.GetComponentInChildren<Text>();label.color=Dark;label.fontStyle=FontStyle.Bold;
            menu.options.GetComponentInChildren<Text>().fontSize=26;menu.exit.GetComponentInChildren<Text>().color=Muted;
            SetBar(menu,"Top signal",Accent,4);SetBar(menu,"Top rest",new Color(.31f,.37f,.41f),2);SetBar(menu,"Divider",new Color(.31f,.37f,.41f),2);
            // Subtle bracket accents, each an independent editable Image.
            var mat=frame.material;
            Bar(canvas.transform,"Lower white marker",206,-374,110,3,Accent,mat);
            Bar(canvas.transform,"Left frame accent",-324,236,3,112,Accent,mat);
            WhiteMenuArtwork.Decorate(menu);
            foreach(var g in menu.GetComponentsInChildren<Graphic>(true)){g.SetAllDirty();if(g.isActiveAndEnabled)g.Rebuild(CanvasUpdate.PreRender);}
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),Folder+"/Review_MainMenu.unity");
            Capture(camera,"MainMenu_Overview",1920,1080);
            // A second real camera render for a close view of the same Canvas, without image compositing.
            camera.transform.position=new Vector3(canvas.transform.position.x,canvas.transform.position.y,camera.transform.position.z);
            camera.fieldOfView=43;camera.aspect=1200f/1360f;
            Capture(camera,"MainMenu_Detail",1200,1360);
            Stage11WhiteScreens.BuildOtherScreens(Folder,Captures);AssetDatabase.SaveAssets();Debug.Log("STAGE11_WHITE_REVIEW_OK");
        }
        static void SetText(Component root,string name,Color color,int size)=>SetText(root.gameObject,name,color,size);
        static void SetText(GameObject root,string name,Color color,int size){var t=root.transform.Find(name).GetComponent<Text>();t.color=color;t.fontSize=size;}
        static void SetBar(Component root,string name,Color color,float height){var i=root.transform.Find(name).GetComponent<Image>();i.color=color;var d=i.rectTransform.sizeDelta;d.y=height;i.rectTransform.sizeDelta=d;}
        static void Bar(Transform parent,string name,float x,float y,float w,float h,Color color,Material mat){var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));var r=go.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);var image=go.GetComponent<Image>();image.material=mat;image.color=color;image.raycastTarget=false;}
        static void Capture(Camera camera,string name,int w,int h)
        {
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();var tex=new Texture2D(w,h,TextureFormat.RGB24,false);var old=RenderTexture.active;
            try{Canvas.ForceUpdateCanvases();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();File.WriteAllBytes(Captures+"/"+name+".png",tex.EncodeToPNG());}
            finally{RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);}
        }
    }
}
