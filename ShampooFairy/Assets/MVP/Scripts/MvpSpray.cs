using UnityEngine;
using UnityEngine.Rendering;

namespace ShampooFairy.Mvp
{
    // A single pressure stream opens into a continuous sheet of water.
    public sealed class MvpSpray
    {
        private const int Columns = 33, Rows = 41;
        public readonly Vector3[] Contacts = new Vector3[Columns];
        private readonly GameObject root;
        internal bool Visible => root && root.activeSelf;
        internal Vector3 Origin { get; private set; }
        private readonly Mesh sheet;
        private readonly Material water;
        // The surface and every particle share a single dynamic mesh and draw call.
        private const int Body = Columns * Rows, Plumes = 24, Drops = 540;
        private const int Points = Body + (Plumes + Drops) * 4;
        private readonly Vector3[] vertices = new Vector3[Points];
        private readonly Vector4[] uv = new Vector4[Points];

        public MvpSpray(Transform parent, MvpVisuals art)
        {
            root = new GameObject("Shampoo spray");
            root.transform.SetParent(parent, true);
            root.SetActive(false);
            water = art.Stream;
            sheet = new Mesh { name = "Hose spray" };
            sheet.MarkDynamic();
            var indices = new int[((Rows - 1) * (Columns - 1) + Plumes + Drops) * 6];
            int index = 0;
            for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++)
            {
                int a = row * Columns + col;
                uv[a] = new Vector2(row / (Rows - 1f), 2f * col / (Columns - 1) - 1);
                if (row == Rows - 1 || col == Columns - 1) continue;
                indices[index++] = a;
                indices[index++] = a + Columns;
                indices[index++] = a + 1;
                indices[index++] = a + 1;
                indices[index++] = a + Columns;
                indices[index++] = a + Columns + 1;
            }
            for (int a = Body; a < Points; a += 4)
            {
                indices[index++] = a; indices[index++] = a + 2; indices[index++] = a + 1;
                indices[index++] = a + 1; indices[index++] = a + 2; indices[index++] = a + 3;
            }
            sheet.vertices = vertices;
            sheet.SetUVs(0, uv);
            sheet.triangles = indices;
            root.AddComponent<MeshFilter>().sharedMesh = sheet;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = water;
        }

        public void Dispose() => Object.Destroy(sheet);

        public void Hide()
        {
            if (root && root.activeSelf) root.SetActive(false);
        }

        public void Show(Transform eye, Transform view, float range, float strength, float clock, bool local)
        {
            var right = eye.right;
            var forward = eye.forward;
            var up = eye.up;
            float reach = 0;
            foreach (var hit in Contacts) reach = Mathf.Max(reach, Vector3.Distance(eye.position, hit));
            if (reach < .09f) { Hide(); return; }
            if (!root.activeSelf) root.SetActive(true);

            float neck = Mathf.Min(.18f, reach * .33f);
            var start = local ? eye.position + (forward + .12f * right - .94f * up) * neck
                              : eye.position + forward * .10f - Vector3.up * .08f;
            Origin = start;
            float nozzle = neck * .27f * Mathf.Lerp(.78f, 1f, strength);
            // Keep the flow phase continuous when the aim crosses a nearby object.
            float flow = clock * 2.05f;
            water.SetFloat("_Flow", flow);

            // Closely spaced rows near the eye preserve the round throat. All columns start
            // here, flare gradually, and stop at their own first contact across the fan.
            for (int col = 0; col < Columns; col++)
            {
                var hit = Contacts[col];
                float distance = Vector3.Distance(eye.position, hit);
                float side = 2f * col / (Columns - 1) - 1;
                var center = eye.position + forward * distance;
                float lift = Mathf.Min(.078f, .022f * distance);
                float flutter = Mathf.Min(1f, distance / 2.8f);
                for (int row = 0; row < Rows; row++)
                {
                    float u = row / (Rows - 1f);
                    float t = Mathf.Min(1f, u * u * reach / Mathf.Max(.001f, distance));
                    float pulse = (t - flow) * 21f;
                    // One thick apron of water, opening almost immediately into a cascade.
                    float flare = Mathf.SmoothStep(.62f, 1, t * 4f);
                    var surface = Vector3.Lerp(start, center, t) + (hit - center) * (t * flare);
                    float ripple = .062f * Mathf.Sin(pulse * .72f + side * 7) + .038f * Mathf.Sin(pulse * 1.8f + side * 12);
                    surface += right * (nozzle * side * (1 - t) + t * (1 - t) * side * ripple * distance);
                    float swell = 4f * t * (1 - t);
                    float folds = .027f * Mathf.Sin(side * 15 + pulse * .23f)
                        + .009f * Mathf.Cos(side * 30 - pulse * .44f);
                    surface += swell * (Vector3.up * lift + flutter *
                        (right * (.018f * Mathf.Sin(pulse + side * 3)) +
                         up * (folds + .018f * Mathf.Sin(pulse * .75f + side * 5) - .048f * side * side)));
                    vertices[row * Columns + col] = surface;
                }
            }

            var vx = view.right;
            var vy = view.up;
            // Spray shed from the edges and a ballistic cloud at the actual impact.
            // Use stable phases so the droplets travel continuously as the player turns.
            for (int i = 0; i < Plumes + Drops; i++)
            {
                float seed = Random01(3 * i);
                float phase = Random01(3 * i + 1);
                float spin = Random01(3 * i + 2) * (Mathf.PI * 2);
                float age = Mathf.Repeat(clock * (2.2f + 1.25f * phase) + seed, 1);
                float envelope = Mathf.Sin(Mathf.PI * age);
                if (i >= Plumes && i % 2 == 0)
                {
                    float side = (i % 4 == 0 ? -1 : 1) * (1 - seed * seed * .87f);
                    float row = Mathf.Sqrt(age) * (Rows - 1);
                    int a = Mathf.Min((int)row, Rows - 2) * Columns +
                        Mathf.RoundToInt((side + 1) * .5f * (Columns - 1));
                    var d = vertices[a + Columns] - vertices[a];
                    var center = vertices[a] + d * (row % 1);
                    float drift = Mathf.Min(reach, 4f) * age * envelope;
                    center += drift * (right * (side * phase * .25f) + up * (.11f * Mathf.Sin(spin) - .034f * age));
                    var axis = Vector3.ProjectOnPlane(d, view.forward).normalized;
                    float r = Mathf.Min(.009f, reach * .004f) * (.18f + phase * phase) * envelope;
                    Quad(i, center, Vector3.Cross(axis, view.forward) * r, axis * r * (1.8f + 4 * seed), 1, .84f);
                    continue;
                }

                int col = i < Plumes ? Mathf.RoundToInt((Columns - 1) * (i + .5f) / Plumes)
                                       : Mathf.FloorToInt(phase * Columns);
                var hit = Contacts[col];
                float distance = Vector3.Distance(eye.position, hit);
                float radius = Mathf.Min(.48f, distance * .18f) * strength;
                if (distance >= range - .001f && hit.y > .075f) radius = 0;
                var normal = hit.y <= .075f ? Vector3.up : -forward;
                if (i < Plumes)
                {
                    float width = radius * (.6f + .64f * seed);
                    float h = width * (.3f + .28f * phase);
                    Quad(i, hit + normal * (.72f * h) - forward * .045f,
                        vx * width, vy * h, 2 + age, envelope * .8f);
                    continue;
                }

                var radial = right * Mathf.Cos(spin) + Vector3.Cross(normal, right) * Mathf.Sin(spin);
                float height = .12f + .9f * seed * seed;
                var pos = hit + radius * (radial * age * 1.3f + normal * (4 * age * (1 - age) * height));
                var velocity = Vector3.ProjectOnPlane(radial + normal * (4 * (1 - 2 * age) * height), view.forward).normalized;
                float size = radius * (.009f + .028f * phase * phase) * envelope;
                Quad(i, pos, Vector3.Cross(velocity, view.forward) * size, velocity * (size * (1 + 2 * seed)), 1, .96f);
            }
            sheet.vertices = vertices;
            sheet.SetUVs(0, uv);
            sheet.RecalculateBounds();
        }

        private static float Random01(int index)
        {
            uint bits = unchecked(747796405u * (uint)index + 2891336453u);
            uint mixed = unchecked(((bits >> (int)((bits >> 28) + 4)) ^ bits) * 277803737u);
            return ((mixed ^ (mixed >> 22)) & 65535) * (1f / 65536f);
        }

        private void Quad(int index, Vector3 center, Vector3 x, Vector3 y, float kind, float alpha)
        {
            int v = Body + 4 * index;
            vertices[v] = center - x - y;
            vertices[v + 1] = center + x - y;
            vertices[v + 2] = center - x + y;
            vertices[v + 3] = center + x + y;
            uv[v] = new Vector4(0, 0, kind, alpha);
            uv[v + 1] = new Vector4(1, 0, kind, alpha);
            uv[v + 2] = new Vector4(0, 1, kind, alpha);
            uv[v + 3] = new Vector4(1, 1, kind, alpha);
        }
    }
}
