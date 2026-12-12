using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static ShampooFairy.Mvp.MvpActor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        public const int BugsPerBomb = 10;
        public const float FairyRespawnSeconds = 30f;
        private const float BubbleRadius = .145f;
        private const float DirectContact = BubbleRadius + .20f;
        private static readonly Vector3 Fall = Vector3.down * 7.5f;

        private sealed class Bubble
        {
            public int Id;
            public MvpActor Owner;
            public Vector3 Position, Velocity;
            public float Age;
            public bool Burst;
            public MvpBubbleFx Fx;
        }

        private readonly List<Bubble> bubbles = new();
        private int nextBubbleId;

        private void ClearBombs()
        {
            foreach (var b in bubbles) b.Fx.Dispose();
            bubbles.Clear();
            nextBubbleId = 0;
            SpectatorTarget = null;
        }

        private void CreditCapture(MvpActor virus)
        {
            if (++virus.CapturedBugs == BugsPerBomb)
            {
                virus.CapturedBugs = 0;
                virus.Bombs++;
                Tell(virus, $"오염 폭탄 +1  ·  보유 {virus.Bombs}개  ·  우클릭 또는 R");
            }
            else Tell(virus, $"감염체 포획  {virus.CapturedBugs} / {BugsPerBomb}");
        }

        private void ThrowBomb(MvpActor virus, Ray ray)
        {
            if (!virus.IsVirus || !virus.Alive || virus.Channeling || RoundOver) return;
            if (virus.Bombs == 0)
            {
                Decline(virus, $"감염체를 {BugsPerBomb - virus.CapturedBugs}마리 더 잡으면 폭탄을 얻습니다");
                return;
            }
            virus.Bombs--;
            var velocity = ray.direction * 17f;
            velocity.y = Mathf.Min(velocity.y + .9f, 3.75f);
            int id = ++nextBubbleId;
            LaunchBubble(id, ray.origin, velocity, virus);
            if (Multiplayer && Lan.IsHost && Lan.Humans > 1) Lan.Bubble(id, ray.origin, velocity, false);
        }

        private void LaunchBubble(int id, Vector3 start, Vector3 velocity, MvpActor owner)
        {
            var b = new Bubble { Id = id, Owner = owner, Position = start, Velocity = velocity,
                Fx = new MvpBubbleFx(roundRoot, Art) };
            bubbles.Add(b);
            // Offset just the drawing. Contact is checked from the eye, even at point blank range.
            b.Fx.Move(start + velocity.normalized * .42f, 0);
            float gain = Nearby(start, 12, out float pan);
            if (gain > 0) Sound.Play(Cue.Create, .39f * gain, pan: pan);
        }

        private void BurstBubble(Bubble b, Vector3 position)
        {
            b.Burst = true;
            b.Fx.Burst(position);
            float gain = Nearby(position, 20, out float pan);
            if (gain > 0) Sound.Play(Cue.Infect, .65f * gain, pan: pan);
        }

        // Reliable, ordered visual events. Only the host decides contacts, score and respawns.
        internal void ReceiveBubble(int id, Vector3 position, Vector3 velocity, bool burst)
        {
            if (id <= 0 || !(position.sqrMagnitude < 10000) || !(velocity.sqrMagnitude < 400))
                throw new InvalidDataException("Invalid bubble effect.");
            if (!burst)
            {
                if (id != nextBubbleId + 1) throw new InvalidDataException("Invalid bubble sequence.");
                nextBubbleId = id;
                LaunchBubble(id, position, velocity, null);
                return;
            }
            foreach (var b in bubbles)
                if (b.Id == id && !b.Burst) { BurstBubble(b, position); return; }
            throw new InvalidDataException("Unknown bubble.");
        }

        private void AdvanceBombs(float dt, bool authoritative)
        {
            for (int i = bubbles.Count - 1; i >= 0; i--)
            {
                var b = bubbles[i];
                if (b.Burst)
                {
                    if (b.Fx.Tick(dt)) bubbles.RemoveAt(i);
                    continue;
                }
                if (dt <= 0) continue;
                var step = (b.Velocity + Fall * (.5f * dt)) * dt;
                b.Velocity += Fall * dt;
                b.Age += dt;
                if (Contact(b.Position, step, authoritative, out var impact, out var fairy))
                {
                    // Guests wait at the surface for the exact host event.
                    if (!authoritative) { b.Fx.Move(impact, b.Age); continue; }
                    BurstBubble(b, impact);
                    if (Multiplayer && Lan.IsHost && Lan.Humans > 1) Lan.Bubble(b.Id, impact, default, true);
                    Grid.SpreadBomb(impact);
                    if (fairy != null)
                    {
                        StopPump(fairy);
                        fairy.KnockOut(FairyRespawnSeconds);
                        ConfirmHit(b.Owner, true);
                        Tell(fairy, "오염 폭탄 직격 · 30초 후 이 자리에서 부활합니다");
                    }
                    continue;
                }
                b.Position += step;
                b.Fx.Move(b.Position, b.Age);
            }
        }

        // Clip the segment against scenery first. A sweep against the visible miniature
        // body picks exactly one fairy, independently of the floor splash footprint.
        private bool Contact(Vector3 start, Vector3 step, bool checkFairies, out Vector3 impact, out MvpActor target)
        {
            target = null;
            float distance = step.magnitude;
            Vector3 direction = step.normalized;
            float limit = float.PositiveInfinity;
            if (step.y < 0 && start.y + step.y <= BubbleRadius)
                limit = Mathf.Max(0, (BubbleRadius - start.y) / direction.y);
            if (Physics.SphereCast(start, BubbleRadius, direction, out var hit, distance, ObstacleMask,
                QueryTriggerInteraction.Ignore)) limit = Mathf.Min(limit, hit.distance);

            // Upper wallpaper has no collider. Respect the same footprint as a jumping player.
            var horizontal = Flat(step);
            if (Mathf.Max(start.y, start.y + step.y) > 1.1f && horizontal.sqrMagnitude > .000001f &&
                Physics.Raycast(Flat(start) + Vector3.up * .8f, horizontal, out var wall,
                    horizontal.magnitude, ObstacleMask, QueryTriggerInteraction.Ignore))
                limit = Mathf.Min(limit, wall.distance * distance / horizontal.magnitude);

            if (checkFairies)
            {
                foreach (var actor in Actors)
                {
                    if (actor.IsVirus || !actor.Alive) continue;
                    var center = actor.transform.position + Vector3.up * .30f;
                    var delta = center - start;
                    float along = Vector3.Dot(delta, direction);
                    float chord = DirectContact * DirectContact - (delta - direction * along).sqrMagnitude;
                    if (chord < 0 || along + Mathf.Sqrt(chord) < 0) continue;
                    float entry = Mathf.Max(0, along - Mathf.Sqrt(chord));
                    if (entry > distance || entry >= limit ||
                        Physics.Linecast(start, center, ObstacleMask, QueryTriggerInteraction.Ignore)) continue;
                    limit = entry;
                    target = actor;
                }
            }
            impact = start + direction * Mathf.Min(limit, distance);
            return limit <= distance;
        }
    }
}
