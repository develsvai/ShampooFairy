using UnityEngine;
using UnityEngine.Rendering;

namespace ShampooFairy.Mvp
{
    // One visual per travelling bubble. The same pearls spiral around the core and
    // scatter on impact. All meshes and materials remain owned by MvpVisuals.
    internal sealed class MvpBubbleFx : System.IDisposable
    {
        private const float WaveRadius = MvpGrid.BombRadiusCells * MvpGrid.InfectionCellSize;
        private const float Duration = .82f;
        private readonly Transform root;
        private readonly Transform core;
        private readonly Transform[] drops = new Transform[16];
        private readonly TrailRenderer trail;
        private readonly LineRenderer ripple, wave;
        private float elapsed;
        internal Vector3 Position => root.position;
        internal float WaveSize => wave.enabled ? wave.transform.localScale.x : 0;

        public MvpBubbleFx(Transform parent, MvpVisuals art)
        {
            root = new GameObject("Virus bubble").transform;
            root.SetParent(parent, false);
            root.gameObject.SetActive(false);
            var tint = new MaterialPropertyBlock();
            Transform Pearl(Color color)
            {
                var pearl = art.Bubble(root, 1);
                tint.SetColor("_Tint", color);
                pearl.GetComponent<MeshRenderer>().SetPropertyBlock(tint);
                return pearl;
            }

            var pink = new Color(1f, .52f, .94f);
            core = Pearl(new Color(.48f, .05f, .82f));
            for (int i = 0; i < drops.Length; i++)
                drops[i] = Pearl(i % 3 == 0 ? pink : MvpVisuals.Violet);

            trail = root.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = art.Mat(pink);
            trail.generateLightingData = true;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.time = .12f;
            trail.minVertexDistance = .045f;
            trail.startWidth = .085f;
            trail.endWidth = 0;
            trail.emitting = false;
            ripple = art.Ring("Splash", root, 1, pink).GetComponent<LineRenderer>();
            wave = art.Ring("Spread", root, 1, MvpVisuals.Violet).GetComponent<LineRenderer>();
            ripple.enabled = wave.enabled = false;
        }

        public void Move(Vector3 position, float age)
        {
            root.position = position;
            if (!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
                trail.Clear();
                trail.emitting = true;
            }

            float pulse = .012f * Mathf.Sin(age * 19);
            core.localScale = new Vector3(.29f + pulse, .29f - pulse, .29f + pulse);
            // Two tapering curls orbit in a tilted plane.
            for (int i = 0; i < drops.Length; i++)
            {
                float t = (i % 8) / 7f;
                float angle = age * 12 - t * 2.2f + (i / 8) * Mathf.PI;
                float r = .17f + .025f * Mathf.Sin(age * 10 + t * 4);
                float y = Mathf.Sin(angle) * r;
                drops[i].localPosition = new Vector3(Mathf.Cos(angle) * r, .8f * y, .6f * y);
                drops[i].localScale = Vector3.one * Mathf.Lerp(.068f, .014f, t);
            }
        }

        public void Burst(Vector3 impact)
        {
            root.position = impact;
            root.gameObject.SetActive(true);
            trail.emitting = false;
            core.gameObject.SetActive(false);
            // Even a hit above the ground spreads across the floor.
            ripple.transform.localPosition = wave.transform.localPosition = Vector3.up * (.10f - impact.y);
            ripple.enabled = wave.enabled = true;
            Tick(0);
        }

        public bool Tick(float dt)
        {
            elapsed += dt;
            if (elapsed >= Duration)
            {
                Dispose();
                return true;
            }

            float spread = elapsed / Duration;
            wave.transform.localScale = Vector3.one * Mathf.Lerp(.15f, WaveRadius, spread * (2 - spread));
            wave.startWidth = wave.endWidth = .115f * (1 - spread * spread);
            float splash = elapsed / .32f;
            if (splash >= 1) ripple.enabled = false;
            else
            {
                ripple.transform.localScale = Vector3.one * (.1f + 1.65f * splash);
                ripple.startWidth = ripple.endWidth = .09f * (1 - splash);
            }

            for (int i = 0; i < drops.Length; i++)
            {
                var drop = drops[i];
                if (!drop.gameObject.activeSelf) continue;
                float t = elapsed / (.38f + .06f * (i % 6));
                if (t >= 1) { drop.gameObject.SetActive(false); continue; }
                float angle = i * 2.4f;
                float r = .08f + (.68f + .36f * (i % 5)) * t;
                float height = (.4f + .18f * (i % 4)) * 4 * t * (1 - t);
                drop.localPosition = new Vector3(Mathf.Cos(angle) * r,
                    height + (.08f - root.position.y) * t, Mathf.Sin(angle) * r);
                float size = (.08f + .025f * (i % 3)) * (1 - t * t);
                drop.localScale = new Vector3(size, size * (1 + Mathf.Abs(2 * t - 1)), size);
            }
            return false;
        }

        public void Dispose()
        {
            if (!root) return;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
