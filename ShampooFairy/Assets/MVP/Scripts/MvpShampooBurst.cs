using UnityEngine;

namespace ShampooFairy.Mvp
{
    // A brief wave matching the Q skill's cone. This never spends a cleansing dose.
    public sealed class MvpShampooBurst
    {
        private const int Count = 124;
        private const float Duration = .39f;
        private readonly Transform root;
        private readonly Transform[] drops = new Transform[Count];
        private readonly Vector3[] rays = new Vector3[Count];
        private readonly float[] distances = new float[Count];
        private float age;
        internal bool Visible => root && root.gameObject.activeSelf;
        internal System.Collections.Generic.IReadOnlyList<Transform> Drops => drops;

        public MvpShampooBurst(Transform parent, MvpVisuals art)
        {
            root = new GameObject("Shampoo wave").transform;
            root.SetParent(parent, false);
            root.gameObject.SetActive(false);
            float halfAngle = Mathf.Acos(MvpMatch.SkillMinForwardDot);
            var random = new System.Random(27);
            for (int i = 0; i < Count; i++)
            {
                // Distribute directions independently of size, height and release time.
                float angle = Mathf.Lerp(-halfAngle, halfAngle, (i + (float)random.NextDouble()) / Count);
                rays[i] = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                drops[i] = art.Bubble(root, random.Next(4));
            }
        }

        public void Fire(Vector3 origin, Vector3 forward, float range)
        {
            forward.y = 0;
            if (forward.sqrMagnitude < .0001f || range <= 0) return;
            root.SetPositionAndRotation(origin, Quaternion.LookRotation(forward));
            origin.y = Mathf.Min(origin.y, .8f);
            for (int i = 0; i < Count; i++)
            {
                var dir = root.TransformDirection(rays[i]);
                distances[i] = Physics.SphereCast(origin, .12f, dir, out var hit, range,
                    MvpGrid.ObstacleMask, QueryTriggerInteraction.Ignore) ? hit.distance : range;
            }
            age = 0;
            root.gameObject.SetActive(true);
            Tick(0);
        }

        public void Tick(float dt)
        {
            if (!root.gameObject.activeSelf) return;
            age += dt;
            if (age >= Duration) { root.gameObject.SetActive(false); return; }
            for (int i = 0; i < Count; i++)
            {
                float delay = .136f * (i * 47 % 109) / 109f;
                float t = Mathf.Clamp01((age - delay) / (Duration - delay));
                float arc = 4 * t * (1 - t);
                float reach = distances[i] * (1 - .38f * (i * 29 % 71) / 71f);
                float travel = reach * t * (2 - t);
                float lift = (-.09f + .78f * (i * 19 % 89) / 89f) * arc * Mathf.Min(1, reach);
                drops[i].localPosition = rays[i] * travel + Vector3.up * lift;
                float size = (.055f + .185f * (i * 37 % 61) / 61f) * arc;
                drops[i].localScale = Vector3.one * (size * Mathf.Clamp01(travel * .8f));
            }
        }
    }
}
