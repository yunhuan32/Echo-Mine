using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PvpBuilder {
    // Source data for Tools/generate_duel_layout.py; keep previews aligned with the actual match.
    [Serializable] sealed class DuelLayout {
        public float width,height;
        public int range;
        public Vector4[] walls,grass;
        public Vector2[] upper,lower,crystals;
        public Fort[] towers;
        public PvpMine[] mines;
    }
    [MenuItem("Echo Mine/Export duel layout")]
    public static void ExportDuel(){
        var r=new PvpRun(2,null,null,null,true);
        Vector4 BoundsOf(Rect b)=>new Vector4(b.x,b.y,b.width,b.height);
        Vector2[] Lane(int lane){
            var points=new Vector2[9];
            for(int i=0;i<points.Length;i++)points[i]=r.LanePoint(lane,i);
            return points;
        }
        var layout=new DuelLayout{
            width=r.WorldW,height=r.WorldH,range=Fort.TowerRange,
            walls=Array.ConvertAll(r.mapWalls,BoundsOf),grass=Array.ConvertAll(r.mapGrass,BoundsOf),
            upper=Lane(0),lower=Lane(1),crystals=r.Crystals,mines=r.mines,
            towers=Array.FindAll(r.forts,f=>f.kind==0)
        };
        File.WriteAllText("Library/duel-layout.json",JsonUtility.ToJson(layout));
    }

    [MenuItem("Echo Mine/Build Windows LAN Game")]
    public static void Build(){
        const string scenePath="Assets/PvpArena.unity";
        if(!File.Exists(scenePath)){
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var go=new GameObject("PvpGame",typeof(Camera),typeof(PvpGame));
            var cam=go.GetComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.025f,.04f,.055f);cam.cullingMask=0;cam.orthographic=true;
            EditorSceneManager.SaveScene(scene,scenePath);
        }
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(scenePath,true)};
        PlayerSettings.companyName="Echo Mine";PlayerSettings.productName="Echo Mine";
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=true;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
        string release=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","Echo Mine"));
        Directory.CreateDirectory(release);
        BuildReport report=BuildPipeline.BuildPlayer(new[]{scenePath},Path.Combine(release,"Echo Mine.exe"),BuildTarget.StandaloneWindows64,BuildOptions.CompressWithLz4HC);
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.result);
        ExportDuel();
        Debug.Log("ECHO MINE PVP BUILD OK");
    }
}
