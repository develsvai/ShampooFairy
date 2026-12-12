using UnityEngine;
using UnityEngine.InputSystem;
using static ShampooFairy.Mvp.MvpActor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp
{
    internal sealed class PumpState
    {
        public float Fraction = 1f;
        public bool Spraying, NeedsRelease, CleanSoundPlayed;
        public Ray Previous;
        public MvpSpray RemoteWater;
        public Transform Emitter;
    }

    public sealed partial class MvpMatch
    {
        public float PumpFraction => Selected?.Pump.Fraction ?? 1;
        public bool Spraying => Selected != null && Selected.Pump.Spraying;
        public bool PumpNeedsRelease => Selected != null && Selected.Pump.NeedsRelease;
        public bool AimingAtFloor { get; private set; }

        private MvpSpray spray;
        private MvpShampooBurst shampooBurst;
        private const float StainHeight = .07f;

        private void StopPump() => StopPump(Selected);

        private void StopPump(MvpActor actor)
        {
            if (actor == null) return;
            if (actor == Selected) spray?.Hide();
            var state = actor.Pump;
            state.RemoteWater?.Hide();
            state.Spraying = state.NeedsRelease = state.CleanSoundPlayed = false;
            state.Fraction = 1;
        }

        private MvpSpray WaterFor(MvpActor actor)
        {
            if (actor == Selected) return spray;
            return actor.Pump.RemoteWater ??= new MvpSpray(roundRoot, Art);
        }

        private void DrawWater(MvpActor actor, Ray ray, MvpSpray water, float fraction)
        {
            // Only a first-person player's camera sits at the nozzle. The flat map
            // renders the same clipped contacts from the actor, like a remote spray.
            bool firstPerson = actor == Selected && FirstPerson;
            var source = ViewCamera.transform;
            if (!firstPerson)
            {
                var state = actor.Pump;
                if (!state.Emitter)
                {
                    state.Emitter = new GameObject("Spray origin").transform;
                    state.Emitter.SetParent(roundRoot, false);
                }
                source = state.Emitter;
                source.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction));
            }
            water.Show(source, ViewCamera.transform, Settings.cleanRange, .5f + .5f * fraction, Elapsed, firstPerson);
        }

        // Target the visible surface, including the small offset of ink above the parquet.
        private bool TraceSpray(Ray ray, out Vector3 end)
        {
            float depth = ray.direction.y < 0 ? (StainHeight - ray.origin.y) / ray.direction.y : float.PositiveInfinity;
            float range = Settings.cleanRange;
            // The upper wallpaper has no collider. Respect the wall footprint at jump height too.
            if (ray.origin.y > 1.1f)
            {
                var horizontal = Flat(ray.direction);
                float reach = Mathf.Min(depth, range) * horizontal.magnitude;
                if (Physics.Raycast(Flat(ray.origin) + Vector3.up * .8f, horizontal, out var wall,
                    reach, ObstacleMask, QueryTriggerInteraction.Ignore))
                {
                    end = ray.GetPoint(wall.distance / horizontal.magnitude);
                    return false;
                }
            }
            if (Physics.Raycast(ray, out var hit, Mathf.Min(depth, range), ObstacleMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                return false;
            }
            end = ray.GetPoint(Mathf.Min(depth, range));
            return depth <= range;
        }

        private void Pump(MvpActor actor, bool held, bool pressed, Ray ray, float dt, bool predict)
        {
            var state = actor.Pump;
            if ((!held && !pressed) || actor.IsVirus || actor.Channeling || actor.CleanseBlocked)
            {
                StopPump(actor);
                return;
            }
            if (state.NeedsRelease) return;
            if (!state.Spraying)
            {
                if (!pressed) return;
                state.Previous = ray;
                if (actor.Energy <= 0)
                {
                    if (actor == Selected) Sound.Play(Cue.Blocked, .19f, gap: .32f);
                    Tell(actor, "정화 에너지 부족 · 민트색 보급품을 찾으세요");
                    state.NeedsRelease = true;
                    state.Fraction = 0;
                    return;
                }
            }
            var water = WaterFor(actor);
            float duration = Mathf.Max(.1f, Settings.pumpDuration);
            float rate = Mathf.Max(.01f, Settings.pumpEnergyPerSecond);
            float used = Mathf.Min(dt, Mathf.Min(state.Fraction * duration, actor.Energy / rate));
            if (used <= 0) return;
            if (!predict) actor.Energy = Mathf.Max(0, actor.Energy - used * rate);
            state.Fraction = Mathf.Max(0, state.Fraction - used / duration);

            // Sample the actual change of view, not a chord through corners or door jambs.
            // On a partial final frame stop at the instant the remaining dose ran out.
            float progress = used / dt;
            float angle = Vector3.Angle(state.Previous.direction, ray.direction);
            float travel = Vector3.Distance(state.Previous.origin, ray.origin);
            int steps = Mathf.Clamp(Mathf.CeilToInt(progress * (angle * .75f + travel * 4)), 1, 180);
            // Sample across one continuous fan. Each contact clips against the scene,
            // so a post can interrupt just part of the spray without shadowing both sides.
            var contacts = water.Contacts;
            for (int i = 1; i <= steps; i++)
            {
                float t = progress * i / steps;
                var origin = Vector3.Lerp(state.Previous.origin, ray.origin, t);
                var direction = Vector3.Slerp(state.Previous.direction, ray.direction, t);
                for (int j = 0; j < contacts.Length; j++)
                {
                    float side = 2f * j / (contacts.Length - 1) - 1;
                    var turn = Quaternion.AngleAxis(Settings.sprayHalfAngle * side, Vector3.up);
                    if (!TraceSpray(new Ray(origin, turn * direction), out contacts[j])) continue;
                    if (predict && state.CleanSoundPlayed) continue;
                    if (WashSpot(origin, contacts[j], predict) > 0 && actor == Selected && !state.CleanSoundPlayed)
                    {
                        state.CleanSoundPlayed = true;
                        Sound.Play(Cue.Clean, .37f);
                    }
                }
            }
            DrawWater(actor, ray, water, state.Fraction);
            state.Previous = ray;
            state.NeedsRelease = state.Fraction < .0001f || actor.Energy < .0001f;
            state.Spraying = !state.NeedsRelease;
            if (state.NeedsRelease)
            {
                state.Fraction = 0;
                water.Hide();
            }
        }

        // Cleaning is local to the contact point. The parent navigation tile stays marked
        // until all four of its smaller patches have been cleaned.
        private int WashSpot(Vector3 origin, Vector3 target, bool preview = false)
        {
            int patch = InfectionCell(target);
            if (patch < 0) return 0;
            int px = patch % InfectionWidth, pz = patch / InfectionWidth;
            float radius = Mathf.Max(.54f, Settings.splashRadius);
            int cells = Mathf.CeilToInt(radius / InfectionCellSize);
            int removed = 0;
            for (int z = Mathf.Max(0, pz - cells); z <= Mathf.Min(InfectionDepth - 1, pz + cells); z++)
            for (int x = Mathf.Max(0, px - cells); x <= Mathf.Min(InfectionWidth - 1, px + cells); x++)
            {
                int index = z * InfectionWidth + x;
                if (Grid.InfectionLevel[index] == 0) continue;
                var point = InfectionCenter(index);
                if ((point - Flat(target)).sqrMagnitude > radius * radius ||
                    !Grid.LineClear(Flat(origin), point) || !Grid.LineClear(Flat(target), point)) continue;
                if (preview) return 1; // Guest contact feedback only. The host owns the floor.
                if (Grid.CleanPatch(index)) removed++;
            }
            CleanedCells += removed;
            return removed;
        }
    }
}
