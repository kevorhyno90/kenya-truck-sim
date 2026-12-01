using System.Collections.Generic;
using KenyaStreetSim.RealWorld;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KenyaStreetSim.Editor
{
    /// <summary>
    /// Builds and opens the separate Real-Kenya ETS2-scale world scene (KenyaRealWorld.unity),
    /// leaving the legacy baked KenyaTownStreets.unity untouched until full parity is reached.
    /// </summary>
    public static class KenyaRealWorldSceneBuilder
    {
        public const string ScenePath = "Assets/KenyaStreetSim/Scenes/KenyaRealWorld.unity";

        [MenuItem("Kenya Street Sim/Real World (ETS2)/Build & Open Real Kenya Map Scene (P1)")]
        public static string BuildRealKenyaMapScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "KenyaRealWorld";

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.055f, 0.085f, 0.125f, 1f);

            var mapGo = new GameObject("KenyaNationalMapController");
            mapGo.AddComponent<KenyaNationalMapUI>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureSceneInBuildSettings(ScenePath);
            Debug.Log($"[KenyaRealWorld] Built P1 National Map Scene at {ScenePath}. Press Play to explore the real Kenya road network.");
            return ScenePath;
        }

        private static void EnsureSceneInBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].path == path)
                {
                    list[i].enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
