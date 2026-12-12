using System;
using System.IO;
using System.Linq;
using ShampooFairy.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShampooFairy.EditorTools
{
    public static class BaseMapPlaytestBuilder
    {
        [MenuItem("Tools/Shampoo Fairy/Base Map/Add Playtest Characters")]
        public static void AddFromMenu()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != BaseMapBuilder.ScenePath)
                throw new InvalidOperationException("Open BaseMap.unity first.");
            AddToScene(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static void UpgradeSavedBatch()
        {
            var scene = EditorSceneManager.OpenScene(BaseMapBuilder.ScenePath, OpenSceneMode.Single);
            AddToScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the playtest scene.");
            BaseMapBuilder.ValidateSavedBatch();
            Debug.Log("BASE_MAP_PLAYTEST_UPGRADE_OK");
        }

        public static void AddToScene(Scene scene)
        {
            // Idempotent: keep an existing playtest setup and any manual scene edits.
            if (scene.GetRootGameObjects().Any(go => go.GetComponent<BaseMapPlaytest>() != null)) return;
            var map = scene.GetRootGameObjects().Single(go => go.name == "BaseMap_Blockout").transform;
            var camera = scene.GetRootGameObjects().Select(go => go.GetComponent<Camera>()).Single(c => c != null);
            var root = new GameObject("Map_Playtest");
            SceneManager.MoveGameObjectToScene(root, scene);
            var playtest = root.AddComponent<BaseMapPlaytest>();
            var actors = new CharacterController[2];
            var anchors = new[] { map.Find("TeamSpawns/Spawn_Fairy"), map.Find("TeamSpawns/Spawn_Virus") };
            var markers = new GameObject[2];
            var colors = new[] { "Fairy_Marker", "Virus_Marker" };
            var white = AssetDatabase.LoadAssetAtPath<Material>("Assets/Maps/BaseMap/Materials/Walls.mat");
            for (var i = 0; i < actors.Length; i++)
            {
                var actor = new GameObject(i == 0 ? "Temporary_Fairy" : "Temporary_Virus");
                actor.transform.SetParent(root.transform, false);
                actor.transform.SetPositionAndRotation(anchors[i].position, anchors[i].rotation);
                var controller = actor.AddComponent<CharacterController>();
                controller.radius = 0.45f;
                controller.height = 1.8f;
                controller.center = Vector3.up * 0.9f;
                controller.skinWidth = 0.04f;
                controller.stepOffset = 0.2f;
                controller.slopeLimit = 45f;
                controller.minMoveDistance = 0f;
                actors[i] = controller;

                var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Maps/BaseMap/Materials/{colors[i]}.mat");
                Visual("Capsule_Visual", PrimitiveType.Capsule, actor.transform, new Vector3(0f, 0.9f, 0f), Vector3.one * 0.9f, material);
                Visual("Facing_Visual", PrimitiveType.Cube, actor.transform, new Vector3(0f, 1.1f, 0.48f), new Vector3(0.22f, 0.2f, 0.28f), white);
                var marker = new GameObject("Selected_Indicator");
                marker.transform.SetParent(actor.transform, false);
                Visual("Ground_Disc", PrimitiveType.Cylinder, marker.transform, new Vector3(0f, 0.025f, 0f), new Vector3(1.2f, 0.015f, 1.2f), white);
                Visual("Overhead_Dot", PrimitiveType.Sphere, marker.transform, new Vector3(0f, 2.6f, 0f), Vector3.one * 0.3f, white);
                markers[i] = marker;
            }
            playtest.Configure(actors, anchors, markers, camera);
            EditorUtility.SetDirty(playtest);
        }

        private static void Visual(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 size, Material material)
        {
            if (material == null) throw new InvalidOperationException("Missing playtest material.");
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }
    }
}
