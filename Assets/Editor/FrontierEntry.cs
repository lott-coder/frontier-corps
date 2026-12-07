using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class FrontierEntry
{
    private const string Entry="Assets/Scenes/FrontierCommand.unity";
    static FrontierEntry(){if(!Application.isBatchMode)EditorApplication.delayCall+=Prepare;}
    private static void Prepare()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Entry);
        if(!scene)return;
        EditorSceneManager.playModeStartScene=scene;
        var active=SceneManager.GetActiveScene();
        if(!active.isDirty && SceneManager.sceneCount==1 && (string.IsNullOrEmpty(active.path) || !AssetDatabase.LoadAssetAtPath<SceneAsset>(active.path)))
            EditorSceneManager.OpenScene(Entry);
    }
}
