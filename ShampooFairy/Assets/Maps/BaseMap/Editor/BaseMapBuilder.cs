using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShampooFairy.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShampooFairy.EditorTools
{
    // Creates ordinary serialized scene objects; no map-generation code runs in the player.
    public static class BaseMapBuilder
    {
        public const string ScenePath = "Assets/Scenes/BaseMap.unity";
        private const string MaterialFolder = "Assets/Maps/BaseMap/Materials";
        private const float WallHeight = 2.4f;
        private const float WallThickness = 0.35f;
        private static readonly Vector3 FairyPosition = new Vector3(-15f, 0f, 5f);
        private static readonly Vector3 VirusPosition = new Vector3(15f, 0f, 5f);

        [MenuItem("Tools/Shampoo Fairy/Base Map/Create or Rebuild")]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Base Map",
                    "Replace BaseMap.unity with the original blockout? Manual scene edits will be replaced.",
                    "Rebuild", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CreateScene();
            ValidateScene();
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(60f, 0f, 0f), 28f);
        }

        // Run in a disposable project while the user's original Unity Editor remains open.
        public static void BuildAndValidateBatch()
        {
            CreateScene();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ValidateScene();
            CapturePreviews();
            Debug.Log("BASE_MAP_BUILD_OK: saved scene, reloaded references, validated routes and rendered previews.");
        }

        public static void ValidateSavedBatch()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ValidateScene();
            CapturePreviews();
        }

        private static void CreateScene()
        {
            Directory.CreateDirectory(MaterialFolder);
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var bathroom = Material("Floor_Bathroom", "B8D7DA");
            var living = Material("Floor_LivingRoom", "D8CBB5");
            var bedroom = Material("Floor_Bedroom", "CABFD8");
            var kitchen = Material("Floor_Kitchen", "D9C4A4");
            var wall = Material("Walls", "E6E5DD");
            var divider = Material("Central_Divider", "687780");
            var porcelain = Material("Bathroom_Furniture", "E0ECE7");
            var sofa = Material("Sofa", "6B8990");
            var wood = Material("Wood_Furniture", "927760");
            var bed = Material("Bed", "9088AA");
            var fairy = Material("Fairy_Marker", "28AFA5");
            var virus = Material("Virus_Marker", "D77362");
            var threshold = Material("Door_Threshold", "BDAD8A");

            var root = Group("BaseMap_Blockout");
            var floors = Group("Floors", root);
            Cube("Bathroom", floors, new Vector3(-15f, -0.25f, 0f), new Vector3(10f, 0.5f, 24f), bathroom);
            Cube("LivingRoom", floors, new Vector3(0f, -0.25f, 6f), new Vector3(20f, 0.5f, 12f), living);
            Cube("Bedroom", floors, new Vector3(15f, -0.25f, 0f), new Vector3(10f, 0.5f, 24f), bedroom);
            Cube("Kitchen_Bypass", floors, new Vector3(0f, -0.25f, -8f), new Vector3(20f, 0.5f, 8f), kitchen);

            var walls = Group("Walls", root);
            Cube("North", walls, new Vector3(0f, WallHeight / 2f, 12f), new Vector3(40.35f, WallHeight, WallThickness), wall);
            Cube("South", walls, new Vector3(0f, WallHeight / 2f, -12f), new Vector3(40.35f, WallHeight, WallThickness), wall);
            Cube("West", walls, new Vector3(-20f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 24f), wall);
            Cube("East", walls, new Vector3(20f, WallHeight / 2f, 0f), new Vector3(WallThickness, WallHeight, 24f), wall);
            // Each side has two 3-unit door openings: z=5 (central) and z=-8 (bypass).
            foreach (var x in new[] { -10f, 10f })
            {
                var side = Group(x < 0f ? "Bathroom_Partition" : "Bedroom_Partition", walls);
                Partition(side, x, -12f, -9.5f, wall);
                Partition(side, x, -6.5f, 3.5f, wall);
                Partition(side, x, 6.5f, 12f, wall);
            }
            Cube("Central_Divider_NoAccess", walls, new Vector3(0f, WallHeight / 2f, -2f), new Vector3(20f, WallHeight, 4f), divider);

            var furniture = Group("Furniture", root);
            var bathFurniture = Group("Bathroom", furniture);
            Cube("Bathtub_Block", bathFurniture, new Vector3(-17f, 0.55f, 9.4f), new Vector3(4.5f, 1.1f, 2.5f), porcelain);
            Cube("Sink_Block", bathFurniture, new Vector3(-18.5f, 0.65f, -1f), new Vector3(1.8f, 1.3f, 2.4f), porcelain);
            Cube("Laundry_Block", bathFurniture, new Vector3(-18f, 0.8f, -8.5f), new Vector3(2.4f, 1.6f, 2f), porcelain);

            var lounge = Group("LivingRoom", furniture);
            Cube("Sofa_Seat", lounge, new Vector3(0f, 0.45f, 6f), new Vector3(4.8f, 0.9f, 1.8f), sofa);
            Cube("Sofa_Back", lounge, new Vector3(0f, 1f, 6.8f), new Vector3(4.8f, 2f, 0.35f), sofa);
            Cube("Sofa_LeftArm", lounge, new Vector3(-2.25f, 0.7f, 6f), new Vector3(0.35f, 1.4f, 1.8f), sofa);
            Cube("Sofa_RightArm", lounge, new Vector3(2.25f, 0.7f, 6f), new Vector3(0.35f, 1.4f, 1.8f), sofa);
            Cube("CoffeeTable_Block", lounge, new Vector3(0f, 0.4f, 3f), new Vector3(2.8f, 0.8f, 1.2f), wood);
            Cube("Bookcase_Block", lounge, new Vector3(6.8f, 1.1f, 10.6f), new Vector3(3.2f, 2.2f, 1f), wood);

            var sleep = Group("Bedroom", furniture);
            Cube("Wardrobe_Block", sleep, new Vector3(17f, 1.2f, 9.8f), new Vector3(4.2f, 2.4f, 1.8f), wood);
            Cube("Bed_Block", sleep, new Vector3(17.5f, 0.5f, -1.5f), new Vector3(3.8f, 1f, 4f), bed);
            Cube("Bed_Headboard", sleep, new Vector3(17.5f, 0.85f, 0.4f), new Vector3(3.8f, 1.7f, 0.3f), wood);

            var cook = Group("Kitchen", furniture);
            Cube("Counter_Block", cook, new Vector3(0f, 0.6f, -10.9f), new Vector3(11f, 1.2f, 1.3f), wood);
            Cube("Island_Block", cook, new Vector3(1f, 0.55f, -5.7f), new Vector3(4f, 1.1f, 1.2f), wood);

            var markers = Group("Markers_NoCollision", root);
            foreach (var x in new[] { -10f, 10f })
                foreach (var z in new[] { 5f, -8f })
                    Cube($"Door_{x}_{z}", markers, new Vector3(x, 0.015f, z), new Vector3(0.5f, 0.03f, 3f), threshold, false);

            var spawns = Group("TeamSpawns", root);
            Spawn("Spawn_Fairy", spawns, FairyPosition, 90f, fairy);
            Spawn("Spawn_Virus", spawns, VirusPosition, -90f, virus);

            var labels = Group("Labels_NoCollision", root);
            Label("Bathroom_Label", "BATHROOM", labels, new Vector3(-15f, 0.04f, -9.5f));
            Label("LivingRoom_Label", "LIVING ROOM", labels, new Vector3(0f, 0.04f, 10.4f));
            Label("Bedroom_Label", "BEDROOM", labels, new Vector3(15f, 0.04f, -9.5f));
            Label("Kitchen_Label", "KITCHEN / BYPASS", labels, new Vector3(0f, 0.04f, -9.2f));
            Label("Fairy_Label", "FAIRY SPAWN", labels, FairyPosition + new Vector3(0f, 0.04f, -2.1f));
            Label("Virus_Label", "VIRUS SPAWN", labels, VirusPosition + new Vector3(0f, 0.04f, -2.1f));

            var camera = new GameObject("Map_OverviewCamera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0f, 36f, -28f);
            camera.transform.LookAt(Vector3.zero);
            camera.orthographic = true;
            camera.orthographicSize = 16.5f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Hex("303D48");
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var sun = new GameObject("Map_DirectionalLight", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.color = Hex("FFF4DF");
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.49f, 0.55f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            BaseMapPlaytestBuilder.AddToScene(scene);
            AssetDatabase.SaveAssets();
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Failed to save BaseMap scene.");
        }

        private static Transform Group(string name, Transform parent = null)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(parent, false);
            return transform;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collision = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collision)
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Partition(Transform parent, float x, float from, float to, Material material)
        {
            Cube($"Wall_{from}_{to}", parent, new Vector3(x, WallHeight / 2f, (from + to) / 2f),
                new Vector3(WallThickness, WallHeight, to - from), material);
        }

        private static void Spawn(string name, Transform parent, Vector3 position, float yaw, Material material)
        {
            var anchor = Group(name, parent);
            anchor.position = position;
            anchor.rotation = Quaternion.Euler(0f, yaw, 0f);
            var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "VisualOnly_Pad";
            marker.transform.SetParent(anchor, false);
            marker.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            marker.transform.localScale = new Vector3(2f, 0.04f, 2f);
            marker.GetComponent<Renderer>().sharedMaterial = material;
            UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
            // Local +Z is the intended character facing direction; the anchor is at floor height.
            var facing = Cube("VisualOnly_Facing", anchor, Vector3.zero, new Vector3(0.25f, 0.04f, 1f), material, false);
            facing.transform.localPosition = new Vector3(0f, 0.03f, 1.3f);
            facing.transform.localRotation = Quaternion.identity;
        }

        private static void Label(string name, string content, Transform parent, Vector3 position)
        {
            var go = new GameObject(name, typeof(TextMesh));
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var text = go.GetComponent<TextMesh>();
            text.text = content;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = 0.09f;
            text.color = Hex("2A3D47");
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<Renderer>().sharedMaterial = text.font.material;
        }

        private static Material Material(string name, string hex)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                Require(shader != null, "URP Lit shader is unavailable.");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", Hex(hex));
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out var color);
            return color;
        }

        [MenuItem("Tools/Shampoo Fairy/Base Map/Validate Open Scene")]
        public static void ValidateScene()
        {
            var scene = SceneManager.GetActiveScene();
            Require(scene.path == ScenePath, "Open BaseMap.unity before validating.");
            var objects = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
            var root = objects.Single(t => t.name == "BaseMap_Blockout");
            foreach (var obj in objects)
            {
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(obj.gameObject) == 0, $"Missing script: {obj.name}");
                var mesh = obj.GetComponent<MeshFilter>();
                if (mesh != null) Require(mesh.sharedMesh != null, $"Missing mesh: {obj.name}");
                var renderer = obj.GetComponent<Renderer>();
                if (renderer != null)
                    Require(renderer.sharedMaterials.All(m => m != null && m.shader != null && m.shader.isSupported), $"Missing/unsupported material: {obj.name}");
            }
            foreach (var group in new[] { "Floors", "Walls", "Furniture" })
                foreach (var renderer in root.Find(group).GetComponentsInChildren<MeshRenderer>())
                    Require(renderer.GetComponent<BoxCollider>() != null, $"Missing solid collider: {renderer.name}");
            Require(root.Find("Floors").childCount == 4, "Expected four floor regions.");
            Require(root.Find("TeamSpawns").childCount == 2, "Expected two team spawn anchors.");
            // Validate static map geometry independently of temporary player occupancy.
            var players = objects.Select(t => t.GetComponent<CharacterController>())
                .Where(c => c != null && c.enabled && c.GetComponentInParent<BaseMapPlaytest>() != null).ToArray();
            foreach (var player in players) player.enabled = false;
            try
            {
            Physics.SyncTransforms();
            foreach (Transform anchor in root.Find("TeamSpawns"))
            {
                Require(Mathf.Abs(anchor.position.y) < 0.001f, "Spawn anchor must be at floor height.");
                Require(anchor.GetComponentsInChildren<Collider>().Length == 0, "Spawn visuals must not block characters.");
                Require(IsWalkable(anchor.position), $"Spawn obstructed or unsupported: {anchor.name}");
            }
            foreach (var x in new[] { -10f, 10f })
                foreach (var z in new[] { 5f, -8f })
                    foreach (var offset in new[] { -0.55f, 0.55f })
                        Require(IsWalkable(new Vector3(x, 0f, z + offset)), $"Door does not fit two characters: {x}, {z}");

            Require(HasRoute(p => p.z >= 0.5f), "Central route is blocked.");
            Require(HasRoute(p => Mathf.Abs(p.x) > 10.5f || p.z < -4.5f), "Bypass route is blocked.");
            }
            finally
            {
                foreach (var player in players) player.enabled = true;
                Physics.SyncTransforms();
            }
            var report = $"BASE_MAP_VALIDATION_OK: {objects.Length} objects; 4 floors; 2 clear spawns; 4 two-lane doors; central and bypass routes traversable with radius 0.45 / height 1.8.\n";
            Debug.Log(report);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/BaseMap-validation.txt", report);
        }

        private static bool IsWalkable(Vector3 position)
        {
            const float radius = 0.45f;
            if (!Physics.Raycast(position + Vector3.up * 0.25f, Vector3.down, out var ground, 0.5f,
                    ~0, QueryTriggerInteraction.Ignore) || ground.collider.transform.parent.name != "Floors")
                return false;
            return !Physics.CheckCapsule(position + Vector3.up * (radius + 0.03f),
                position + Vector3.up * (1.8f - radius), radius, ~0, QueryTriggerInteraction.Ignore);
        }

        private static bool HasRoute(Func<Vector3, bool> allowed)
        {
            var start = new Vector2Int(Mathf.RoundToInt(FairyPosition.x * 2f), Mathf.RoundToInt(FairyPosition.z * 2f));
            var goal = new Vector2Int(Mathf.RoundToInt(VirusPosition.x * 2f), Mathf.RoundToInt(VirusPosition.z * 2f));
            var visited = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            var directions = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (cell == goal) return true;
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (Mathf.Abs(next.x) >= 40 || Mathf.Abs(next.y) >= 24 || !visited.Add(next)) continue;
                    var point = new Vector3(next.x * 0.5f, 0f, next.y * 0.5f);
                    if (allowed(point) && IsWalkable(point)) queue.Enqueue(next);
                }
            }
            return false;
        }

        private static void CapturePreviews()
        {
            Directory.CreateDirectory("Logs");
            var camera = Camera.main;
            Require(camera != null, "Overview camera is missing.");
            Capture(camera, "Logs/BaseMap-overview.png");
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 45f, 0f), Quaternion.Euler(90f, 0f, 0f));
            Capture(camera, "Logs/BaseMap-topdown.png");
            camera.transform.SetPositionAndRotation(position, rotation);
        }

        private static void Capture(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            var previousAspect = camera.aspect;
            try
            {
                target.Create();
                camera.aspect = 1.6f;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                // The first SRP frame initializes per-material GPU data in a fresh batch Editor.
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, 1600f, 1000f), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.aspect = previousAspect;
                RenderTexture.active = previous;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Base Map: " + message);
        }
    }
}
