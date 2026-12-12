using UnityEngine;

namespace ShampooFairy.Characters
{
    /// <summary>Rotates only the artwork around world Y; the physical root remains upright.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BillboardCharacterVisual : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private CharacterMotor25D motor;
        [SerializeField] private bool artworkFacesLeft;
        [SerializeField, Min(0f)] private float hoverHeight;
        [SerializeField, Min(0f)] private float idleAmplitude = 0.025f;
        [SerializeField, Min(0f)] private float walkAmplitude = 0.06f;
        private SpriteRenderer spriteRenderer;

        public void Configure(CharacterMotor25D owner, bool facesLeft, float hover)
        {
            motor = owner;
            artworkFacesLeft = facesLeft;
            hoverHeight = hover;
        }

        private void OnEnable() => spriteRenderer = GetComponent<SpriteRenderer>();

        private void LateUpdate()
        {
            Camera cameraToFace = viewCamera != null ? viewCamera : Camera.main;
            if (cameraToFace == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(cameraToFace.transform.forward, Vector3.up);
            if (forward.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);

            float bob = 0f;
            if (Application.isPlaying)
            {
                bool moving = motor != null && motor.PlanarVelocity.sqrMagnitude > 0.01f;
                bob = (Mathf.Sin(Time.time * (moving ? 12f : 3f)) + 1f) *
                    (moving ? walkAmplitude : idleAmplitude) * 0.5f;
                if (moving)
                {
                    float horizontal = Vector3.Dot(motor.PlanarVelocity, cameraToFace.transform.right);
                    if (Mathf.Abs(horizontal) > 0.05f)
                        spriteRenderer.flipX = artworkFacesLeft ? horizontal > 0f : horizontal < 0f;
                }
            }
            // Visual is a dedicated child with its origin at the root's feet.
            transform.localPosition = Vector3.up * (hoverHeight + bob);
        }
    }
}
