using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShampooFairy.Characters.Editor
{
    /// <summary>Batch-only integration checks against actual Unity physics and rendering.</summary>
    // Batch validation state intentionally survives the transition into Play Mode.
    [InitializeOnLoad, Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Character25DValidation
    {
        private const string PendingKey = "ShampooFairy.Character25D.Validation";
        private static CharacterMotor25D a;
        private static CharacterMotor25D b;
        private static Camera camera;
        private static Vector3 startA;
        private static Vector3 startB;
        private static float phaseStart;
        private static int phase;
        private static double deadline;
        private static string failure;

        static Character25DValidation()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        // Run on an isolated project copy with -batchmode -executeMethod (without -quit).
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use batch mode on an isolated copy.");
            CharacterAssets25D.Validate();
            // Let Unity's startup search-index callbacks finish before entering Play Mode.
            double readyAt = EditorApplication.timeSinceStartup + 5;
            EditorApplication.CallbackFunction start = null;
            start = () =>
            {
                if (EditorApplication.timeSinceStartup < readyAt || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                EditorApplication.update -= start;
                EditorSceneManager.OpenScene(CharacterAssets25D.DemoPath);
                SessionState.SetBool(PendingKey, true);
                EditorApplication.isPlaying = true;
            };
            EditorApplication.update += start;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(PendingKey, false)) return;
            SessionState.SetBool(PendingKey, false);
            try
            {
                failure = null;
                var demo = UnityEngine.Object.FindAnyObjectByType<CharacterDemo25D>();
                demo.enabled = false;
                a = GameObject.Find("Phantom25D").GetComponent<CharacterMotor25D>();
                b = GameObject.Find("Nyaonix25D").GetComponent<CharacterMotor25D>();
                camera = Camera.main;
                Teleport(a, new Vector3(-3f, 0.05f, -2f));
                Teleport(b, new Vector3(3f, 0.05f, -2f));
                phase = 0; phaseStart = Time.time;
                deadline = EditorApplication.timeSinceStartup + 60;
                Application.logMessageReceived += OnLog;
                EditorApplication.update += Tick;
            }
            catch (Exception exception) { Finish(exception.ToString()); }
        }

        private static void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                failure = message + "\n" + trace;
        }

        private static void Teleport(CharacterMotor25D actor, Vector3 position)
        {
            actor.SetMoveInput(Vector2.zero);
            var controller = actor.GetComponent<CharacterController>();
            controller.enabled = false;
            actor.transform.position = position;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Tick()
        {
            try
            {
                if (failure != null) throw new InvalidOperationException(failure);
                Check(EditorApplication.timeSinceStartup < deadline, "Play-mode checks timed out.");
                float elapsed = Time.time - phaseStart;
                if (phase == 0 && elapsed > 0.5f)
                {
                    Check(a.GetComponent<CharacterController>().isGrounded, "Character must stand on the 3D floor.");
                    startA = a.transform.position; startB = b.transform.position;
                    a.SetMoveInput(Vector2.right); b.SetMoveInput(new Vector2(-1f, 1f));
                    phase = 1; phaseStart = Time.time;
                }
                else if (phase == 1 && elapsed > 0.45f)
                {
                    float straight = Vector3.ProjectOnPlane(a.transform.position - startA, Vector3.up).magnitude;
                    float diagonal = Vector3.ProjectOnPlane(b.transform.position - startB, Vector3.up).magnitude;
                    Check(straight > 0.9f, "Move input must move the character.");
                    Check(Mathf.Abs(diagonal / straight - 1f) < 0.1f, "Diagonal input must not increase speed.");
                    Debug.Log($"CHARACTER_25D_MOVEMENT_OK: straight={straight:F3}, diagonal={diagonal:F3}");
                    Teleport(a, new Vector3(0f, 0.05f, -2f));
                    b.SetMoveInput(Vector2.zero);
                    a.SetMoveInput(Vector2.up);
                    phase = 2; phaseStart = Time.time;
                }
                else if (phase == 2 && elapsed > 1.5f)
                {
                    Check(a.transform.position.z > 0.1f && a.transform.position.z < 0.4f,
                        "The 3D obstacle must block the character: " + a.transform.position);
                    a.SetMoveInput(Vector2.zero);
                    Check(Mathf.Abs(a.transform.position.y) < 0.1f, "Character must remain on the floor.");
                    camera.transform.RotateAround(new Vector3(0f, 0.5f, 0f), Vector3.up, 80f);
                    phase = 3; phaseStart = Time.time;
                    Debug.Log("CHARACTER_25D_COLLISION_OK");
                }
                else if (phase == 3 && elapsed > 0.2f)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
                    foreach (var actor in new[] { a, b })
                    {
                        var visual = actor.GetComponentInChildren<BillboardCharacterVisual>();
                        Check(Vector3.Dot(visual.transform.forward, forward) > 0.999f, "Artwork must follow camera yaw.");
                        Check(Quaternion.Angle(actor.transform.rotation, Quaternion.identity) < 0.01f,
                            "Billboarding must not rotate the physics root.");
                    }
                    Debug.Log("CHARACTER_25D_BILLBOARD_OK");
                    Teleport(a, new Vector3(-1.6f, 0.03f, -1f));
                    Teleport(b, new Vector3(1.6f, 0.03f, -1f));
                    camera.transform.rotation = Quaternion.Euler(32f, -18f, 0f);
                    camera.transform.position = new Vector3(0f, 0.5f, 0f) - camera.transform.forward * 11f;
                    camera.targetTexture = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32);
                    camera.targetTexture.Create();
                    phase = 4; phaseStart = Time.time;
                }
                else if (phase == 4 && elapsed > 0.2f)
                {
                    CapturePreview();
                    Finish(null);
                }
            }
            catch (Exception exception) { Finish(exception.ToString()); }
        }

        private static void CapturePreview()
        {
            // Read a normally rendered frame, rather than injecting an extra URP render request.
            var target = camera.targetTexture;
            var previous = RenderTexture.active;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                File.WriteAllBytes("Character25D_Preview.png", image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release(); UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= OnLog;
            if (error != null) Debug.LogError("CHARACTER_25D_CHECK_FAILED: " + error);
            else Debug.Log("CHARACTER_25D_PLAYMODE_OK");
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
