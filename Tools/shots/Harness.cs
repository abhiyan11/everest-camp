using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Test only: map build, pictures and game build from the command line.
public static class Harness
{
    public static void Import() { AssetDatabase.Refresh(); }
    public static void Light() { NamcheSetup.BuildLight(); }
    public static void Full() { NamcheSetup.BuildFull(); }
    public static void Game() { EditorApplication.Exit(NamcheSetup.BuildGame(Path.Combine(Path.GetDirectoryName(Application.dataPath), "EverestCamp_Windows")) ? 0 : 3); }
    public static void Shots() { EditorSceneManager.OpenScene("Assets/Namche/Namche.unity"); EditorApplication.EnterPlaymode(); }
}
