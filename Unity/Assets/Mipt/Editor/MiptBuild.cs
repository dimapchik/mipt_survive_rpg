using System;
using System.IO;
using MiptRpg;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class MiptBuild
{
    public const string ScenePath="Assets/Mipt/Scenes/WeeklyCampus.unity";
    [MenuItem("MIPT/Create or open weekly campus")]
    public static void SetupScene()
    {
        if(EditorApplication.isPlaying)throw new InvalidOperationException("Exit Play Mode first.");
        if(File.Exists(ScenePath))EditorSceneManager.OpenScene(ScenePath);
        else
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var camera=new GameObject("Main Camera");camera.tag="MainCamera";camera.AddComponent<Camera>();
            var light=new GameObject("Main Light").AddComponent<Light>();light.type=LightType.Directional;
            new GameObject("MIPT Weekly Game").AddComponent<MiptGame>();
            Directory.CreateDirectory("Assets/Mipt/Scenes");EditorSceneManager.SaveScene(scene,ScenePath);
        }
        foreach(var listener in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None))UnityEngine.Object.DestroyImmediate(listener);
        Directory.CreateDirectory("Assets/Mipt/Materials");
        const string materialPath="Assets/Mipt/Materials/Greybox.mat";
        var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(material==null)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new Exception("URP Lit shader is missing.");
            material=new Material(shader);material.color=Color.white;AssetDatabase.CreateAsset(material,materialPath);
        }
        var game=UnityEngine.Object.FindAnyObjectByType<MiptGame>();game.GreyboxMaterial=material;EditorUtility.SetDirty(game);
        GraphicsSettings.defaultRenderPipeline=AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        QualitySettings.renderPipeline=GraphicsSettings.defaultRenderPipeline;
        PlayerSettings.productName="MIPT Survive RPG";PlayerSettings.companyName="dimapchik";PlayerSettings.bundleVersion=Content.Version;
        PlayerSettings.defaultScreenWidth=1440;PlayerSettings.defaultScreenHeight=900;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;PlayerSettings.resizableWindow=true;PlayerSettings.runInBackground=false;
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),ScenePath);
        AssetDatabase.SaveAssets();
    }
    [MenuItem("MIPT/Run model checks")]
    public static void CheckModel()
    {
        string report=SelfTests.Run();Debug.Log(report);
        if(SelfTests.LastFailed>0)throw new Exception("MIPT model checks failed.");
    }
    [MenuItem("MIPT/Export submission checks")]
    public static void ExportChecks()
    {
        string root=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));
        string report=SelfTests.Run();
        File.WriteAllText(Path.Combine(root,"docs/native-model-checks.json"),report,new System.Text.UTF8Encoding(false));
        if(SelfTests.LastFailed>0)throw new Exception("MIPT model checks failed.");
        File.WriteAllText(Path.Combine(root,"docs/demo/before-math.json"),SaveData.Encode(DemoScenario.Create()),new System.Text.UTF8Encoding(false));
        Debug.Log(report);
    }
    [MenuItem("MIPT/Build Windows prototype")]
    public static void BuildWindows()
    {
        SetupScene();CheckModel();
        string output=Environment.GetEnvironmentVariable("MIPT_BUILD_DIR");
        if(string.IsNullOrEmpty(output))output=Path.GetFullPath(Path.Combine(Application.dataPath,"../../builds/windows"));
        Directory.CreateDirectory(output);
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions {scenes=new[]{ScenePath},locationPathName=Path.Combine(output,"MIPTSurviveRPG.exe"),target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Windows build failed: "+report.summary.result);
        Debug.Log("MIPT Windows build: "+output);
    }
}

public sealed class MiptBuildVersion : IPreprocessBuildWithReport
{
    public int callbackOrder {get {return 0;}}
    public void OnPreprocessBuild(BuildReport report) {PlayerSettings.bundleVersion=Content.Version;}
}
