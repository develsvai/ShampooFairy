using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShampooFairy.Mvp.Editor
{
    public static class MvpAssetInspection
    {
        public static void InspectBatch()
        {
            var report = "";
            foreach (var name in new[] { "bathtub", "bedDouble", "kitchenCabinet", "loungeSofa", "table", "bookcaseClosedWide" })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ThirdParty/KenneyFurniture/Models/{name}.fbx");
                var obj = Object.Instantiate(model);
                var renderers = obj.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                report += $"{name}: {bounds}; materials: {string.Join(",", renderers.SelectMany(r => r.sharedMaterials).Select(m => m.name).Distinct())}\n";
                Object.DestroyImmediate(obj);
            }
            var scene = EditorSceneManager.OpenScene("Assets/ThirdParty/InnersceneLivingRoom/Scenes/LivingRoom.unity");
            foreach (var root in scene.GetRootGameObjects())
            {
                var rr = root.GetComponentsInChildren<Renderer>();
                if (rr.Length == 0) continue;
                var b = rr[0].bounds;
                foreach (var r in rr) b.Encapsulate(r.bounds);
                report += $"Original {root.name}: {b}; renderers={rr.Length}\n";
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/MVP-assets.txt", report);
            Debug.Log(report);
        }
    }
}
