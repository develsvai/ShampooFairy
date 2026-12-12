using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShampooFairy.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ShampooFairy.EditorTools
{
    /// <summary>Exercises the production keyboard path and CharacterController in Play mode.</summary>
    [InitializeOnLoad]
    public static class BaseMapPlaytestValidation
    {
        private const string PendingKey = "ShampooFairy.BaseMap.Playtest.Pending";
        private const string SuccessKey = "ShampooFairy.BaseMap.Playtest.Success";
        private static BaseMapPlaytest playtest;
        private static Keyboard keyboard;

        static BaseMapPlaytestValidation()
        {
            if (Application.isBatchMode) EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        // Do not pass -quit: the validator exits Unity after the asynchronous Play-mode checks.
        public static void StartBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the batch validation entry point only in a disposable project.");
            EditorSceneManager.OpenScene(BaseMapBuilder.ScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            SessionState.SetBool(SuccessKey, false);
            EditorApplication.isPlaying = true;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(PendingKey, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                try
                {
                    playtest = UnityEngine.Object.FindFirstObjectByType<BaseMapPlaytest>();
                    Require(playtest != null && playtest.enabled, "Playtest rig did not start.");
                    Application.runInBackground = true;
                    // A headless batch Editor has no focused Game view. Keep this override
                    // confined to the disposable validation process, never the actual game.
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    keyboard = InputSystem.AddDevice<Keyboard>("BaseMapValidationKeyboard");
                    InputSystem.EnableDevice(keyboard);
                    keyboard.MakeCurrent();
                    playtest.enabled = false;
                    CheckKeyboard();
                    var evidence = RunCollisionChecks();
                    Finish(true, "BASE_MAP_PLAYMODE_OK\nProduction keyboard path W / D / Tab / R, selection exclusivity and reset: PASS\n" + evidence);
                }
                catch (Exception exception) { Finish(false, exception.ToString()); }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                var success = SessionState.GetBool(SuccessKey, false);
                SessionState.EraseBool(PendingKey);
                SessionState.EraseBool(SuccessKey);
                EditorApplication.Exit(success ? 0 : 1);
            }
        }

        private static void SendKeys(int frames, params Key[] keys)
        {
            for (var frame = 0; frame < frames; frame++)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.Update();
                keyboard.MakeCurrent();
                playtest.StepKeyboard(1f / 60f);
            }
        }

        private static void CheckKeyboard()
        {
            playtest.ResetCharacters();
            playtest.SelectCharacter(0);
            var fairy = playtest.Characters[0].transform;
            var virus = playtest.Characters[1].transform;
            SendKeys(30, Key.W);
            Require(fairy.position.z > 6.5f, "W did not move the fairy forward.");
            Require(PlanarDistance(virus.position, new Vector3(15f, 0f, 5f)) < 0.05f, "Inactive character moved.");
            SendKeys(1, Key.Tab);
            Require(playtest.SelectedIndex == 1, "Tab did not select the virus.");
            var stoppedAt = fairy.position;
            SendKeys(30, Key.D);
            Require(virus.position.x > 16.5f, "D did not move the virus.");
            Require(PlanarDistance(fairy.position, stoppedAt) < 0.05f, "Previous character kept moving after Tab.");
            SendKeys(1, Key.R);
            Require(PlanarDistance(fairy.position, new Vector3(-15f, 0f, 5f)) < 0.05f, "R did not reset the fairy.");
            Require(PlanarDistance(virus.position, new Vector3(15f, 0f, 5f)) < 0.05f, "R did not reset the virus.");
            SendKeys(1);
        }

        private static string RunCollisionChecks()
        {
            playtest.enabled = false;
            var results = new List<string>();
            var open = new Vector3(-15.5f, 0f, -3f);
            var distances = new List<float>();
            foreach (var fps in new[] { 30, 60, 120 })
            {
                Prepare(0, open);
                Drive(Vector2.up, 1f, fps);
                distances.Add(PlanarDistance(open, playtest.Characters[0].transform.position));
            }
            Require(distances.All(d => Mathf.Abs(d - playtest.MoveSpeed) < 0.08f), "Movement depends on frame rate.");
            Prepare(0, open);
            Drive(Vector2.one, 1f);
            Require(Mathf.Abs(PlanarDistance(open, playtest.Characters[0].transform.position) - distances[1]) < 0.08f, "Diagonal movement is faster.");
            results.Add("30/60/120 FPS movement and normalized diagonal speed: PASS");

            Prepare(0, new Vector3(-18f, 0f, 5f));
            Drive(Vector2.left, 2f);
            Require(playtest.Characters[0].transform.position.x > -19.6f && playtest.TouchingSide, "Passed through the outer wall.");
            Prepare(0, new Vector3(-12f, 0f, 1f));
            Drive(Vector2.right, 2f);
            Require(playtest.Characters[0].transform.position.x < -10.5f && playtest.TouchingSide, "Passed through the partition wall.");
            Prepare(0, new Vector3(-19.2f, 0f, 3f));
            Drive(new Vector2(-1f, 1f), 1f);
            Require(playtest.Characters[0].transform.position.z > 5.5f && playtest.Characters[0].transform.position.x > -19.6f, "Wall sliding failed.");
            results.Add("Outer wall, partition and diagonal wall sliding: PASS");

            Prepare(0, new Vector3(0f, 0f, 9f));
            Drive(Vector2.down, 2f);
            Require(playtest.Characters[0].transform.position.z > 7.3f && playtest.TouchingSide, "Passed through the sofa.");
            Prepare(0, new Vector3(0f, 0f, 1.5f));
            Drive(Vector2.up, 2f);
            Require(playtest.Characters[0].transform.position.z < 2.1f && playtest.TouchingSide, "Passed through the coffee table.");
            Require(Mathf.Abs(playtest.Characters[0].transform.position.y) < 0.15f, "Climbed onto furniture.");
            Prepare(1, new Vector3(14f, 0f, -1.5f));
            Drive(Vector2.right, 2f);
            Require(playtest.Characters[1].transform.position.x < 15.3f && playtest.TouchingSide, "Passed through the bed.");
            results.Add("Sofa, coffee table and bed collisions; no furniture climbing: PASS");

            foreach (var side in new[] { -1f, 1f })
                foreach (var z in new[] { 5f, -8f })
                    foreach (var lane in new[] { -0.55f, 0.55f })
                    {
                        var actor = side < 0f ? 0 : 1;
                        Prepare(actor, new Vector3(12f * side, 0f, z + lane));
                        Drive(new Vector2(-side, 0f), 0.9f);
                        Require(Mathf.Abs(playtest.Characters[actor].transform.position.x) < 9f, "Could not cross a doorway lane.");
                    }
            results.Add("All four doorways, both clearance lanes: PASS");

            Prepare(0, new Vector3(-15f, 0f, 5f));
            foreach (var point in new[] { new Vector2(-7f, 5f), new Vector2(-4f, 9f), new Vector2(4f, 9f), new Vector2(8f, 5f), new Vector2(13f, 5f) }) WalkTo(point);
            foreach (var point in new[] { new Vector2(13f, -8f), new Vector2(-13f, -8f), new Vector2(-15f, 5f) }) WalkTo(point);
            results.Add("Actual CharacterController traversal: central route out, kitchen bypass back: PASS");
            playtest.ResetCharacters();
            playtest.SelectCharacter(0);
            playtest.enabled = true;
            return string.Join("\n", results) + "\n";
        }

        private static void Prepare(int index, Vector3 position)
        {
            playtest.ResetCharacters();
            playtest.SelectCharacter(index);
            var actor = playtest.Characters[index];
            actor.enabled = false;
            actor.transform.position = position;
            actor.enabled = true;
            Physics.SyncTransforms();
        }

        private static void Drive(Vector2 input, float seconds, int fps = 60)
        {
            for (var frame = 0; frame < Mathf.RoundToInt(seconds * fps); frame++) playtest.StepMovement(input, 1f / fps);
        }

        private static void WalkTo(Vector2 target)
        {
            for (var frame = 0; frame < 1200; frame++)
            {
                var position = playtest.Characters[playtest.SelectedIndex].transform.position;
                var difference = target - new Vector2(position.x, position.z);
                if (difference.magnitude < 0.08f) return;
                playtest.StepMovement(difference / (playtest.MoveSpeed / 60f), 1f / 60f);
            }
            throw new InvalidOperationException("Route blocked before waypoint " + target);
        }

        private static float PlanarDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private static void Finish(bool success, string report)
        {
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/BaseMap-playmode-validation.txt", report);
            if (success) Debug.Log(report); else Debug.LogError(report);
            SessionState.SetBool(SuccessKey, success);
            EditorApplication.isPlaying = false;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Base Map playtest: " + message);
        }
    }
}
