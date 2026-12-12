using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Local presentation state, sampled after movement/prediction/replica interpolation.
    // The v28 sheet is N, NE, E, SE, S, SW, W, NW; aim remains independent.
    internal sealed class MvpFlatAnimation
    {
        private Vector3 previous;
        private float stateTime;
        internal int Direction { get; private set; }
        internal bool Moving { get; private set; }
        internal float Phase { get; private set; }

        internal MvpFlatAnimation(Vector3 position, float initialYaw)
        {
            previous = position;
            Direction = Mathf.RoundToInt(Mathf.Repeat(initialYaw, 360f) / 45f) % 8;
        }

        internal void Sample(Vector3 position, float dt)
        {
            var delta = MvpActor.Flat(position - previous);
            previous = position;
            if (dt <= 0) return;
            // Ignore respawn/teleport jumps and sub-pixel network correction jitter.
            bool moving = delta.sqrMagnitude > .000225f * dt * dt && delta.sqrMagnitude < 9f;
            if (moving)
                Direction = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 360f) / 45f) % 8;
            if (moving != Moving) stateTime = 0;
            Moving = moving;
            stateTime += dt;
            Phase += dt;
        }

        internal int Frame(bool virus)
        {
            int phase = Mathf.FloorToInt(stateTime * (Moving ? (virus ? 9f : 12f) : 2.5f)) % 4;
            return phase == 3 ? 1 : phase;
        }
    }
}
