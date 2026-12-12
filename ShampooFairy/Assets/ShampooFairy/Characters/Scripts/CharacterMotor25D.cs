using UnityEngine;

namespace ShampooFairy.Characters
{
    /// <summary>Moves the physical root on XZ. Input is world-space and independent of a keyboard.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMotor25D : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 3f;
        [SerializeField, Min(0f)] private float gravity = 20f;
        private CharacterController controller;
        private Vector2 moveInput;
        private float verticalSpeed;

        public Vector3 PlanarVelocity { get; private set; }
        public float MoveSpeed => moveSpeed;

        public void SetMoveInput(Vector2 worldXZ) => moveInput = Vector2.ClampMagnitude(worldXZ, 1f);

        private void Awake() => controller = GetComponent<CharacterController>();

        private void Update()
        {
            if (!controller.enabled || Time.deltaTime <= 0f) return;
            if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed -= gravity * Time.deltaTime;
            Vector3 previous = transform.position;
            Vector3 motion = new Vector3(moveInput.x * moveSpeed, verticalSpeed, moveInput.y * moveSpeed);
            controller.Move(motion * Time.deltaTime);
            Vector3 actual = (transform.position - previous) / Time.deltaTime;
            PlanarVelocity = new Vector3(actual.x, 0f, actual.z);
        }

        private void OnDisable()
        {
            moveInput = Vector2.zero;
            verticalSpeed = 0f;
            PlanarVelocity = Vector3.zero;
        }
    }
}
