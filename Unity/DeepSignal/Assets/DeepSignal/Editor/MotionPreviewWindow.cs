using DeepSignal.Motion;
using UnityEditor;
using UnityEngine;

namespace DeepSignal.Editor
{
    public sealed class MotionPreviewWindow : EditorWindow
    {
        [MenuItem("Deep Signal/Motion preview (no hardware)")]
        public static void Open(){GetWindow<MotionPreviewWindow>("Motion preview").Show();}
        void OnInspectorUpdate(){Repaint();}
        void OnGUI()
        {
            EditorGUILayout.LabelField("ПРОСМОТР ДВИЖЕНИЯ / БЕЗ КРЕСЛА",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Только память Unity. Нет UDP, COM и физических команд. Оси и пределы ниже — для просмотра, не настройки установки.",MessageType.Info);
            var p=Object.FindFirstObjectByType<DiveMotionPreview>();
            if(!EditorApplication.isPlaying || !p){EditorGUILayout.LabelField("Откройте сцену этапов 8–9 и запустите Play.");return;}
            EditorGUILayout.LabelField("Состояние",p.State.ToString());
            EditorGUILayout.LabelField(p.Reason,EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Событие",p.Cue);
            EditorGUILayout.LabelField("Pitch / Roll",$"{p.Current.Pitch:F2}° / {p.Current.Roll:F2}°");
            EditorGUILayout.LabelField("Игровые пределы",$"Pitch ±{MotionCueLimits.Pitch}°, Roll ±{MotionCueLimits.Roll}°; до {MotionCueLimits.DegreesPerSecond}°/с");
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUI.DisabledScope(p.EnabledByOperator || p.State==PreviewState.Fault))if(GUILayout.Button("Включить просмотр"))p.EnablePreview();
                using(new EditorGUI.DisabledScope(!p.EnabledByOperator))if(GUILayout.Button("Выключить"))p.DisablePreview();
            }
            if(p.State==PreviewState.Fault && GUILayout.Button("Сбросить ошибку (без включения)"))p.AcknowledgeFault();
            if(GUILayout.Button("Проверить потерю локального приёмника"))p.SimulateSinkLoss();
            if(GUILayout.Button("Сохранить запись CSV")){string path=EditorUtility.SaveFilePanel("Запись просмотра","","MotionPreview.csv","csv");if(!string.IsNullOrEmpty(path))p.ExportCsv(path);}
            EditorGUILayout.LabelField("Последние 20 секунд: голубой — Pitch, янтарный — Roll");
            Rect r=GUILayoutUtility.GetRect(100,170,GUILayout.ExpandWidth(true));EditorGUI.DrawRect(r,new Color(.025f,.07f,.09f));
            Handles.BeginGUI();Handles.color=new Color(.3f,.4f,.4f);Handles.DrawLine(new Vector3(r.x,r.center.y),new Vector3(r.xMax,r.center.y));
            var rows=p.Samples;int first=Mathf.Max(0,rows.Count-200);
            for(int i=first+1;i<rows.Count;i++)
            {
                float x0=r.x+(i-first-1)/199f*r.width,x1=r.x+(i-first)/199f*r.width;
                float scale=r.height/(2*(Mathf.Max(MotionCueLimits.Pitch,MotionCueLimits.Roll)+1));
                Handles.color=Color.cyan;Handles.DrawLine(new Vector3(x0,r.center.y-rows[i-1].limited.Pitch*scale),new Vector3(x1,r.center.y-rows[i].limited.Pitch*scale));
                Handles.color=new Color(1,.65f,.25f);Handles.DrawLine(new Vector3(x0,r.center.y-rows[i-1].limited.Roll*scale),new Vector3(x1,r.center.y-rows[i].limited.Roll*scale));
            }
            Handles.EndGUI();EditorGUILayout.LabelField($"Образцов: {rows.Count}; отклонено: {p.RejectedSamples}");
            EditorGUILayout.HelpBox("Включайте после Start. При повторе и завершении просмотр выключается. Пауза удерживает образец только здесь. Поведение настоящего кресла будет определено по его инструкции.",MessageType.None);
        }
    }
}
