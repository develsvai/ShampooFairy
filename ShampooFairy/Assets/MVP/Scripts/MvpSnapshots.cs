using System.IO;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        // Objects share lobby order, portals are append-only and bugs have increasing IDs.
        // Only transmit simulation state. Cameras, selection and menus belong to each client.
        private struct ReplicaPose
        {
            public Vector3 Position;
            public Quaternion Rotation;

            public void Move(Transform root, float t)
            {
                if (t >= 1f || (root.position - Position).sqrMagnitude > 9f)
                    root.SetPositionAndRotation(Position, Rotation);
                else
                    root.SetPositionAndRotation(Vector3.Lerp(root.position, Position, t),
                        Quaternion.Slerp(root.rotation, Rotation, t));
            }
        }

        private struct ReplicaActor
        {
            public ReplicaPose Pose;
            public bool Airborne, Human;
            public int Hits, Channel, CapturedBugs, Bombs;
            public float VerticalSpeed, Energy, Slow, Blind, Boost, Respawn, Skill, Attack, CleanseBlock, ChannelElapsed;
            public float InvulnerableRemaining;
        }

        private struct ReplicaPortal
        {
            public int Cell;
            public bool Created, Active, Sealed;
            public float SpawnClock, PauseRemaining;
        }

        private struct ReplicaBug
        {
            public int Id;
            public ReplicaPose Pose;
            public float InfectClock;
        }

        // Reuse staging buffers so a bad packet cannot half-apply a frame.
        private readonly ReplicaActor[] actorStates = new ReplicaActor[10];
        private readonly ReplicaPortal[] portalStates = new ReplicaPortal[60]; // 50 fixed + 10 created
        private readonly ReplicaBug[] bugStates = new ReplicaBug[byte.MaxValue];
        private readonly float[] pickupTimers = new float[byte.MaxValue];
        private Transform replicaRound;
        private float replicaTime, blendRemaining;

        private static void WritePose(BinaryWriter w, Transform root)
        {
            Vector3 position = root.position;
            w.Write(position.x);
            w.Write(position.y);
            w.Write(position.z);
            w.Write(Mathf.Repeat(root.eulerAngles.y, 360f));
        }

        internal void WriteSnapshot(BinaryWriter w)
        {
            if (Actors.Count > actorStates.Length || Portals.Count > portalStates.Length ||
                Pickups.Count > pickupTimers.Length || Bugs.Count > bugStates.Length)
                throw new InvalidDataException("Round exceeds the LAN snapshot limits.");

            w.Write(Seed);
            w.Write(Elapsed);
            w.Write((byte)((RoundOver ? 1 : 0) | (VirusWon ? 2 : 0) |
                           (Practice ? 4 : 0) | (BotsEnabled ? 8 : 0)));
            w.Write((byte)PortalCharges);
            w.Write(RemovedBugs);
            w.Write(CleanedCells);
            w.Write((byte)Portals.Count);
            foreach (var p in Portals)
            {
                w.Write((ushort)MvpGrid.Cell(p.Position));
                w.Write((byte)((p.Created ? 1 : 0) | (p.Active ? 2 : 0) | (p.Sealed ? 4 : 0)));
                w.Write(p.SpawnClock);
                w.Write(p.PauseRemaining);
            }
            w.Write((byte)Actors.Count);
            foreach (var a in Actors)
            {
                w.Write((byte)(a.IsVirus ? 4 : a.Role));
                WritePose(w, a.transform);
                w.Write((byte)((a.Airborne ? 1 : 0) | (a.Human ? 2 : 0)));
                w.Write(a.VerticalSpeed);
                w.Write(a.Energy);
                w.Write(a.Hits);
                w.Write(a.SlowRemaining);
                w.Write(a.BlindRemaining);
                w.Write(a.BoostRemaining);
                w.Write(a.RespawnRemaining);
                w.Write(a.SkillRemaining);
                w.Write(a.AttackRemaining);
                w.Write(a.CleanseBlockedRemaining);
                if (a.IsVirus)
                {
                    w.Write((byte)a.CapturedBugs);
                    w.Write(a.Bombs);
                    w.Write(a.InvulnerableRemaining);
                }
                w.Write((byte)(a.Channel == null ? 0 : Portals.IndexOf(a.Channel) + 1));
                w.Write(a.ChannelElapsed);
            }
            w.Write((byte)Pickups.Count);
            foreach (var p in Pickups) w.Write(Mathf.Max(0, p.Remaining));
            w.Write((byte)Bugs.Count);
            foreach (var b in Bugs)
            {
                w.Write(b.Id);
                WritePose(w, b.Root.transform);
                w.Write(b.InfectClock);
            }
            Grid.WriteInfection(w);
        }

        private static float ReadBounded(BinaryReader r, float max, float min = 0)
        {
            float value = r.ReadSingle();
            if (!(value >= min && value <= max)) throw new InvalidDataException("Invalid snapshot value.");
            return value;
        }

        private static ReplicaPose ReadPose(BinaryReader r) => new ReplicaPose
        {
            Position = new Vector3(ReadBounded(r, MvpGrid.HalfWidth, -MvpGrid.HalfWidth),
                ReadBounded(r, 5f, -1f), ReadBounded(r, MvpGrid.HalfDepth, -MvpGrid.HalfDepth)),
            Rotation = Quaternion.Euler(0, ReadBounded(r, 360f), 0)
        };

        internal void ReadSnapshot(BinaryReader r)
        {
            // Stop consuming old interpolation targets while their storage is being reused.
            blendRemaining = 0;
            try
            {
                ReadRoundState(r);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("Incomplete LAN snapshot.", e);
            }
        }

        private void ReadRoundState(BinaryReader r)
        {
            if (r.ReadInt32() != Seed) throw new InvalidDataException("Snapshot belongs to a different round.");
            float elapsed = ReadBounded(r, 1e7f);
            int flags = r.ReadByte(), charges = r.ReadByte();
            int removed = r.ReadInt32(), cleaned = r.ReadInt32();
            if (flags > 15 || (flags & 3) == 2 || charges > 10 || removed < 0 || cleaned < 0)
                throw new InvalidDataException("Invalid round state.");

            int portalCount = r.ReadByte();
            if (portalCount < Portals.Count || portalCount > portalStates.Length)
                throw new InvalidDataException("Invalid portal count.");
            for (int i = 0; i < portalCount; i++)
            {
                ref var p = ref portalStates[i];
                p.Cell = r.ReadUInt16();
                int state = r.ReadByte();
                if (!Grid.CanStand(p.Cell) || state > 5)
                    throw new InvalidDataException("Invalid portal.");
                for (int j = 0; j < i; j++)
                    if (portalStates[j].Cell == p.Cell) throw new InvalidDataException("Duplicate portal.");
                p.Created = (state & 1) != 0;
                p.Active = (state & 2) != 0;
                p.Sealed = (state & 4) != 0;
                p.SpawnClock = ReadBounded(r, Settings.spawnInterval);
                p.PauseRemaining = ReadBounded(r, p.Active ? Settings.portalPauseSeconds : 0f);
            }

            int actorCount = r.ReadByte();
            if (actorCount != Actors.Count || actorCount > actorStates.Length)
                throw new InvalidDataException("Invalid actor count.");
            ulong reserved = 0;
            for (int i = 0; i < actorCount; i++)
            {
                var actor = Actors[i];
                ref var a = ref actorStates[i];
                if (r.ReadByte() != (actor.IsVirus ? 4 : actor.Role))
                    throw new InvalidDataException("Invalid actor slot.");
                a.Pose = ReadPose(r);
                int state = r.ReadByte();
                if (state > 3) throw new InvalidDataException("Invalid actor flags.");
                a.Airborne = (state & 1) != 0;
                a.Human = (state & 2) != 0;
                a.VerticalSpeed = ReadBounded(r, 100f, -100f);
                a.Energy = ReadBounded(r, 100f);
                a.Hits = r.ReadInt32();
                if (a.Hits < 0 || a.Hits > Settings.virusHitsToSuppress + 1)
                    throw new InvalidDataException("Invalid actor hit count.");
                a.Slow = ReadBounded(r, Settings.statusDuration);
                a.Blind = ReadBounded(r, Settings.statusDuration);
                a.Boost = ReadBounded(r, Settings.statusDuration);
                a.Respawn = ReadBounded(r, actor.IsVirus ? Settings.respawnSeconds : FairyRespawnSeconds);
                a.Skill = ReadBounded(r, Settings.skillCooldown);
                a.Attack = ReadBounded(r, actor.IsVirus ? Settings.virusAttackCooldown : 1f);
                a.CleanseBlock = ReadBounded(r, actor.IsVirus ? 0 : Settings.cleanseBlockSeconds);
                a.CapturedBugs = actor.IsVirus ? r.ReadByte() : 0;
                a.Bombs = actor.IsVirus ? r.ReadInt32() : 0;
                a.InvulnerableRemaining = actor.IsVirus
                    ? ReadBounded(r, a.Respawn > 0 ? 0 : MvpActor.RespawnProtectionSeconds) : 0;
                if (a.CapturedBugs >= BugsPerBomb || a.Bombs < 0)
                    throw new InvalidDataException("Invalid virus inventory.");
                a.Channel = r.ReadByte() - 1;
                a.ChannelElapsed = ReadBounded(r, actor.IsVirus ? Settings.portalChannelSeconds : Settings.sealSeconds);
                if (a.Channel < 0) continue;
                if (a.Channel >= portalCount || (reserved & (1UL << a.Channel)) != 0 ||
                    portalStates[a.Channel].Sealed || a.Respawn > 0 || a.Airborne ||
                    (actor.IsVirus ? portalStates[a.Channel].Active : actor.Role != 3))
                    throw new InvalidDataException("Invalid channel reservation.");
                reserved |= 1UL << a.Channel;
            }

            int pickupCount = r.ReadByte();
            if (pickupCount != Pickups.Count) throw new InvalidDataException("Invalid pickup count.");
            for (int i = 0; i < pickupCount; i++) pickupTimers[i] = ReadBounded(r, Settings.pickupRespawn);
            int bugCount = r.ReadByte();
            if (bugCount > Settings.maxBugs) throw new InvalidDataException("Invalid bug count.");
            int lastId = 0;
            for (int i = 0; i < bugCount; i++)
            {
                ref var bug = ref bugStates[i];
                bug.Id = r.ReadInt32();
                if (bug.Id <= lastId) throw new InvalidDataException("Invalid bug ID.");
                lastId = bug.Id;
                bug.Pose = ReadPose(r);
                bug.InfectClock = ReadBounded(r, Settings.infectionInterval);
            }

            Grid.ReadInfection(r);
            RoundOver = (flags & 1) != 0;
            VirusWon = (flags & 2) != 0;
            Practice = (flags & 4) != 0;
            BotsEnabled = (flags & 8) != 0;
            PortalCharges = charges;
            RemovedBugs = removed;
            CleanedCells = cleaned;
            bool snap = roundRoot != replicaRound || RoundOver;
            blendRemaining = snap ? 0f : Mathf.Clamp(elapsed - Elapsed, .01f, .1f);
            replicaRound = roundRoot;
            replicaTime = Elapsed = elapsed;
            ApplyPortals(portalCount);
            for (int i = 0; i < actorCount; i++) ApplyActor(Actors[i], actorStates[i], snap);
            for (int i = 0; i < pickupCount; i++)
            {
                var pickup = Pickups[i];
                pickup.Remaining = pickupTimers[i];
                if (pickup.Root.activeSelf != (pickup.Remaining <= 0)) pickup.Root.SetActive(pickup.Remaining <= 0);
            }
            ApplyBugs(bugCount, snap);
        }

        private void ApplyPortals(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var state = portalStates[i];
                var point = MvpGrid.Center(state.Cell);
                var p = i < Portals.Count ? Portals[i] : AddPortal(point, state.Created);
                if (p.Position != point) p.Root.transform.position = point;
                p.SpawnClock = state.SpawnClock;
                bool pauseChanged = (p.PauseRemaining > 0) != (state.PauseRemaining > 0);
                p.PauseRemaining = state.PauseRemaining;
                p.ReservedBy = null;
                if (!pauseChanged && p.Active == state.Active && p.Sealed == state.Sealed && p.Created == state.Created) continue;
                p.Active = state.Active;
                p.Sealed = state.Sealed;
                p.Created = state.Created;
                Art.UpdatePortalVisual(p);
            }
        }

        private void ApplyActor(MvpActor actor, ReplicaActor state, bool snap)
        {
            bool wasAlive = actor.Alive;
            actor.Human = state.Human;
            actor.Energy = state.Energy;
            actor.Hits = state.Hits;
            actor.SlowRemaining = state.Slow;
            actor.BlindRemaining = state.Blind;
            actor.BoostRemaining = state.Boost;
            actor.RespawnRemaining = state.Respawn;
            actor.SkillRemaining = state.Skill;
            actor.AttackRemaining = state.Attack;
            actor.CleanseBlockedRemaining = state.CleanseBlock;
            actor.CapturedBugs = state.CapturedBugs;
            actor.Bombs = state.Bombs;
            actor.InvulnerableRemaining = state.InvulnerableRemaining;
            actor.Channel = state.Channel < 0 ? null : Portals[state.Channel];
            actor.ChannelElapsed = state.ChannelElapsed;
            if (actor.Channel != null) actor.Channel.ReservedBy = actor;

            bool local = actor == Selected;
            if (wasAlive != actor.Alive || snap)
            {
                actor.Visual.gameObject.SetActive(actor.Alive && (!local || Overview));
                actor.Selection.gameObject.SetActive(actor.Alive && local && Overview);
                if (!actor.Alive) actor.Controller.enabled = false;
            }
            if (local)
            {
                // Leave the predicted view rotation intact, including on respawn.
                ReconcileLocal(state.Pose.Position, state.VerticalSpeed, state.Airborne);
            }
            else if (snap || wasAlive != actor.Alive || !actor.Alive || actor.Channeling)
            {
                state.Pose.Move(actor.transform, 1f);
                if (actor.Controller.enabled != actor.Alive) actor.Controller.enabled = actor.Alive;
            }
        }

        private void ApplyBugs(int count, bool snap)
        {
            // Match survivors in place: removal preserves order, new IDs always come last.
            int kept = 0;
            for (int i = 0; i < Bugs.Count; i++)
            {
                var bug = Bugs[i];
                if (kept < count && bug.Id == bugStates[kept].Id)
                {
                    Bugs[kept++] = bug;
                    continue;
                }
                if (Selected.LastTarget == bug)
                {
                    Selected.LastTarget = null;
                    TargetingBug = false;
                }
                bug.Root.SetActive(false);
                Destroy(bug.Root);
            }
            Bugs.RemoveRange(kept, Bugs.Count - kept);
            for (int i = 0; i < count; i++)
            {
                var state = bugStates[i];
                if (i >= kept)
                {
                    var bug = new Bug { Root = new GameObject("Portal bug"), Id = state.Id };
                    bug.Root.transform.SetParent(roundRoot, false);
                    state.Pose.Move(bug.Root.transform, 1f);
                    bug.Visual = Art.Virus(bug.Root.transform, true);
                    SizeBug(bug);
                    Bugs.Add(bug);
                }
                else if (snap) state.Pose.Move(Bugs[i].Root.transform, 1f);
                Bugs[i].InfectClock = state.InfectClock;
            }
        }

        internal void AnimateReplica(float dt)
        {
            if (roundRoot == null || replicaRound != roundRoot) return;
            if (blendRemaining > 0)
            {
                float t = Mathf.Min(1f, dt / blendRemaining);
                blendRemaining -= dt;
                for (int i = 0; i < Actors.Count; i++)
                    if (Actors[i] != Selected) actorStates[i].Pose.Move(Actors[i].transform, t);
                for (int i = 0; i < Bugs.Count; i++) bugStates[i].Pose.Move(Bugs[i].Root.transform, t);
            }
            AnimateTransientEffects(dt);
            AdvanceBombs(dt, false);
            replicaTime += dt;
            foreach (var p in Portals) Art.AnimatePortal(p, replicaTime);
            foreach (var p in Pickups) if (p.Root.activeSelf) Art.AnimatePickup(p, replicaTime);
            Art.AnimateCharacters(replicaTime);
            infection.Refresh(Grid);
        }
    }
}
