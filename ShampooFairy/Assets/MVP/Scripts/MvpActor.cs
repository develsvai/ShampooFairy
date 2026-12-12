using System.Collections.Generic;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed class MvpActor : MonoBehaviour
    {
        public bool IsVirus;
        public int Role;
        public float Energy = 100f;
        public float SlowRemaining, BlindRemaining, BoostRemaining, RespawnRemaining, SkillRemaining, AttackRemaining;
        public const float RespawnProtectionSeconds = 10f;
        public float InvulnerableRemaining { get; internal set; }
        public bool Invulnerable => IsVirus && Alive && InvulnerableRemaining > 0f;
        public float CleanseBlockedRemaining;
        public bool CleanseBlocked => CleanseBlockedRemaining > 0;
        public int Hits;
        public int CapturedBugs, Bombs;
        internal float CaptureRemaining;
        internal bool Human;
        internal bool PortalRespawn;
        internal readonly PumpState Pump = new PumpState();
        internal MvpVirusAction VirusAction;
        internal MvpMatch.Bug LastTarget;
        internal float TargetTime;
        internal float VerticalSpeed => vertical;
        internal float LookPitch;
        public CharacterController Controller;
        public Transform Visual, Selection;
        public MvpMatch.Portal Channel;
        public float ChannelElapsed;
        public Vector3 Spawn;
        public float ThinkRemaining;
        public readonly List<Vector3> Route = new List<Vector3>();
        public int RouteIndex;
        public Vector3 Destination;
        private const float Gravity = 24f;
        private float vertical;
        private bool jumpAdvanced;
        public bool Airborne { get; private set; }
        public bool Alive => RespawnRemaining <= 0f;
        public bool Channeling => Channel != null;
        public static readonly string[] RoleNames = { "샴푸", "린스", "비누", "락스" };
        public string DisplayName => IsVirus ? "바이러스" : RoleNames[Role];

        public void Initialize(bool virus, int role, Vector3 spawn, MvpVisuals art)
        {
            IsVirus = virus;
            Role = role;
            Spawn = spawn;
            transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(Vector3.back));
            // Team members can cross in narrow doorways. Only actors ignore one another.
            gameObject.layer = 9;
            Controller = gameObject.AddComponent<CharacterController>();
            Controller.excludeLayers = 1 << gameObject.layer;
            Controller.radius = .4f;
            Controller.height = 1.75f;
            Controller.center = Vector3.up * .875f;
            Controller.stepOffset = .18f;
            Controller.skinWidth = .035f;
            Controller.minMoveDistance = 0f;
            Visual = virus ? art.Virus(transform, false) : art.Bottle(transform, role);
            Selection = art.Ring("Selected", transform, .85f, Color.white, .11f, .11f);
            Selection.gameObject.SetActive(false);
        }

        public void Timers(float dt)
        {
            SlowRemaining = Mathf.Max(0f, SlowRemaining - dt);
            BlindRemaining = Mathf.Max(0f, BlindRemaining - dt);
            BoostRemaining = Mathf.Max(0f, BoostRemaining - dt);
            SkillRemaining = Mathf.Max(0f, SkillRemaining - dt);
            AttackRemaining = Mathf.Max(0f, AttackRemaining - dt);
            CaptureRemaining = Mathf.Max(0f, CaptureRemaining - dt);
            if (Invulnerable)
            {
                InvulnerableRemaining -= dt;
                if (InvulnerableRemaining < .0002f) InvulnerableRemaining = 0;
            }
            if (CleanseBlocked)
            {
                CleanseBlockedRemaining -= dt;
                if (CleanseBlockedRemaining < .0002f) CleanseBlockedRemaining = 0;
            }
            ThinkRemaining -= dt;
            // On the map or after a team switch there may be no movement input or bot
            // update. Advance gravity once per simulation step in either case.
            if (Alive && Airborne && !jumpAdvanced) AdvanceJump(Vector3.zero, dt);
            jumpAdvanced = false;
            if (RespawnRemaining <= 0) return;
            RespawnRemaining -= dt;
            if (RespawnRemaining > .0002f) return;
            RespawnRemaining = 0;
            // Fairies stay at the impact footprint. Only viruses return to a base or portal.
            if (!IsVirus) Teleport(transform.position);
            else
            {
                Teleport(PortalRespawn ? GetComponentInParent<MvpMatch>().PortalOrBase(Spawn) : Spawn);
                SlowRemaining = BlindRemaining = 0;
                InvulnerableRemaining = RespawnProtectionSeconds;
            }
            PortalRespawn = false;
            Hits = 0;
            Energy = 100f;
            Visual.gameObject.SetActive(true);
        }

        internal void KnockOut(float seconds)
        {
            if (Channel != null)
            {
                Channel.ReservedBy = null;
                Channel = null;
                ChannelElapsed = 0;
            }
            RespawnRemaining = seconds;
            Controller.enabled = false;
            Visual.gameObject.SetActive(false);
            Selection.gameObject.SetActive(false);
            vertical = 0;
            if (!IsVirus && Airborne) transform.position = Flat(transform.position);
            Airborne = jumpAdvanced = false;
            LastTarget = null;
            Route.Clear();
            RouteIndex = 0;
        }

        private float Speed(MvpSettings settings)
        {
            var speed = IsVirus ? settings.virusSpeed : settings.fairySpeed;
            if (SlowRemaining > 0) speed *= .35f;
            if (BoostRemaining > 0) speed *= 1.25f;
            if (BlindRemaining > 0 && IsVirus) speed *= .75f;
            return speed;
        }

        public void Jump(float height)
        {
            if (!Alive || Channeling || Airborne || !Controller.enabled || height <= 0) return;
            // isGrounded is not populated until the first Move after spawning or teleporting.
            if (!Controller.isGrounded && !Physics.Raycast(transform.position + Vector3.up * .1f,
                Vector3.down, .16f, ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore)) return;
            vertical = Mathf.Sqrt(2f * Gravity * height);
            Airborne = true;
        }

        private void AdvanceJump(Vector3 motion, float dt)
        {
            // The upper parts of the cutaway walls are decorative. Sweep the actor's
            // footprint at floor level too, so a jump never steps onto the wall cap.
            if (motion.sqrMagnitude > 0)
            {
                var origin = Flat(transform.position) + Vector3.up * .6f;
                var margin = Controller.skinWidth * 2;
                if (Physics.SphereCast(origin, Controller.radius - margin, motion.normalized, out var hit,
                        motion.magnitude + margin, MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore))
                {
                    var allowed = motion.normalized * Mathf.Max(0f, hit.distance - margin);
                    motion = allowed + Vector3.ProjectOnPlane(motion - allowed, hit.normal);
                }
            }
            motion.y = (vertical - .5f * Gravity * dt) * dt;
            vertical -= Gravity * dt;
            var flags = Controller.Move(motion);
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0f);
            if (vertical <= 0 && (flags & CollisionFlags.Below) != 0)
            {
                Airborne = false;
                vertical = 0;
            }
        }

        public void Move(Vector3 direction, float dt, MvpSettings settings, bool turn = true)
        {
            if (!Alive || !Controller.enabled || Channeling) return;
            direction = Vector3.ClampMagnitude(direction, 1f);
            var motion = direction * (Speed(settings) * dt);
            if (Airborne)
            {
                AdvanceJump(motion, dt);
                jumpAdvanced = true;
            }
            else
            {
                vertical = Controller.isGrounded ? -2f : vertical - Gravity * dt;
                Controller.Move(motion + Vector3.up * (vertical * dt));
            }
            if (turn && direction.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(direction);
            Visual.localPosition = Vector3.up * (direction.sqrMagnitude > .01f ? Mathf.Sin(Time.time * 12f) * .045f : 0f);
        }

        public void Navigate(MvpGrid grid, Vector3 target)
        {
            Destination = target;
            grid.Path(transform.position, target, Route);
            RouteIndex = 0;
        }

        public void Follow(float dt, MvpSettings settings)
        {
            var position = Flat(transform.position);
            while (RouteIndex < Route.Count && (position - Route[RouteIndex]).sqrMagnitude < .0025f) RouteIndex++;
            if (RouteIndex >= Route.Count) return;
            var delta = Route[RouteIndex] - position;
            // Cap at this waypoint instead of overshooting a tight turn on slower frames.
            Move(delta / Mathf.Max(.001f, Speed(settings) * dt), dt, settings);
        }

        public void Teleport(Vector3 p)
        {
            Controller.enabled = false;
            transform.position = p;
            Controller.enabled = true;
            vertical = 0;
            Airborne = jumpAdvanced = false;
            Route.Clear();
            RouteIndex = 0;
            Physics.SyncTransforms();
        }

        // Only the local client predicts movement. Correct modest drift without popping the camera.
        internal void CorrectMotion(Vector3 authoritative, float speed, bool airborne)
        {
            var delta = authoritative - transform.position;
            if (!Controller.enabled || delta.sqrMagnitude > 2.25f || Channeling)
            {
                Controller.enabled = false;
                transform.position = authoritative;
                Controller.enabled = Alive;
            }
            else if (delta.sqrMagnitude > .0001f)
                Controller.Move(delta * .45f);
            vertical = speed;
            Airborne = airborne;
            jumpAdvanced = false;
        }

        public void Face(Vector3 target)
        {
            var d = Flat(target - transform.position);
            if (d.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(d);
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
