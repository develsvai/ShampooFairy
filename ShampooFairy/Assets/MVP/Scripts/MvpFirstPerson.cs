using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static ShampooFairy.Mvp.MvpActor;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        public GameObject Interior;
        private int viewMode = -1;
        public bool FlatView => viewMode < 0 ? Selected != null && Selected.IsVirus : viewMode == 1;
        public bool Playing2D => FlatView && !Overview;
        public bool FirstPerson => !FlatView && Viewer != null && (Spectating || !Overview);
        public void SetView2D(bool flat, bool save = true)
        {
            viewMode = flat ? 1 : 0;
            if (save && !Application.isBatchMode) { PlayerPrefs.SetInt("Manor.View2D", viewMode); PlayerPrefs.Save(); }
            // A local presentation change: do not select, respawn, stop a skill or reset the round.
            if (Selected != null) { yaw = Selected.transform.eulerAngles.y; pitch = Selected.LookPitch; }
            ResetMouseLook();
            if (Running && !MenuOpen) wantsCursorLock = true;
            if (ViewCamera != null) UpdateCamera();
            SyncPointer();
        }
        public bool TargetingBug { get; private set; }
        public bool TargetingFairy { get; private set; }
        public bool FoamOnScreen => Running && !RoundOver && Selected != null && Selected.Alive && Selected.BlindRemaining > 0;
        private MvpFoam foam;
        public bool Captured => Cursor.lockState == CursorLockMode.Locked;

        public float MouseSensitivity { get; set; }
        public float ActorTop(MvpActor actor) => actor.IsVirus ? .74f : .55f;
        public float PortalTop => .76f;
        private const float PortalScale = .29f;
        private bool CameraOverview => Overview || (Spectating && SpectatorTarget == null);
        private float CreatureScale => CameraOverview ? 2.1f : .50f;
        private const float BugScale = .90f;
        private const float BugCenter = .255f;
        private float yaw, pitch;
        private bool wantsCursorLock;
        private uint lastLookUpdate = uint.MaxValue;
        private int settlingLookUpdates;
        private Vector2Int lookWindow;
        private int? worldCullingMask;

        // The two ranks leave a clear sightline through the bathroom door.
        public static Vector3 FairySlot(int i)
        {
            var lateral = new[] {0, -1.5f, 1.5f, -1.5f, -3, -1.5f, -3, -3};
            var distance = new[] {0, -1.5f, -3, -4.5f, 0, 0, -3, -1.5f};
            return new Vector3(distance[i], 0, lateral[i]);
        }

        private void SyncPointer()
        {
            if (Application.isBatchMode) return;
            if (MenuOpen || RoundOver || !Application.isFocused || (Lan != null && !Multiplayer && Lan.Stage != LanStage.Solo)) wantsCursorLock = false;
            var shouldLock = Running && wantsCursorLock && FirstPerson;
            if (shouldLock != Captured)
            {
                Cursor.lockState = shouldLock ? CursorLockMode.Locked : CursorLockMode.None;
                ResetMouseLook();
            }
            if (Cursor.visible == shouldLock) Cursor.visible = !shouldLock;
        }

        private void OnApplicationFocus(bool focus)
        {
            if (Application.isBatchMode) return;
            ResetMouseLook();
            SuspendMovement();
            if (focus) return;
            StopPump();
            wantsCursorLock = false;
            SyncPointer();
        }

        private void OnDisable()
        {
            if (Application.isBatchMode) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Suppress only the physical keys held across a pause. Another direction,
        // including the matching arrow key, must be usable immediately.
        private readonly HashSet<Key> suspended = new();
        internal Vector3 MoveInput { get; private set; }
        private static readonly Key[] MoveKeys =
        {
            Key.W, Key.A, Key.S, Key.D, Key.UpArrow, Key.LeftArrow, Key.DownArrow, Key.RightArrow
        };

        private void SuspendMovement()
        {
            MoveInput = Vector3.zero;
            suspended.Clear();
            var k = Keyboard.current;
            if (k == null) return;
            foreach (var key in MoveKeys)
                if (k[key].isPressed) suspended.Add(key);
        }

        private Vector3 ReadMovement(Keyboard k)
        {
            if (k == null) return Vector3.zero;
            bool Down(Key key)
            {
                var button = k[key];
                if (!button.isPressed || button.wasReleasedThisFrame) suspended.Remove(key);
                return button.isPressed && !suspended.Contains(key);
            }
            // Evaluate both bindings even if one is down, to observe every release.
            int right = (Down(Key.D) | Down(Key.RightArrow)) ? 1 : 0;
            int left = (Down(Key.A) | Down(Key.LeftArrow)) ? 1 : 0;
            int forward = (Down(Key.W) | Down(Key.UpArrow)) ? 1 : 0;
            int back = (Down(Key.S) | Down(Key.DownArrow)) ? 1 : 0;
            return new Vector3(right - left, 0, forward - back);
        }

        private bool TryReadControls(float dt, bool solo, out ManorInput input)
        {
            input = new ManorInput { Yaw = yaw, Pitch = pitch };
            var k = Keyboard.current;
            bool shortcut = k != null && (k.leftMetaKey.isPressed || k.rightMetaKey.isPressed || k.altKey.isPressed);
            if (!Running || Selected == null || (!Application.isBatchMode && !Application.isFocused) || shortcut)
            {
                SuspendMovement();
                return false;
            }
            if (k != null && k.escapeKey.wasPressedThisFrame && (solo || !RoundOver))
            {
                if (MenuOpen) ResumePlay();
                else { MenuOpen = true; wantsCursorLock = false; ResetMouseLook(); }
            }
            if (MenuOpen || RoundOver)
            {
                SuspendMovement();
                return false;
            }
            if (k != null && k.tabKey.wasPressedThisFrame) SetView2D(!FlatView);
            UpdateSpectator();
            if (ReadSpectatorInput(k)) return false;
            if (k != null && solo)
            {
                if (k.bKey.wasPressedThisFrame)
                {
                    BotsEnabled = !BotsEnabled;
                    Message(BotsEnabled ? "봇이 다시 움직입니다" : "봇 정지 · 감염체는 계속 움직입니다");
                }
            }
            if (k != null && k.cKey.wasPressedThisFrame) Overview = !Overview;
            if (Overview || !Selected.Alive)
            {
                SuspendMovement();
                return false;
            }
            MoveInput = ReadMovement(k);
            input = SampleInput(MoveInput, k, Mouse.current, dt);
            return true;
        }

        // Recentring the OS cursor on capture can produce motion on both the
        // capture update and the following one. Do not integrate those deltas.
        private void ResetMouseLook() => settlingLookUpdates = 2;

        private void ReadMouseLook(Mouse mouse, float dt)
        {
            // Mouse.delta is the sum for one Input System update, not a velocity.
            uint update = InputState.updateCount;
            if (update == lastLookUpdate) return;
            lastLookUpdate = update;
            if (!Application.isBatchMode)
            {
                var size = new Vector2Int(Screen.width, Screen.height);
                if (lookWindow != size) { lookWindow = size; ResetMouseLook(); }
                if (!Captured || !wantsCursorLock || !Application.isFocused) return;
            }
            if (settlingLookUpdates > 0) { settlingLookUpdates--; return; }
            if (mouse == null || !mouse.wasUpdatedThisFrame) return;

            var degrees = mouse.delta.ReadValue() * MouseSensitivity;
            // Drop impossible jumps and invalid samples before they can poison the
            // camera or a LAN packet. Keep normal motion 1:1, with no queued drift.
            if (!(Mathf.Abs(degrees.x) <= 180.01f && Mathf.Abs(degrees.y) <= 180.01f)) return;
            float largest = Mathf.Max(Mathf.Abs(degrees.x), Mathf.Abs(degrees.y));
            float limit = Mathf.Clamp(3600f * dt, 24, 180);
            if (largest > limit) degrees *= limit / largest;
            yaw = Mathf.Repeat(yaw + degrees.x, 360f);
            pitch = Mathf.Clamp(pitch - degrees.y, -79f, 82f);
        }

        private ManorInput SampleInput(Vector3 input, Keyboard k, Mouse mouse, float dt)
        {
            bool flat = Playing2D;
            bool pointer = mouse != null && (!flat || !MvpHud.BlocksWorldInput(mouse.position.ReadValue(), Selected.IsVirus));
            bool jump = k != null && k.spaceKey.wasPressedThisFrame;
            bool left = pointer && mouse.leftButton.wasPressedThisFrame;
            bool right = pointer && mouse.rightButton.wasPressedThisFrame && (flat || Captured || Application.isBatchMode);
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            bool bomb = Selected.IsVirus && (right || (k != null && k.rKey.wasPressedThisFrame));
            bool sprayHeld = (pointer && mouse.rightButton.isPressed) ||
                (k != null && (k.enterKey.isPressed || k.numpadEnterKey.isPressed));
            bool sprayPressed = (pointer && mouse.rightButton.wasPressedThisFrame) || enter;
            if (jump || left || bomb || sprayHeld || sprayPressed || input != Vector3.zero || (k != null &&
                (k.qKey.isPressed || k.eKey.isPressed || k.fKey.isPressed))) wantsCursorLock = true;
            if (!flat) ReadMouseLook(mouse, dt);
            else if (pointer) AimFromPointer(mouse.position.ReadValue(), !Selected.IsVirus && (sprayHeld || sprayPressed));
            var cmd = new ManorInput { X = input.x, Z = input.z, Yaw = yaw, Pitch = pitch };
            if (flat) cmd.Keys |= ActionKey.ScreenAxes;
            if (jump) cmd.Keys |= ActionKey.Jump;
            if (left && (flat || Captured || Application.isBatchMode)) cmd.Keys |= ActionKey.Attack;
            // Virus: R requests a real bomb, Enter a visual throw. Right click offers both
            // so the host can choose exactly one using its authoritative inventory.
            if (bomb) cmd.Keys |= ActionKey.Bomb;
            if (!Selected.IsVirus && sprayHeld) cmd.Keys |= ActionKey.Hold;
            if (Selected.IsVirus ? (right || enter) : sprayPressed) cmd.Keys |= ActionKey.Press;
            if (k != null && k.qKey.wasPressedThisFrame) cmd.Keys |= ActionKey.Skill;
            if (k != null && k.eKey.wasPressedThisFrame) cmd.Keys |= ActionKey.Open;
            if (k != null && k.fKey.wasPressedThisFrame) cmd.Keys |= ActionKey.Create;
            return cmd;
        }

        // Local and remote players use the same collision, aiming and skill checks on the host.
        internal void DriveActor(MvpActor actor, ManorInput cmd, float dt, bool predict, Vector3? movement = null)
        {
            if (!actor.Alive) { StopPump(actor); return; }
            bool local = actor == Selected;
            if (local) { yaw = cmd.Yaw; pitch = cmd.Pitch; }
            var facing = Quaternion.Euler(0, cmd.Yaw, 0);
            if (cmd.Has(ActionKey.Jump)) actor.Jump(Settings.jumpHeight);
            actor.Move(movement ?? cmd.WorldMovement, dt, Settings, false);
            actor.transform.rotation = facing;
            actor.LookPitch = cmd.Pitch;
            var ray = SightRay(actor);
            if (local)
            {
                if (FirstPerson) PlaceEyes();
                AimingAtFloor = TraceSpray(ray, out var end);
                Aim = end;
            }
            var bug = InSight(actor, ray, out var bugScore);
            MvpActor fairy = null;
            if (actor.IsVirus && (local || cmd.Has(ActionKey.Attack)))
            {
                fairy = FairyInSight(actor, ray, out var fairyScore);
                if (fairyScore <= bugScore) bug = null;
                else fairy = null;
            }
            if (local)
            {
                TargetingBug = bug != null;
                TargetingFairy = fairy != null;
            }
            Pump(actor, cmd.Has(ActionKey.Hold), cmd.Has(ActionKey.Press), ray, dt, predict);
            if (predict || actor.Channeling) return;
            if (actor.IsVirus)
            {
                if (cmd.Has(ActionKey.Bomb) && (actor.Bombs > 0 || !cmd.Has(ActionKey.Press))) ThrowBomb(actor, ray);
                else if (cmd.Has(ActionKey.Press) && !cmd.Has(ActionKey.Attack)) VirusGesture(actor, ray, true);
            }
            if (cmd.Has(ActionKey.Attack))
            {
                if (bug != null) AttackBug(actor, bug);
                else if (fairy != null) BlockCleanse(actor, fairy);
                else if (actor.IsVirus)
                {
                    // A missed shot near a portal must not start a ten-second channel
                    // unless the entrance itself is under the reticle. E remains explicit.
                    var portal = ActionPortal(actor);
                    if (!actor.Airborne && portal != null && InPortalReach(actor, portal))
                    {
                        var delta = portal.Position + Vector3.up * .37f - ray.origin;
                        float along = Vector3.Dot(delta, ray.direction);
                        if (along > 0 && (delta - ray.direction * along).sqrMagnitude < .4f * .4f &&
                            Flat(delta).sqrMagnitude <= Settings.portalReach * Settings.portalReach)
                            BeginChannel(actor, portal);
                    }
                    if (!actor.Channeling) VirusGesture(actor, ray, false);
                }
                else if (actor.Role == 3) BeginChannel(actor, ActionPortal(actor));
                else Tell(actor, "감염체에 조준점을 맞추고 클릭하세요");
            }
            if (cmd.Has(ActionKey.Skill)) UseSkill(actor, ray.GetPoint(Settings.skillRange));
            if (cmd.Has(ActionKey.Open)) BeginChannel(actor, ActionPortal(actor));
            if (cmd.Has(ActionKey.Create) && actor.IsVirus) TryCreatePortal(actor);
            actor.transform.rotation = facing;
        }

        private void VirusGesture(MvpActor actor, Ray ray, bool thrown)
        {
            if (actor.VirusAction.Busy) return;
            // Stop short of the first wall or floor in the host's view. No grid changes.
            TraceSpray(ray, out var end);
            var offset = Flat(end - ray.origin);
            var forward = offset.normalized;
            var start = Flat(ray.origin);
            float distance = Mathf.Min(thrown ? Settings.cleanRange : 1.25f, Mathf.Max(0, offset.magnitude - .12f));
            if (Physics.SphereCast(start + Vector3.up * .42f, .12f, forward, out var hit, distance,
                MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore)) distance = hit.distance;
            var landing = start + forward * distance + Vector3.up * .08f;
            var origin = actor.transform.TransformPoint(.15f, .41f, .36f);
            actor.VirusAction.Play(thrown, origin, landing);
            if (Multiplayer && Lan.IsHost && Lan.Humans > 1)
                Lan.Gesture(Actors.IndexOf(actor), thrown, origin, landing);
        }

        private static Ray SightRay(MvpActor actor) => new Ray(
            actor.transform.position + Vector3.up * (actor.IsVirus ? .53f : .48f),
            actor.transform.rotation * Quaternion.Euler(actor.LookPitch, 0, 0) * Vector3.forward);

        // Use the visible miniature body rather than the full-height movement capsule.
        private MvpActor FairyInSight(MvpActor virus, Ray ray, out float best)
        {
            MvpActor choice = null;
            best = float.PositiveInfinity;
            foreach (var fairy in Actors)
            {
                if (fairy.IsVirus || !fairy.Alive) continue;
                var delta = fairy.transform.position + Vector3.up * .30f - ray.origin;
                float along = Vector3.Dot(delta, ray.direction);
                if (along <= 0 || delta.sqrMagnitude > Settings.attackRange * Settings.attackRange) continue;
                float miss = (delta - ray.direction * along).magnitude;
                float score = miss / (.26f + .075f * along);
                if (score > 1f || score >= best || !Grid.LineClear(virus.transform.position, fairy.transform.position)
                    || Physics.Linecast(ray.origin, ray.origin + delta, MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore)) continue;
                choice = fairy;
                best = score;
            }
            return choice;
        }

        // Prefer the closest match to the reticle, not the first creature along the ray.
        // A short grace window compensates for the bug moving while the player clicks.
        private Bug InSight(MvpActor actor, Ray ray, out float best)
        {
            Bug choice = null;
            best = float.PositiveInfinity;
            foreach (var bug in Bugs)
            {
                Vector3 delta = bug.Position + Vector3.up * BugCenter - ray.origin;
                float along = Vector3.Dot(delta,ray.direction);
                if (along <= 0 || Flat(delta).sqrMagnitude > Settings.attackRange * Settings.attackRange) continue;
                float miss = (delta - ray.direction * along).magnitude;
                float tolerance = .26f + .085f * along;
                bool assisted = miss > tolerance;
                if (assisted && (actor.LastTarget != bug || Elapsed - actor.TargetTime > .115f ||
                    miss > tolerance + Mathf.Min(.45f, along * .14f))) continue;
                float score = miss / tolerance + along * .002f;
                if (score >= best || !Grid.LineClear(actor.transform.position, bug.Position) ||
                    Physics.Linecast(ray.origin, ray.origin + delta, MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore)) continue;
                choice = bug;
                best = score;
            }
            actor.LastTarget = choice;
            if (choice != null && best <= 1) actor.TargetTime = Elapsed;
            return choice;
        }

        private void PlaceEyes()
        {
            var eye = Viewer.transform.position + Vector3.up * (Viewer.IsVirus ? .53f : .48f);
            var orientation = Spectating
                ? Viewer.transform.rotation * Quaternion.Euler(Viewer.LookPitch, 0, 0)
                : Quaternion.Euler(pitch, yaw, 0);
            ViewCamera.transform.SetPositionAndRotation(eye, orientation);
        }

        // The same sight ray resolves attacks in both views. Screen movement stays
        // independent of the aim direction, even for a virus carrying a bomb.
        private void AimFromPointer(Vector2 pointer, bool washing)
        {
            var target = MvpHud.FlatPointerWorld(pointer, Selected.transform.position);
            var delta = Flat(target - Selected.transform.position);
            if (delta.sqrMagnitude < .0001f) return;
            float height = washing ? StainHeight : BugCenter;
            float eye = Selected.transform.position.y + (Selected.IsVirus ? .53f : .48f);
            yaw = Mathf.Repeat(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 360f);
            pitch = Mathf.Clamp(Mathf.Atan2(eye - height, delta.magnitude) * Mathf.Rad2Deg, -79f, 82f);
        }

        private void SizeBug(Bug bug)
        {
            // Shrink the body around the reticle height, leaving click assistance unchanged.
            bug.Visual.localScale = Vector3.one * (CreatureScale * BugScale);
            bug.Visual.localPosition = Vector3.up * (FirstPerson ? Mathf.Lerp(BugCenter, .09f, BugScale) : .09f);
        }

        // Labels and portal entrances face -Z in the supplied prefabs. Keep the base level.
        private Quaternion FaceViewer(Vector3 position)
        {
            if (!FirstPerson) return Quaternion.identity;
            var away = Flat(position - Viewer.transform.position);
            return away.sqrMagnitude > .001f ? Quaternion.LookRotation(away) : Quaternion.identity;
        }

        public void UpdateCamera()
        {
            UpdateSpectator();
            worldCullingMask ??= ViewCamera.cullingMask;
            ViewCamera.cullingMask = FlatView ? 0 : worldCullingMask.Value;
            // The overhead spectator fallback needs the same open roof as the tactical map.
            if (Interior && Interior.activeSelf != !CameraOverview) Interior.SetActive(!CameraOverview);
            ViewCamera.orthographic = !FirstPerson;
            if (FirstPerson)
            {
                ViewCamera.nearClipPlane = .03f;
                ViewCamera.fieldOfView = 70;
                PlaceEyes();
            }
            else
            {
                var offset = new Vector3(0,40,-28);
                ViewCamera.transform.SetPositionAndRotation(offset,Quaternion.LookRotation(-offset));
                ViewCamera.orthographicSize = Mathf.Max(34f, (MvpGrid.HalfWidth + 2f) / ViewCamera.aspect);
            }
            if (Selected != null)
            {
                Selected.Visual.gameObject.SetActive(Selected.Alive && Overview);
                Selected.Selection.gameObject.SetActive(Selected.Alive && Overview);
            }
            foreach (var other in Actors)
            {
                if (other.IsVirus)
                {
                    other.Visual.localScale = Vector3.one * CreatureScale;
                    other.Visual.localPosition = FirstPerson ? Vector3.up * .125f : Vector3.zero;
                    other.VirusAction.Draw(ViewCamera, other == Viewer, FirstPerson && !RoundOver, Elapsed);
                }
                else
                {
                    other.Visual.localScale = Vector3.one * (FirstPerson ? .10f : 1f);
                    other.Visual.localPosition = FirstPerson ? Vector3.up * (.265f + .023f * Mathf.Sin(Elapsed * 4 + other.Role)) : Vector3.zero;
                }
                if (other == Selected || !other.Alive) continue;
                bool visible = !FirstPerson || (other.transform.position - Viewer.transform.position).sqrMagnitude > .06f;
                if (other.Visual.gameObject.activeSelf != visible) other.Visual.gameObject.SetActive(visible);
            }
            foreach (var bug in Bugs) SizeBug(bug);
            foreach (var item in Pickups)
            {
                item.Root.transform.localScale = Vector3.one * (FirstPerson ? .215f : 1f);
                item.Root.transform.rotation = FaceViewer(item.Position);
            }
            foreach (var portal in Portals)
            {
                portal.Root.transform.localScale = Vector3.one * (FirstPerson ? PortalScale : .8f);
                // Hide the solid doorway when standing inside it. The floor marker stays visible.
                bool inside = FirstPerson && Flat(Viewer.transform.position - portal.Position).sqrMagnitude < .18f;
                portal.Entrance.gameObject.SetActive(!portal.Sealed && !inside);
                portal.Entrance.rotation = FaceViewer(portal.Position);
            }
            if (FoamOnScreen)
            {
                if (!foam) foam = MvpFoam.Create(transform);
                foam.Cover(ViewCamera, Selected.BlindRemaining, Settings.statusDuration);
            }
            else if (foam && foam.gameObject.activeSelf) foam.gameObject.SetActive(false);
        }
    }
}
