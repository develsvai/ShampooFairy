using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ShampooFairy.Characters.Editor
{
    /// <summary>Creates ordinary, serialized Unity assets. Existing prefabs/scenes are never overwritten.</summary>
    public static class CharacterAssets25D
    {
        public const string Root = "Assets/ShampooFairy/Characters";
        public const string DemoPath = Root + "/Scenes/Character25D_Demo.unity";

        [MenuItem("Shampoo Fairy/Characters/Create Missing Demo Assets")]
        public static void Build()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (string folder in new[] { "Materials", "Meshes", "Prefabs", "Scenes" })
                Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            var spriteMaterial = Material("CharacterSprite", "Universal Render Pipeline/2D/Sprite-Unlit-Default", Color.white);
            var shadowMaterial = Material("ContactShadow", "Universal Render Pipeline/Unlit", new Color(0.32f, 0.49f, 0.48f));
            Mesh shadowMesh = CreateShadowMesh();
            GameObject phantom = CreateCharacter("Phantom", false, 0f, spriteMaterial, shadowMaterial, shadowMesh);
            GameObject nyaonix = CreateCharacter("Nyaonix", true, 0.16f, spriteMaterial, shadowMaterial, shadowMesh);
            if (!File.Exists(DemoPath)) CreateScene(phantom, nyaonix);
            AssetDatabase.SaveAssets();
            Validate();
            Debug.Log("CHARACTER_25D_ASSETS_OK: prefabs and demo scene are ready.");
        }

        private static Sprite ImportSprite(string name)
        {
            string path = Root + "/Art/" + name + ".png";
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!image.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("PNG load failed: " + path);
            Color32[] pixels = image.GetPixels32();
            int left = image.width, right = 0, bottom = image.height, top = 0, clear = 0;
            for (int y = 0; y < image.height; y++)
            for (int x = 0; x < image.width; x++)
            {
                byte alpha = pixels[y * image.width + x].a;
                if (alpha == 0) clear++;
                if (alpha < 32) continue;
                left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
            }
            if (clear < pixels.Length / 10 || top <= bottom)
                throw new InvalidOperationException("Expected a transparent full-body image: " + name);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.spritePixelsPerUnit = (top - bottom + 1) / 2f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2((left + right + 1f) / (2f * image.width), bottom / (float)image.height);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            UnityEngine.Object.DestroyImmediate(image);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static GameObject CreateCharacter(string name, bool facesLeft, float hover,
            Material spriteMaterial, Material shadowMaterial, Mesh shadowMesh)
        {
            string path = Root + "/Prefabs/" + name + "25D.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            Sprite sprite = ImportSprite(name);
            var root = new GameObject(name + "25D");
            var controller = root.AddComponent<CharacterController>();
            controller.height = 1.6f;
            controller.radius = 0.38f;
            controller.center = new Vector3(0f, 0.82f, 0f);
            controller.skinWidth = 0.03f;
            controller.stepOffset = 0.2f;
            controller.slopeLimit = 45f;
            controller.minMoveDistance = 0f;
            var motor = root.AddComponent<CharacterMotor25D>();
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up * hover;
            var renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = spriteMaterial;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            visual.AddComponent<BillboardCharacterVisual>().Configure(motor, facesLeft, hover);
            var shadow = new GameObject("Contact Shadow");
            shadow.transform.SetParent(root.transform, false);
            shadow.transform.localPosition = Vector3.up * 0.025f;
            shadow.transform.localScale = new Vector3(0.65f, 1f, 0.4f);
            shadow.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            var shadowRenderer = shadow.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = shadowMaterial;
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static Mesh CreateShadowMesh()
        {
            string path = Root + "/Meshes/ContactShadow.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int segments = 48;
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % segments + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "ContactShadow", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Material Material(string name, string shaderName, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Missing shader: " + shaderName);
            var material = new Material(shader) { name = name };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.2f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Box(string name, Vector3 position, Vector3 scale, Material material, bool collider = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name; box.transform.position = position; box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            return box;
        }

        private static void CreateScene(GameObject phantom, GameObject nyaonix)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = Material("MintTile", "Universal Render Pipeline/Lit", new Color(0.62f, 0.79f, 0.74f));
            var grout = Material("TileGrout", "Universal Render Pipeline/Lit", new Color(0.78f, 0.88f, 0.84f));
            var lilac = Material("LilacObstacle", "Universal Render Pipeline/Lit", new Color(0.64f, 0.51f, 0.74f));
            var edge = Material("StageEdge", "Universal Render Pipeline/Lit", new Color(0.25f, 0.4f, 0.39f));
            Box("Tiled Floor", new Vector3(0f, -0.2f, 0f), new Vector3(12f, 0.4f, 10f), floor);
            Box("Stage Base", new Vector3(0f, -0.5f, 0f), new Vector3(12.2f, 0.3f, 10.2f), edge);
            for (int x = -5; x <= 5; x++)
                Box("Tile Grout X", new Vector3(x, 0.002f, 0f), new Vector3(0.018f, 0.004f, 10f), grout, false);
            for (int z = -4; z <= 4; z++)
                Box("Tile Grout Z", new Vector3(0f, 0.002f, z), new Vector3(12f, 0.004f, 0.018f), grout, false);
            Box("Back Wall", new Vector3(0f, 0.35f, 5f), new Vector3(12f, 0.7f, 0.2f), edge);
            Box("Front Wall", new Vector3(0f, 0.12f, -5f), new Vector3(12f, 0.24f, 0.2f), edge);
            Box("Left Wall", new Vector3(-6f, 0.35f, 0f), new Vector3(0.2f, 0.7f, 10f), edge);
            Box("Right Wall", new Vector3(6f, 0.35f, 0f), new Vector3(0.2f, 0.7f, 10f), edge);
            Box("Occlusion Block", new Vector3(0f, 0.65f, 1.2f), new Vector3(1.6f, 1.3f, 1f), lilac);
            Box("Low Step", new Vector3(-3.6f, 0.09f, 1.5f), new Vector3(1.8f, 0.18f, 1.5f), lilac);
            Box("Tall Block", new Vector3(3.5f, 1.2f, 2.2f), new Vector3(1.1f, 2.4f, 1.1f), lilac);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.105f, 0.15f, 0.21f);
            camera.fieldOfView = 43f; camera.nearClipPlane = 0.1f; camera.farClipPlane = 100f;
            camera.transparencySortMode = TransparencySortMode.Perspective;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var lightObject = new GameObject("Soft Key Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.4f;
            light.color = new Color(1f, 0.95f, 0.87f); light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.72f, 0.8f);
            RenderSettings.fog = false;

            var a = (GameObject)PrefabUtility.InstantiatePrefab(phantom);
            var b = (GameObject)PrefabUtility.InstantiatePrefab(nyaonix);
            a.transform.position = new Vector3(-1.6f, 0.03f, -1f);
            b.transform.position = new Vector3(1.6f, 0.03f, -1f);
            new GameObject("Demo Controls").AddComponent<CharacterDemo25D>().Configure(
                new[] { a.GetComponent<CharacterMotor25D>(), b.GetComponent<CharacterMotor25D>() }, camera);
            // Serialize the initial facing as well, so the scene opens with a useful preview.
            foreach (var sprite in UnityEngine.Object.FindObjectsByType<BillboardCharacterVisual>())
                sprite.transform.rotation = Quaternion.Euler(0f, camera.transform.eulerAngles.y, 0f);
            EditorSceneManager.SaveScene(scene, DemoPath);
        }

        [MenuItem("Shampoo Fairy/Characters/Validate Assets")]
        public static void Validate()
        {
            foreach (string name in new[] { "Phantom", "Nyaonix" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + name + "25D.prefab");
                if (prefab == null || prefab.GetComponent<CharacterMotor25D>() == null ||
                    prefab.GetComponent<CharacterController>() == null)
                    throw new InvalidOperationException("Invalid physical root: " + name);
                var sprite = prefab.GetComponentInChildren<SpriteRenderer>();
                if (sprite == null || sprite.sprite == null || sprite.sharedMaterial == null ||
                    sprite.sharedMaterial.shader == null || sprite.sharedMaterial.shader.name.Contains("Error"))
                    throw new InvalidOperationException("Invalid sprite/material: " + name);
                foreach (var node in prefab.GetComponentsInChildren<Transform>(true))
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) > 0)
                        throw new InvalidOperationException("Missing script: " + name);
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoPath) == null)
                throw new InvalidOperationException("Demo scene is missing.");
            Debug.Log("CHARACTER_25D_REFERENCE_CHECK_OK");
        }
    }
}
