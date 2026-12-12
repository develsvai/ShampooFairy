using UnityEngine;
using UnityEngine.InputSystem;

namespace ShampooFairy.Maps
{
    /// <summary>Temporary local controls for testing the blockout, independent of game/team rules.</summary>
    [DisallowMultipleComponent]
    public sealed class BaseMapPlaytest : MonoBehaviour
    {
        [SerializeField] private CharacterController[] characters;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private GameObject[] selectionMarkers;
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0.1f)] private float moveSpeed = 5f;
        [SerializeField, Min(0f)] private float gravity = 20f;
        private float[] verticalSpeeds;
        private int selectedIndex;
        private bool touchingSide;
        private GUIStyle titleStyle;
        private GUIStyle textStyle;

        public CharacterController[] Characters => characters;
        public int SelectedIndex => selectedIndex;
        public bool TouchingSide => touchingSide;
        public float MoveSpeed => moveSpeed;

        public void Configure(CharacterController[] actors, Transform[] spawns, GameObject[] markers, Camera camera)
        {
            characters = actors;
            spawnPoints = spawns;
            selectionMarkers = markers;
            viewCamera = camera;
            verticalSpeeds = new float[characters.Length];
            SelectCharacter(0);
        }

        private void Awake()
        {
            if (characters == null || characters.Length != 2 || spawnPoints == null || spawnPoints.Length != 2
                || selectionMarkers == null || selectionMarkers.Length != 2 || viewCamera == null)
            {
                Debug.LogError("Base Map playtest is missing its two characters, spawns, markers, or camera.", this);
                enabled = false;
                return;
            }
            verticalSpeeds = new float[characters.Length];
            ResetCharacters();
        }

        private void Update() => StepKeyboard(Time.deltaTime);

        // The production input path is also callable with a fixed step in Play-mode validation.
        public void StepKeyboard(float deltaTime)
        {
            var input = Vector2.zero;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame) SelectCharacter((selectedIndex + 1) % characters.Length);
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    ResetCharacters();
                    return;
                }
                input.x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            }
            StepMovement(input, deltaTime);
        }

        // Also used by the Editor's play-mode collision checks with deterministic time steps.
        public void StepMovement(Vector2 input, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (verticalSpeeds == null || verticalSpeeds.Length != characters.Length)
                verticalSpeeds = new float[characters.Length];
            input = Vector2.ClampMagnitude(input, 1f);
            var forward = Vector3.ProjectOnPlane(viewCamera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var direction = Vector3.Cross(Vector3.up, forward) * input.x + forward * input.y;
            for (var i = 0; i < characters.Length; i++)
            {
                var actor = characters[i];
                if (!actor.enabled) continue;
                if (actor.isGrounded && verticalSpeeds[i] < 0f) verticalSpeeds[i] = -2f;
                verticalSpeeds[i] -= gravity * deltaTime;
                var planar = i == selectedIndex ? direction * moveSpeed : Vector3.zero;
                var collision = actor.Move((planar + Vector3.up * verticalSpeeds[i]) * deltaTime);
                if ((collision & CollisionFlags.Below) != 0) verticalSpeeds[i] = -2f;
                if (i == selectedIndex)
                {
                    touchingSide = (collision & CollisionFlags.Sides) != 0;
                    if (direction.sqrMagnitude > 0.001f)
                        actor.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                }
            }
        }

        public void SelectCharacter(int index)
        {
            selectedIndex = Mathf.Clamp(index, 0, characters.Length - 1);
            touchingSide = false;
            for (var i = 0; i < selectionMarkers.Length; i++)
                selectionMarkers[i].SetActive(i == selectedIndex);
        }

        public void ResetCharacters()
        {
            // Disable both first, so resetting into the other actor's previous position is safe.
            foreach (var actor in characters) actor.enabled = false;
            for (var i = 0; i < characters.Length; i++)
            {
                characters[i].transform.SetPositionAndRotation(spawnPoints[i].position, spawnPoints[i].rotation);
                verticalSpeeds[i] = 0f;
            }
            foreach (var actor in characters) actor.enabled = true;
            Physics.SyncTransforms();
            touchingSide = false;
            SelectCharacter(selectedIndex);
        }

        private void OnGUI()
        {
            if (!enabled) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            }
            var previous = GUI.matrix;
            var scale = Mathf.Clamp(Screen.width / 1280f, 0.8f, 2f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            var width = Mathf.Min(530f, Screen.width / scale - 32f);
            GUI.Box(new Rect(16f, 16f, width, 124f), GUIContent.none);
            GUI.Label(new Rect(30f, 24f, width - 28f, 30f), "BASE MAP / MOVEMENT TEST", titleStyle);
            GUI.Label(new Rect(30f, 60f, width - 28f, 42f), "WASD: Move   |   Tab: Switch team   |   R: Reset", textStyle);
            var team = selectedIndex == 0 ? "FAIRY" : "VIRUS";
            GUI.Label(new Rect(30f, 103f, width - 28f, 28f), $"Active: {team}   |   Side contact: {(touchingSide ? "BLOCKED" : "clear")}", textStyle);
            GUI.matrix = previous;
        }
    }
}
