using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ShampooFairy.Mvp.MvpActor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch : MonoBehaviour
    {
        public const float SkillMinForwardDot = .55f;
        public sealed class Portal
        {
            public GameObject Root;
            public Transform Halo, Entrance;
            public GameObject OpenModel, ClosedModel;
            public bool Active, Sealed, Created;
            public float SpawnClock, PauseRemaining;
            public bool Producing => Active && !Sealed && PauseRemaining <= 0f;
            public MvpActor ReservedBy;
            public Vector3 Position => Root.transform.position;
        }

        public sealed class Bug
        {
            public int Id;
            public GameObject Root;
            public Transform Visual;
            public readonly HashSet<int> Contacts = new HashSet<int>();
            public float InfectClock;
            internal float LastSoundClock;
            public readonly List<Vector3> Route = new List<Vector3>();
            public int RouteIndex;
            public Vector3 Position => Root.transform.position;
        }

        public sealed class Pickup
        {
            public GameObject Root;
            public Transform Bottle;
            public bool Virus;
            public float Remaining;
            public Vector3 Position;
        }

        public MvpSettings Settings;
        public Camera ViewCamera;
        public Vector3[] PortalPoints;
        public Vector3[] FairySupplies = Array.Empty<Vector3>();
        public Vector3[] VirusSupplies = Array.Empty<Vector3>();
        public Vector3 FairySpawn, VirusSpawn;
        public bool AutoStart = true;
        public MvpGrid Grid { get; private set; }
        public readonly List<MvpActor> Actors = new List<MvpActor>();
        public readonly List<Portal> Portals = new List<Portal>();
        public readonly List<Bug> Bugs = new List<Bug>();
        public readonly List<Pickup> Pickups = new List<Pickup>();
        public MvpActor Selected { get; private set; }
        public bool Running { get; private set; }
        public bool MenuOpen, BotsEnabled = true, Overview, Practice;
        public bool RoundOver { get; private set; }
        public bool VirusWon { get; private set; }
        public float TimeLeft => Mathf.Max(0f, RoundDuration - Elapsed);
        public float RoundDuration => Settings.roundDuration;
        public float TargetRatio => Settings.targetRatio;
        public float Elapsed { get; private set; }
        public int PortalCharges { get; private set; }
        public int RemovedBugs { get; private set; }
        public int CleanedCells { get; private set; }
        public string Notice { get; private set; } = "";
        public float NoticeTime { get; private set; }
        public float HitMarkerRemaining { get; private set; }
        public bool HitMarkerSuppressed { get; private set; }
        public int Seed = 24;
        public Vector3 Aim { get; private set; }
        public MvpVisuals Art { get; private set; }

        private Transform roundRoot;
        private MvpSlime infection;
        private LineRenderer beam;
        private float beamTime, nextBotSeal;
        private System.Random random;
        private int initialSeed;
        private int nextBugId;
        internal ManorLan Lan { get; private set; }
        private bool Multiplayer => Lan?.Stage == LanStage.Game;
        private readonly List<(Transform root, float end)> effects = new List<(Transform,float)>();

        // Read-only presentation access. Both dimensions consume the same clipped effects.
        internal LineRenderer EffectBeam => beam;
        internal MvpShampooBurst EffectShampoo => shampooBurst;
        internal IReadOnlyList<(Transform root, float end)> EffectPulses => effects;
        internal MvpSpray EffectWater(MvpActor actor) => actor == Selected ? spray : actor.Pump.RemoteWater;

        private void Awake()
        {
            if (Settings == null || !Settings.HasModels || ViewCamera == null || PortalPoints == null || PortalPoints.Length == 0)
            {
                Debug.LogError("MVP scene is missing settings, model prefabs, camera or portal points.");
                enabled = false;
                return;
            }
            Grid = new MvpGrid();
            initialSeed = Seed;
            Art = new MvpVisuals(Settings);
            Sound = new ManorSound(this);
            MouseSensitivity = Settings.mouseSensitivity;
            viewMode = Mathf.Clamp(PlayerPrefs.GetInt("Manor.View2D", -1), -1, 1);
            if (AutoStart) BeginRound(4, 1, 3, 5, 0);
            else MenuOpen = true;
            if (!Application.isBatchMode)
            {
                Application.runInBackground = true;
                Lan = new ManorLan(this);
            }
        }

        public void BeginRound(int fairyCount, int virusCount, int portalCount, int charges, int startRole)
        {
            SuspendMovement();
            ResetRoundSound();
            ClearBombs();
            ResetNetworkInput();
            nextBugId = 0;
            var demo = AutoStart && Seed == initialSeed;
            infection?.Dispose();
            if (roundRoot != null)
            {
                roundRoot.gameObject.SetActive(false);
                Destroy(roundRoot.gameObject);
            }
            Actors.Clear();
            Portals.Clear();
            Bugs.Clear();
            Pickups.Clear();
            effects.Clear();
            Selected = null;
            Grid.Reset();
            Elapsed = beamTime = 0;
            RemovedBugs = CleanedCells = 0;
            nextBotSeal = 40;
            RoundOver = VirusWon = MenuOpen = Overview = false;
            PortalCharges = Mathf.Clamp(charges, 0, 10);
            random = new System.Random(Seed);
            roundRoot = new GameObject("MVP live round").transform;
            roundRoot.SetParent(transform, false);
            Art.BeginRound();
            infection = new MvpSlime(roundRoot);
            spray?.Dispose();
            spray = new MvpSpray(roundRoot, Art);
            shampooBurst = new MvpShampooBurst(roundRoot, Art);
            for (var i = 0; i < Mathf.Clamp(fairyCount, 4, 8); i++)
                AddActor(false, i % 4, FairySpawn + FairySlot(i));
            for (var i = 0; i < Mathf.Clamp(virusCount, 1, 2); i++)
                AddActor(true, 0, VirusSpawn + Vector3.forward * (i * 2));
            var firstFairy = Actors[0];
            var firstVirus = Actors.First(a => a.IsVirus);
            ResetSpectator();

            // Preserve the nearby demo portal when replaying its seed from setup.
            var points = PortalPoints.Select(p => Grid.Nearest(p)).Distinct().OrderBy(_ => random.Next()).ToList();
            if (demo)
            {
                var nearest = points.OrderByDescending(cell => Grid.LineClear(FairySpawn, Center(cell)))
                    .ThenBy(cell => (Center(cell) - FairySpawn).sqrMagnitude).First();
                points.Remove(nearest);
                points.Insert(0, nearest);
            }
            foreach (var cell in points.Take(Mathf.Clamp(portalCount, 1, points.Count))) AddPortal(Center(cell), false);
            Activate(demo ? Portals[0] : Portals.OrderBy(p => (p.Position - FairySpawn).sqrMagnitude).First());
            // Guide the first creature out of the portal and through the visible doorway.
            if (demo && Bugs.Count > 0)
            {
                var first = Bugs[0];
                Grid.Path(first.Position, FairySpawn, first.Route);
                first.Root.transform.forward = (FairySpawn - first.Position).normalized;
            }
            foreach (var point in FairySupplies) AddPickup(point, false);
            foreach (var point in VirusSupplies) AddPickup(point, true);

            var beamGo = new GameObject("Action beam");
            beamGo.transform.SetParent(roundRoot, false);
            beam = beamGo.AddComponent<LineRenderer>();
            beam.sharedMaterial = Art.Mat(MvpVisuals.Mint);
            beam.positionCount = 2;
            beam.startWidth = .16f;
            beam.endWidth = .04f;
            beam.enabled = false;
            Running = true;
            foreach (var actor in Actors)
            {
                if (actor.IsVirus) actor.Face(ActionPortal(actor)?.Position ?? FairySpawn);
                else actor.Face(actor == firstFairy ? Portals.First(portal => portal.Active).Position : FairySpawn);
            }
            Select(startRole == 4 ? firstVirus : Actors[Mathf.Clamp(startRole, 0, 3)]);
            UpdateCamera();
            Message(Selected.IsVirus ? "포탈을 열어 감염체를 퍼뜨리세요" : "좌클릭으로 감염체 제거 · 우클릭이나 Enter로 정화");
        }

        private void AddActor(bool virus, int role, Vector3 position)
        {
            var actor = new GameObject(virus ? "바이러스" : RoleNames[role]).AddComponent<MvpActor>();
            actor.transform.SetParent(roundRoot, false);
            var spawn = Center(Grid.Nearest(position));
            if (Actors.Any(a => a.Spawn == spawn))
            {
                var open = Enumerable.Range(0, Grid.Walkable.Length).Where(Grid.CanStand)
                    .Select(Center).Where(p => Actors.All(a => a.Spawn != p));
                spawn = open.OrderBy(p => (position - p).sqrMagnitude).First();
            }
            actor.Initialize(virus, role, spawn, Art);
            if (virus) actor.VirusAction = new MvpVirusAction(actor, roundRoot, Art);
            Actors.Add(actor);
        }

        public Portal AddPortal(Vector3 position, bool created)
        {
            var p = new Portal {Root = new GameObject(created ? "Skill portal" : "Fixed portal"), Created = created};
            p.Root.transform.SetParent(roundRoot, false);
            p.Root.transform.position = Center(Grid.Nearest(position));
            Art.BuildPortal(p);
            Portals.Add(p);
            return p;
        }

        private void Activate(Portal portal)
        {
            portal.Active = true;
            portal.PauseRemaining = 0;
            portal.SpawnClock = 0;
            Art.UpdatePortalVisual(portal);
            SpawnBug(portal);
        }

        private void AddPickup(Vector3 position, bool virus)
        {
            var p = new Pickup {Root = new GameObject(virus ? "Virus charge" : "Fairy refill"), Virus = virus};
            p.Root.transform.SetParent(roundRoot, false);
            p.Position = Center(Grid.Nearest(position));
            p.Root.transform.position = p.Position;
            Art.BuildPickup(p);
            Pickups.Add(p);
        }

        // Round setup and editor fixtures only; gameplay never reassigns the local actor.
        internal void Select(MvpActor actor)
        {
            if (actor == null || Spectating || (!actor.IsVirus && !actor.Alive) || !Actors.Contains(actor)) return;
            if (Selected != null)
            {
                Selected.Selection.gameObject.SetActive(false);
                Selected.Visual.gameObject.SetActive(Selected.Alive);
                Selected.ThinkRemaining = 0;
            }
            StopPump();
            actor.LastTarget = null;
            TargetingBug = TargetingFairy = false;
            Selected = actor;
            HitMarkerRemaining = 0;
            HitMarkerSuppressed = false;
            actor.Selection.gameObject.SetActive(actor.Alive && Overview);
            yaw = actor.transform.eulerAngles.y;
            pitch = 5f;
            actor.Visual.gameObject.SetActive(actor.Alive && Overview);
            actor.Route.Clear();
            Aim = actor.transform.position + actor.transform.forward * 4;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, .05f);
            if (Lan != null)
            {
                Lan.Poll();
                if (Lan.Stage != LanStage.Solo)
                {
                    if (Multiplayer)
                    {
                        Lan.Step(dt, ReadLanInput(dt));
                        UpdateCamera();
                    }
                    SyncPointer();
                    return;
                }
            }
            HandleInput(dt);
            // Leave the first frame ready for the player. A focus change must not cost a round.
            if (Running && !MenuOpen && !RoundOver && wantsCursorLock && Application.isFocused) Tick(dt);
            UpdateCamera();
            SyncPointer();
        }

        public void HandleInput(float dt)
        {
            if (TryReadControls(dt, true, out var command)) DriveActor(Selected, command, dt, false);
            else StopPump();
        }

        public void Tick(float dt)
        {
            if (!Running || RoundOver || (MenuOpen && !Multiplayer)) return;
            if (!Practice) dt = Mathf.Min(dt, TimeLeft);
            Elapsed += dt;
            AnimateTransientEffects(dt);

            foreach (var actor in Actors)
            {
                actor.Timers(dt);
                if (actor == Selected) actor.Selection.gameObject.SetActive(actor.Alive && Overview);
                if (!actor.Alive) continue;
                if (actor.Channeling)
                {
                    actor.ChannelElapsed += dt;
                    var seconds = actor.IsVirus ? Settings.portalChannelSeconds : Settings.sealSeconds;
                    if (actor.ChannelElapsed >= seconds) CompleteChannel(actor);
                }
                else if (actor != Selected && !actor.Human && BotsEnabled && !actor.Airborne) StepBot(actor, dt);
                var position = Flat(actor.transform.position);
                foreach (var pickup in Pickups)
                    if (pickup.Remaining <= 0 && (position - pickup.Position).sqrMagnitude < 1f
                        && Grid.LineClear(position, pickup.Position)) Collect(actor, pickup);
            }
            foreach (var p in Portals)
            {
                // Preserve progress toward the next spawn, including a partial tick at expiry.
                float paused = Mathf.Min(p.PauseRemaining, dt);
                p.PauseRemaining -= paused;
                if (p.Producing)
                {
                    if (paused > 0) Art.UpdatePortalVisual(p);
                    p.SpawnClock += dt - paused;
                    if (p.SpawnClock >= Settings.spawnInterval)
                    {
                        p.SpawnClock -= Settings.spawnInterval;
                        SpawnBug(p);
                    }
                }
                Art.AnimatePortal(p, Elapsed);
            }
            foreach (var bug in Bugs) StepBug(bug, dt);
            AdvanceBombs(dt, true);
            foreach (var p in Pickups)
            {
                if (p.Remaining > 0)
                {
                    p.Remaining -= dt;
                    if (p.Remaining <= 0) p.Root.SetActive(true);
                }
                if (p.Root.activeSelf) Art.AnimatePickup(p, Elapsed);
            }
            Art.AnimateCharacters(Elapsed);
            infection.Refresh(Grid);
            if (Practice) return;
            VirusWon = Grid.InfectionRatio >= TargetRatio;
            RoundOver = VirusWon || TimeLeft <= 0;
            if (RoundOver) StopPump();
        }

        private void AnimateTransientEffects(float dt)
        {
            NoticeTime = Mathf.Max(0, NoticeTime - dt);
            HitMarkerRemaining = Mathf.Max(0, HitMarkerRemaining - dt);
            beamTime -= dt;
            beam.enabled = beamTime > 0;
            shampooBurst.Tick(dt);
            foreach (var actor in Actors)
            {
                var action = actor.VirusAction;
                if (action == null || !action.Tick(dt)) continue;
                float volume = Nearby(action.Target, 12, out float pan);
                if (action.Thrown)
                {
                    Sound.Play(Cue.Pop, volume * .72f, .89f, pan);
                    Sound.Play(Cue.Shampoo, volume * .44f, 1.25f, pan);
                }
                else
                {
                    Sound.Play(Cue.Soap, volume * .47f, .82f, pan);
                    Sound.Play(Cue.Infect, volume * .76f, .78f, pan);
                }
            }
            for (var i = effects.Count - 1; i >= 0; i--)
            {
                if (Elapsed >= effects[i].end)
                {
                    Destroy(effects[i].root.gameObject);
                    effects.RemoveAt(i);
                }
                else effects[i].root.localScale += Vector3.one * (dt * 2f);
            }
        }

        public Bug SpawnBug(Portal portal)
        {
            if (!portal.Producing || Bugs.Count >= Settings.maxBugs) return null;
            var bug = new Bug {Root = new GameObject("Portal bug"), Id = ++nextBugId};
            bug.Root.transform.SetParent(roundRoot, false);
            bug.Root.transform.position = portal.Position;
            bug.Visual = Art.Virus(bug.Root.transform, true);
            SizeBug(bug);

            Bugs.Add(bug);
            return bug;
        }

        private void StepBug(Bug bug, float dt)
        {
            if (bug.RouteIndex >= bug.Route.Count)
            {
                var target = Grid.FindCleanTarget(bug.Position, random);
                if (target >= 0) Grid.Path(bug.Position, Center(target), bug.Route);
                bug.RouteIndex = 0;
            }
            if (bug.RouteIndex < bug.Route.Count)
            {
                var target = bug.Route[bug.RouteIndex];
                var delta = target - bug.Position;
                if (delta.sqrMagnitude > .00001f) bug.Root.transform.rotation = Quaternion.LookRotation(delta);
                bug.Root.transform.position = Vector3.MoveTowards(bug.Position, target, Settings.bugSpeed * dt);
                if (bug.Position == target) bug.RouteIndex++;
            }
            bug.InfectClock += dt;
            if (bug.InfectClock < Settings.infectionInterval) return;
            bug.InfectClock -= Settings.infectionInterval;
            Grid.Spread(bug.Position, bug.Contacts);
        }

        public bool AttackBug(MvpActor actor, Bug bug)
        {
            if (actor == null || !actor.Alive || actor.Channeling || RoundOver
                || (actor.IsVirus ? actor.CaptureRemaining : actor.AttackRemaining) > 0
                || !Bugs.Contains(bug)) return false;
            if (Vector3.Distance(Flat(actor.transform.position), bug.Position) > Settings.attackRange
                || !Grid.LineClear(actor.transform.position, bug.Position)) return false;
            if (actor.IsVirus) actor.CaptureRemaining = .16f;
            else actor.AttackRemaining = .16f;
            actor.Face(bug.Position);
            Beam(actor, bug.Position);
            Pulse(bug.Position, actor.IsVirus ? MvpVisuals.Violet : MvpVisuals.Mint);
            Bugs.Remove(bug);
            bug.Root.SetActive(false);
            Destroy(bug.Root);
            if (actor == Selected) TargetingBug = false;
            if (actor.IsVirus) CreditCapture(actor);
            else
            {
                RemovedBugs++;
                Tell(actor, "감염체 제거  +1");
            }
            return true;
        }

        // Only solo play and the LAN host apply a hit. Interrupt the current pump
        // immediately, including its remote water mesh, without touching other actions.
        private void BlockCleanse(MvpActor virus, MvpActor fairy)
        {
            if (virus.AttackRemaining > 0) return;
            virus.AttackRemaining = Settings.virusAttackCooldown;
            fairy.CleanseBlockedRemaining = Settings.cleanseBlockSeconds;
            StopPump(fairy);
            Beam(virus, fairy.transform.position + Vector3.up * .15f);
            Pulse(fairy.transform.position, MvpVisuals.Violet);
            Tell(fairy, $"바이러스 피격 · {Settings.cleanseBlockSeconds:0}초 동안 정화 불가");
            ConfirmHit(virus, false);
        }

        // A bot aims once at the closest stained tile on each decision.
        private bool CleanBotSpot(MvpActor actor, Vector3 point)
        {
            if (actor.CleanseBlocked || actor.Energy < Settings.cleanseCost || !Grid.LineClear(actor.transform.position, point)) return false;
            if (WashSpot(actor.transform.position, point) == 0) return false;
            actor.Face(point);
            actor.Energy -= Settings.cleanseCost;
            Beam(actor, point);
            return true;
        }

        private bool Decline(MvpActor actor, string reason)
        {
            if (actor == Selected) Sound.Play(Cue.Blocked, .19f, gap: .32f);
            Tell(actor, reason);
            return false;
        }

        public Portal NearestPortal(Vector3 from) =>
            Portals.Where(p => !p.Sealed).OrderBy(p => (from - p.Position).sqrMagnitude).FirstOrDefault();

        internal Portal ActionPortal(MvpActor actor)
        {
            Portal closest = null;
            float best = float.PositiveInfinity;
            var from = Flat(actor.transform.position);
            foreach (var p in Portals)
            {
                if (p.Sealed || p.ReservedBy != null) continue;
                if (actor.IsVirus ? p.Active : actor.Role != 3 && !p.Producing) continue;
                float distance = (from - p.Position).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                closest = p;
            }
            return closest;
        }

        private bool InPortalReach(MvpActor actor, Portal portal) =>
            Vector3.Distance(Flat(actor.transform.position), portal.Position) <= Settings.portalReach &&
            Grid.LineClear(actor.transform.position, portal.Position);

        public bool BeginChannel(MvpActor actor, Portal portal)
        {
            if (actor == null || !actor.Alive || actor.Channeling) return false;
            if (actor.Airborne) return Decline(actor, "착지한 뒤 포탈을 사용할 수 있습니다");
            if (portal == null || portal.Sealed || portal.ReservedBy != null)
                return Decline(actor, "지금 사용할 수 있는 포탈이 없습니다");
            if (!InPortalReach(actor, portal))
                return Decline(actor, $"포탈 {Settings.portalReach:0.#}m 안으로 접근하세요");
            if (actor.IsVirus && portal.Active) return Decline(actor, "이미 열린 포탈입니다");
            if (!actor.IsVirus && actor.Energy < Settings.skillCost) return Decline(actor, "용량 부족 · 보급품을 찾으세요");
            if (!actor.IsVirus && actor.Role != 3)
            {
                if (!portal.Producing) return Decline(actor, "감염체를 소환 중인 포탈만 정지할 수 있습니다");
                actor.Energy -= Settings.skillCost;
                portal.PauseRemaining = Settings.portalPauseSeconds;
                Art.UpdatePortalVisual(portal);
                Pulse(portal.Position, MvpVisuals.Mint);
                Tell(actor, $"포탈 정지 · {Settings.portalPauseSeconds:0}초 동안 감염체 소환 중단");
                return true;
            }
            actor.Channel = portal;
            actor.ChannelElapsed = 0;
            portal.ReservedBy = actor;
            actor.Face(portal.Position);
            Tell(actor, actor.IsVirus ? "포탈을 여는 중에는 이동과 취소가 불가능합니다" : "포탈 영구 봉쇄 중");
            return true;
        }

        private void CompleteChannel(MvpActor actor)
        {
            var p = actor.Channel;
            p.ReservedBy = null;
            actor.Channel = null;
            actor.ChannelElapsed = 0;
            if (actor.IsVirus) Activate(p);
            else
            {
                p.Active = false;
                p.Sealed = true;
                p.PauseRemaining = 0;
                actor.Energy -= Settings.skillCost;
                Art.UpdatePortalVisual(p);
            }
            Pulse(p.Position, actor.IsVirus ? MvpVisuals.Violet : MvpVisuals.Mint);
            Message(actor.IsVirus ? "포탈 개방 · 감염체가 나타났습니다" : "영구 봉쇄 완료 · 남은 감염체를 제거하세요");
        }

        public bool TryCreatePortal(MvpActor actor)
        {
            if (actor == null || !actor.IsVirus || !actor.Alive || actor.Channeling) return false;
            if (actor.Airborne) return Decline(actor, "착지한 뒤 포탈을 사용할 수 있습니다");
            if (PortalCharges <= 0) return Decline(actor, "팀의 포탈 생성 횟수를 모두 사용했습니다");
            if (actor.SkillRemaining > 0) return Decline(actor, "포탈 생성 스킬 대기 중");
            if (actor.Energy < Settings.skillCost) return Decline(actor, "용량 부족 · 보라색 해골병을 찾으세요");
            var position = Flat(actor.transform.position);
            var cell = Cell(position);
            if (!Grid.CanStand(cell) || !Grid.LineClear(position, Center(cell)))
                return Decline(actor, "비어 있는 바닥에서 생성하세요");
            var point = Center(cell);
            if (Portals.Any(x => Vector3.Distance(x.Position, point) < Settings.portalSpacing))
                return Decline(actor, $"기존 포탈에서 {Settings.portalSpacing:0.#}m 이상 떨어지세요");
            var portal = AddPortal(point, true);
            if (!BeginChannel(actor, portal))
            {
                Portals.Remove(portal);
                Destroy(portal.Root);
                return false;
            }
            PortalCharges--;
            actor.Energy -= Settings.skillCost;
            actor.SkillRemaining = Settings.skillCooldown;
            return true;
        }

        public bool UseSkill(MvpActor actor, Vector3 aim)
        {
            if (actor == null || !actor.Alive || actor.Channeling) return false;
            if (actor.IsVirus) return TryCreatePortal(actor);
            if (actor.SkillRemaining > 0) return Decline(actor, "스킬 대기 중");
            if (actor.Energy < Settings.skillCost) return Decline(actor, "용량 부족 · 민트색 보급품을 찾으세요");
            actor.Energy -= Settings.skillCost;
            actor.SkillRemaining = Settings.skillCooldown;
            actor.Face(aim);
            var position = Flat(actor.transform.position);
            var target = position + Vector3.ClampMagnitude(Flat(aim - position), Settings.skillRange);
            if (actor.Role == 0)
            {
                shampooBurst.Fire(actor.transform.position + Vector3.up * .30f, actor.transform.forward, Settings.skillRange);
                SendEffect(LanFx.Shampoo, actor, actor.transform.forward);
            }
            else
            {
                Beam(actor, target);
                Pulse(target, MvpVisuals.FairyColors[actor.Role]);
            }
            Tell(actor, actor.Role == 0 ? "샴푸 · 거품 분사" : actor.Role == 1 ? "린스 · 주변 아군 가속" :
                actor.Role == 2 ? "비누 · 강타" : "락스 · 제압 분사");
            bool hit = false, suppressed = false;
            foreach (var other in Actors)
            {
                // Ignore the protected target before applying any status or confirming a hit.
                if (!other.Alive || other.Invulnerable) continue;
                var delta = Flat(other.transform.position) - position;
                if (delta.magnitude > Settings.skillRange || !Grid.LineClear(position, other.transform.position)) continue;
                if (!other.IsVirus)
                {
                    if (actor.Role == 1) other.BoostRemaining = Settings.statusDuration;
                    continue;
                }
                if (delta.magnitude > 1f && Vector3.Dot(delta.normalized, actor.transform.forward) < SkillMinForwardDot) continue;
                if (actor.Role == 0) other.BlindRemaining = Settings.statusDuration;
                if (actor.Role == 1) other.SlowRemaining = Settings.statusDuration;
                HitVirus(other, actor.Role == 2 ? 2 : 1, actor.Role == 3);
                hit = true;
                suppressed |= !other.Alive;
            }
            if (hit) ConfirmHit(actor, suppressed);
            return true;
        }

        private void ConfirmHit(MvpActor actor, bool suppressed)
        {
            if (actor == Selected) ShowHitMarker(suppressed);
            else if (actor.Human && Multiplayer && Lan.IsHost)
                Lan.ConfirmHit(Actors.IndexOf(actor), suppressed);
        }

        internal void ShowHitMarker(bool suppressed)
        {
            Sound.Play(suppressed ? Cue.Knockout : Cue.Hit, .63f);
            HitMarkerRemaining = .65f;
            HitMarkerSuppressed = suppressed;
        }

        internal Vector3 PortalOrBase(Vector3 home)
        {
            var open = Portals.Where(p => p.Producing).ToArray();
            return open.Length == 0 ? home : open[random.Next(open.Length)].Position;
        }

        private void HitVirus(MvpActor virus, int strength, bool bleach)
        {
            if (!virus.IsVirus || !virus.Alive) return;
            virus.Hits = bleach ? Settings.virusHitsToSuppress : virus.Hits + strength;
            Pulse(virus.transform.position, MvpVisuals.Coral);
            if (virus.Hits < Settings.virusHitsToSuppress)
            {
                Tell(virus, $"피격  {virus.Hits}/{Settings.virusHitsToSuppress}");
                return;
            }
            virus.PortalRespawn = bleach;
            virus.KnockOut(Settings.respawnSeconds);
            Tell(virus, bleach ? "락스 피격 · 활성 포탈 또는 거점에서 복귀" : "제압됨 · 거점에서 복귀");
        }

        public float RefillAmount(MvpActor actor, Vector3 position)
        {
            var distance = Vector3.Distance(position, actor.IsVirus ? VirusSpawn : FairySpawn);
            return Mathf.Lerp(20f, 70f, distance / 90f);
        }

        public bool Collect(MvpActor actor, Pickup pickup)
        {
            if (!actor.Alive || pickup.Remaining > 0) return false;
            var own = actor.IsVirus == pickup.Virus;
            if (own && actor.Energy >= 99.9f) return false;
            var amount = Mathf.Min(100f - actor.Energy, RefillAmount(actor, pickup.Position));
            if (own) actor.Energy += amount;
            pickup.Remaining = Settings.pickupRespawn;
            pickup.Root.SetActive(false);
            Pulse(pickup.Position, own ? MvpVisuals.Mint : MvpVisuals.Coral);
            Tell(actor, own ? $"보급품 획득 · 용량 +{amount:0}" : "상대 팀 보급품 제거");
            return true;
        }

        private void StepBot(MvpActor actor, float dt)
        {
            if (actor.ThinkRemaining <= 0)
            {
                actor.ThinkRemaining = Settings.botReaction * (.85f + (float)random.NextDouble() * .3f);
                var position = Flat(actor.transform.position);
                if (actor.Energy < Settings.skillCost)
                {
                    var supply = Pickups.Where(p => p.Virus == actor.IsVirus && p.Remaining <= 0)
                        .OrderBy(p => (position - p.Position).sqrMagnitude).FirstOrDefault();
                    if (supply != null)
                    {
                        actor.Navigate(Grid, supply.Position);
                        actor.Follow(dt, Settings);
                        return;
                    }
                }
                if (actor.IsVirus) PlanVirus(actor, position);
                else PlanFairy(actor, position);
            }
            actor.Follow(dt, Settings);
        }

        private void PlanVirus(MvpActor actor, Vector3 position)
        {
            var threat = Actors.FirstOrDefault(a => !a.IsVirus && a.Alive && (a.transform.position - position).sqrMagnitude < 36
                && Grid.LineClear(position, a.transform.position));
            if (threat != null)
            {
                if (actor.Bombs > 0 || (!threat.CleanseBlocked && actor.AttackRemaining <= 0))
                {
                    var eye = position + Vector3.up * .53f;
                    var ray = new Ray(eye, threat.transform.position + Vector3.up * .30f - eye);
                    if (FairyInSight(actor, ray, out _) == threat)
                    {
                        if (actor.Bombs > 0) ThrowBomb(actor, ray);
                        else BlockCleanse(actor, threat);
                    }
                }
                actor.Navigate(Grid, PortalPoints.OrderByDescending(p => (p - threat.transform.position).sqrMagnitude).First());
                return;
            }
            // Leave the first wave and at least two spreaders on the map.
            if (Elapsed > 8 && Bugs.Count > 2 && actor.Bombs == 0)
            {
                var nearby = Bugs.OrderBy(b => (position - b.Position).sqrMagnitude).First();
                if ((position - nearby.Position).sqrMagnitude < 9) AttackBug(actor, nearby);
            }
            var portal = ActionPortal(actor);
            if (portal != null)
            {
                if (!BeginChannel(actor, portal)) actor.Navigate(Grid, portal.Position);
                return;
            }
            if (TryCreatePortal(actor)) return;
            if (actor.RouteIndex >= actor.Route.Count)
                actor.Navigate(Grid, PortalPoints[random.Next(PortalPoints.Length)]);
        }

        private void PlanFairy(MvpActor actor, Vector3 position)
        {
            // Leave the first wave to the player. Afterwards bots split between hunting and cleanup.
            if (Elapsed < 8f) return;
            if (actor.Role == 3 && Elapsed >= nextBotSeal && Portals.Count(p => p.Active) > 2)
            {
                var open = Portals.Where(p => p.Active && p.ReservedBy == null)
                    .OrderBy(p => (position - p.Position).sqrMagnitude).FirstOrDefault();
                if (open != null)
                {
                    if (BeginChannel(actor, open)) nextBotSeal = Elapsed + 32f;
                    else actor.Navigate(Grid, open.Position);
                    return;
                }
            }
            if (actor.SkillRemaining <= 0)
            {
                var target = Actors.FirstOrDefault(a => a.IsVirus && a.Alive && !a.Invulnerable
                    && Vector3.Distance(position, a.transform.position) <= Settings.skillRange
                    && Grid.LineClear(position, a.transform.position));
                if (target != null && UseSkill(actor, target.transform.position)) return;
            }
            var bug = Bugs.OrderBy(b => (position - b.Position).sqrMagnitude).FirstOrDefault();
            if (bug != null && (position - bug.Position).sqrMagnitude < 10 && AttackBug(actor, bug)) return;
            if (!actor.CleanseBlocked && Grid.InfectedCount > 0 && (actor.Role % 2 == 1 || bug == null))
            {
                var best = -1;
                var nearest = float.PositiveInfinity;
                for (var i = 0; i < Grid.Infected.Length; i++)
                {
                    if (!Grid.Infected[i]) continue;
                    var d = (Center(i) - position).sqrMagnitude;
                    if (d >= nearest) continue;
                    best = i;
                    nearest = d;
                }
                if (best >= 0)
                {
                    var point = Center(best);
                    if (nearest > Settings.cleanRange * Settings.cleanRange || !CleanBotSpot(actor, point))
                        actor.Navigate(Grid, point);
                    return;
                }
            }
            if (bug != null) actor.Navigate(Grid, bug.Position);
            else if (actor.RouteIndex >= actor.Route.Count)
                actor.Navigate(Grid, PortalPoints[random.Next(PortalPoints.Length)]);
        }

        private void Beam(MvpActor actor, Vector3 target)
        {
            SendEffect(LanFx.Beam, actor, target);
            bool local = actor == Selected && FirstPerson;
            var origin = local ? ViewCamera.ViewportToWorldPoint(new Vector3(.5f, .12f, .26f))
                               : actor.transform.position + Vector3.up * .37f;
            beam.sharedMaterial = Art.Mat(actor.IsVirus ? MvpVisuals.Violet : MvpVisuals.Mint);
            beam.startWidth = local ? .012f : .045f;
            beam.endWidth = local ? .036f : .024f;
            target += Vector3.up * .15f;
            if (Physics.Linecast(origin, target, out var hit, ObstacleMask, QueryTriggerInteraction.Ignore))
                target = hit.point;
            beam.SetPosition(0, origin);
            beam.SetPosition(1, target);
            beamTime = .12f;
            beam.enabled = true;
        }

        private void Pulse(Vector3 p, Color c)
        {
            SendEffect(LanFx.Pulse, null, p, c);
            var ring = Art.Ring("Action pulse", roundRoot, .19f, c, .12f, .032f);
            ring.position = p + Vector3.up * .12f;
            effects.Add((ring, Elapsed + .45f));
        }

        public void Message(string message)
        {
            Notice = message;
            NoticeTime = 2.75f;
        }

        private void OnDestroy()
        {
            Lan?.Dispose();
            ClearBombs();
            ResetNetworkInput();
            spray?.Dispose();
            infection?.Dispose();
            Art?.Dispose();
        }
    }
}
