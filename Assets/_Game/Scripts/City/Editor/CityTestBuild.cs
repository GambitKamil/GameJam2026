using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace City.Building
{
    // A test build for the city chapter: the same Xcode project as "Build Xcode project for iPhone", but Play in
    // the main menu goes straight into the City (the route is just City for this build). The route in Main.unity
    // is put back right after the build, so the real game is unchanged.
    public static class CityTestBuild
    {
        private const string MainScene = "Assets/_Game/Scenes/Main.unity";

        [MenuItem("Game Jam/City/iOS test build (Play starts in the City)")]
        public static void BuildFromMenu() => Debug.Log(Build());

        public static string Build()
        {
            var scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            var game = Object.FindFirstObjectByType<GameManager>();
            var so = new SerializedObject(game);
            var route = so.FindProperty("levelSceneNames");
            var saved = new string[route.arraySize];
            for (int i = 0; i < saved.Length; i++) saved[i] = route.GetArrayElementAtIndex(i).stringValue;
            try
            {
                route.arraySize = 1;
                route.GetArrayElementAtIndex(0).stringValue = CityCheckpoints.SceneName;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(scene);
                return "City test build: " + IOSBuild.BuildDevice();
            }
            finally
            {
                scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
                game = Object.FindFirstObjectByType<GameManager>();
                so = new SerializedObject(game);
                route = so.FindProperty("levelSceneNames");
                route.arraySize = saved.Length;
                for (int i = 0; i < saved.Length; i++) route.GetArrayElementAtIndex(i).stringValue = saved[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(scene);
            }
        }
    }
}
