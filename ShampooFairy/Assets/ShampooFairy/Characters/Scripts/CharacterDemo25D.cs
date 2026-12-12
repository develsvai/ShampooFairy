using UnityEngine;
using UnityEngine.InputSystem;

namespace ShampooFairy.Characters
{
    /// <summary>Optional demo controls. Production prefabs do not depend on this component.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CharacterDemo25D : MonoBehaviour
    {
        [SerializeField] private CharacterMotor25D[] characters;
        [SerializeField] private Camera demoCamera;
        private Vector3[] spawnPositions;
        private int selected;
        private float yaw = -18f;
        private float distance = 11f;
        private GUIStyle titleStyle;
        private GUIStyle textStyle;

        public void Configure(CharacterMotor25D[] actors, Camera camera)
        {
            characters = actors;
            demoCamera = camera;
            PositionCamera();
        }

        private void Awake()
        {
            spawnPositions = new Vector3[characters.Length];
            for (int i = 0; i < characters.Length; i++) spawnPositions[i] = characters[i].transform.position;
            PositionCamera();
        }

        private void Update()
        {
            if (characters == null || characters.Length == 0 || demoCamera == null) return;
            var keyboard = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (keyboard != null)
            {
                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    characters[selected].SetMoveInput(Vector2.zero);
                    selected = (selected + 1) % characters.Length;
                }
                input.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
                yaw += ((keyboard.eKey.isPressed ? 1f : 0f) - (keyboard.qKey.isPressed ? 1f : 0f)) * 65f * Time.deltaTime;
                if (keyboard.rKey.wasPressedThisFrame) ResetPositions();
            }
            if (Mouse.current != null)
                distance = Mathf.Clamp(distance - Mouse.current.scroll.ReadValue().y * 0.006f, 7f, 16f);
            PositionCamera();
            Vector3 forward = Vector3.ProjectOnPlane(demoCamera.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 worldInput = right * input.x + forward * input.y;
            characters[selected].SetMoveInput(new Vector2(worldInput.x, worldInput.z));
        }

        private void PositionCamera()
        {
            if (demoCamera == null) return;
            Vector3 target = new Vector3(0f, 0.5f, 0f);
            demoCamera.transform.rotation = Quaternion.Euler(32f, yaw, 0f);
            demoCamera.transform.position = target - demoCamera.transform.forward * distance;
        }

        private void ResetPositions()
        {
            for (int i = 0; i < characters.Length; i++)
            {
                var controller = characters[i].GetComponent<CharacterController>();
                characters[i].enabled = false;
                controller.enabled = false;
                characters[i].transform.position = spawnPositions[i];
                controller.enabled = true;
                characters[i].enabled = true;
            }
        }

        private void OnDisable()
        {
            if (characters == null) return;
            foreach (var character in characters)
                if (character != null) character.SetMoveInput(Vector2.zero);
        }

        private void OnGUI()
        {
            if (characters == null || characters.Length == 0) return;
            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
                textStyle = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            }
            GUI.Box(new Rect(20, 20, 430, 118), GUIContent.none);
            GUI.Label(new Rect(36, 28, 400, 34), "SHAMPOO FAIRY / CHARACTER LAB", titleStyle);
            GUI.Label(new Rect(36, 66, 400, 24), "WASD / Arrows: move   |   Tab: switch character", textStyle);
            GUI.Label(new Rect(36, 90, 400, 24), "Q / E: orbit   |   Wheel: zoom   |   R: reset", textStyle);
            GUI.Label(new Rect(24, Screen.height - 42, 500, 28), "Selected: " + characters[selected].name, titleStyle);
        }
    }
}
