using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static ShampooFairy.Mvp.MvpGrid;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp
{
    // Surface tiles span four patch centres. A patch participates in four tiles, so
    // a single wash can change the outline on both sides of a chunk boundary.
    internal sealed class MvpSlime
    {
        const int Chunk = 12;
        const int Columns = InfectionWidth / Chunk + 1, Rows = InfectionDepth / Chunk + 1;
        const float Size = InfectionCellSize, Top = .068f;
        readonly Transform parent;
        readonly Mesh[] meshes = new Mesh[Columns * Rows];
        readonly bool[] dirty = new bool[Columns * Rows];
        readonly byte[] density = new byte[InfectionWidth * InfectionDepth];
        readonly Texture2D levels = new Texture2D(InfectionWidth, InfectionDepth, TextureFormat.R8, false, true)
            { name = "Slime depth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        readonly Material material = new Material(Resources.Load<Shader>("ManorSlime"));
        readonly List<Vector3> points = new(), normals = new();
        readonly List<Vector2> detail = new();
        readonly List<int> triangles = new();

        public MvpSlime(Transform parent)
        {
            this.parent = parent;
            material.SetTexture("_Levels", levels);
            material.SetVector("_MapScale", new Vector4(1 / (Size * InfectionWidth), 1 / (Size * InfectionDepth), 0, 0));
        }

        public void Dispose()
        {
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(levels);
        }

        public void Refresh(MvpGrid grid)
        {
            if (!grid.Dirty) return;
            for (int i = 0; i < density.Length; i++)
            {
                byte value = (byte)(grid.InfectionLevel[i] * 127);
                if ((value == 0) != (density[i] == 0))
                {
                    int x = i % InfectionWidth, z = i / InfectionWidth;
                    for (int row = z / Chunk; row <= (z + 1) / Chunk; row++)
                    for (int col = x / Chunk; col <= (x + 1) / Chunk; col++)
                        dirty[row * Columns + col] = true;
                }
                density[i] = value;
            }
            // Deepening an existing patch changes pigment only.
            levels.SetPixelData(density, 0);
            levels.Apply(false);
            for (int c = 0; c < dirty.Length; c++)
            {
                if (!dirty[c]) continue;
                Rebuild(c, c % Columns * Chunk, c / Columns * Chunk);
                dirty[c] = false;
            }
            grid.Dirty = false;
        }

        bool Wet(int x, int z) => (uint)x < InfectionWidth && (uint)z < InfectionDepth &&
            density[z * InfectionWidth + x] != 0;

        void Rebuild(int chunk, int startX, int startZ)
        {
            points.Clear();
            normals.Clear();
            detail.Clear();
            triangles.Clear();
            for (int z = startZ; z < startZ + Chunk && z <= InfectionDepth; z++)
            for (int x = startX; x < startX + Chunk && x <= InfectionWidth; x++)
            {
                int mask = (Wet(x-1, z-1) ? 1 : 0) | (Wet(x, z-1) ? 2 : 0) |
                           (Wet(x, z) ? 4 : 0) | (Wet(x-1, z) ? 8 : 0);
                if (mask == 0) continue;
                var centre = new Vector3(x * Size - HalfWidth, 0, z * Size - HalfDepth);
                Tile(centre, mask);
                if ((mask & 4) != 0) Bubbles(z * InfectionWidth + x);
            }
            var mesh = meshes[chunk];
            if (!mesh && points.Count == 0) return;
            if (!mesh)
            {
                mesh = meshes[chunk] = new Mesh { name = "Live contamination", indexFormat = IndexFormat.UInt32 };
                mesh.MarkDynamic();
                var patch = new GameObject("Slime pool");
                patch.transform.SetParent(parent, false);
                patch.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = patch.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            mesh.Clear();
            if (points.Count == 0) return;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, detail);
            mesh.SetTriangles(triangles, 0);
            // Allow for the small horizontal warp and bubble motion in the shader.
            var bounds = mesh.bounds;
            bounds.Expand(.22f);
            mesh.bounds = bounds;
        }

        int Vertex(Vector3 p, Vector3 normal, Vector2 uv = default)
        {
            points.Add(p);
            normals.Add(normal);
            detail.Add(uv);
            return points.Count - 1;
        }

        void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        void Quad(int a, int b, int c, int d)
        {
            Triangle(a,b,c);
            Triangle(a,c,d);
        }

        // Rotate each of the 16 marching-squares cases to a straight bank, a
        // convex lobe or a concave inlet. Diagonal spots stay separate.
        static readonly Vector3[] Axes = { Vector3.right, Vector3.forward, Vector3.left, Vector3.back };
        void Tile(Vector3 centre, int mask)
        {
            if (mask == 15)
            {
                var p = centre + Top * Vector3.up - Size * .5f * (Vector3.right + Vector3.forward);
                Quad(Vertex(p, Vector3.up), Vertex(p + Size * Vector3.forward, Vector3.up),
                     Vertex(p + Size * (Vector3.right + Vector3.forward), Vector3.up),
                     Vertex(p + Size * Vector3.right, Vector3.up));
                return;
            }
            for (int i = 0; i < 4; i++)
            {
                int bits = ((mask | mask << 4) >> i) & 15;
                if (bits != 1 && bits != 3 && bits != 5 && bits != 11) continue;
                Vector3 x = Axes[i], z = Axes[(i+1) % 4];
                Bank(centre - Size * .5f * (x + z), x, z, bits);
            }
        }

        // Quarter ellipse from the dark foot up to the broad, nearly flat pool.
        const int Steps = 12, Rings = 4;
        static readonly Vector2[] Arc = MakeArc(Steps, Mathf.PI * .5f);
        static readonly Vector2[] Profile = MakeArc(Rings, Mathf.PI * .5f);
        static Vector2[] MakeArc(int steps, float span)
        {
            var arc = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
                arc[i] = new Vector2(Mathf.Sin(i * span / steps), Mathf.Cos(i * span / steps));
            return arc;
        }

        void Bank(Vector3 p, Vector3 x, Vector3 z, int bits)
        {
            int hub = Vertex(p + Top * Vector3.up, Vector3.up);
            int last = bits == 11 ? Vertex(points[hub] + Size * z, Vector3.up) : -1;
            int foot = -1;
            for (int step = 0; step <= Steps; step++)
            {
                Vector3 outwards, edge;
                var arc = Arc[step];
                if (bits == 3)
                {
                    outwards = z;
                    edge = p + Size * (x * (step / (float)Steps) + .5f * z);
                }
                else if (bits == 11)
                {
                    outwards = arc.y * x + arc.x * z;
                    edge = p + Size * (x + z - .5f * outwards);
                }
                else
                {
                    outwards = arc.x * x + arc.y * z;
                    edge = p + Size * .5f * outwards;
                }
                // A short fading strip seats the wet edge on the wood, including
                // regions in shadow where there is no direct light.
                int outside = Vertex(edge + .066f * outwards + .001f * Vector3.up,
                    Vector3.up, new Vector2(-1, 0));
                int inside = Vertex(edge + .001f * Vector3.up, Vector3.up, new Vector2(-1, .66f));
                if (step > 0) Quad(foot, foot-1, outside, inside);
                foot = inside;
                for (int r = 0; r <= Rings; r++)
                {
                    var a = Profile[r];
                    var v = edge - .127f * (1 - a.y) * outwards + (.002f + (Top - .002f) * a.x) * Vector3.up;
                    int k = Vertex(v, (.53f * a.y * outwards + a.x * Vector3.up).normalized);
                    const int stride = 2 + Rings + 1; // Shadow pair and profile
                    if (r > 0 && step > 0) Quad(k-stride, k-stride-1, k-1, k);
                }
                int inner = points.Count - 1;
                if (last >= 0) Triangle(hub, last, inner);
                last = inner;
            }
            if (bits == 3 || bits == 11) Triangle(hub, last, Vertex(points[hub] + Size * x, Vector3.up));

            if (bits == 1 || bits == 5)
            {
                uint seed = unchecked((uint)(InfectionCell(p) + 1) * 2654435761u);
                float radius = .019f + Sample(ref seed) * .022f;
                var bead = p + (Size * .5f + .07f) * (x + z).normalized + Vector3.up * .001f;
                Dome(bead, radius, .15f, true);
                if (Sample(ref seed) < .56f) Dome(bead + .043f * (x - z), .015f, .6f, true);
            }
        }

        // Stable per-cell variation on both LAN peers, independent of gameplay RNG.
        static float Sample(ref uint state)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (state >> 8) * (1f / 16777216f);
        }

        void Bubbles(int patch)
        {
            uint seed = unchecked((uint)(patch + 1) * 2654435761u);
            if (Sample(ref seed) > .66f) return;
            var p = InfectionCenter(patch) + new Vector3((Sample(ref seed) - .5f) * .32f, Top,
                (Sample(ref seed) - .5f) * .32f);
            float radius = .036f + Sample(ref seed) * .077f;
            Dome(p, radius, Sample(ref seed));
            if (Sample(ref seed) > .34f)
            {
                var d = Circle[(int)(Sample(ref seed) * Sides)];
                Dome(p + new Vector3(d.x, 0, d.y) * radius * 1.37f, radius * .38f, Sample(ref seed));
                if (radius > .073f)
                    Dome(p + new Vector3(d.x + .57f * d.y, 0, d.y - .57f * d.x) * radius * 1.19f,
                        radius * .19f, Sample(ref seed));
            }
        }

        const int Sides = 16;
        static readonly Vector2[] Circle = MakeArc(Sides, 2 * Mathf.PI);
        void Dome(Vector3 p, float radius, float phase, bool bead = false)
        {
            var uv = new Vector2(bead ? 2 : 1, phase);
            int apex = Vertex(p + Vector3.up * radius, Vector3.up, uv);
            // Curl the dome back into the pool. The last loop dips just below
            // the surface to hide the intersection while the shader ripples.
            int loops = bead ? Rings : Rings + 1;
            int sides = radius < .024f ? Sides / 2 : Sides;
            for (int r = 1; r <= loops; r++)
            for (int i = 0; i < sides; i++)
            {
                var d = Circle[i * Sides / sides];
                var a = Profile[Mathf.Min(r, Rings)];
                var radial = new Vector3(d.x, 0, d.y);
                var n = a.x * radial + a.y * Vector3.up;
                var v = p + radius * n;
                if (r == Rings) v = p + radius * (radial + Vector3.up * (bead ? 0 : .09f));
                if (r > Rings)
                {
                    v = p + 1.34f * radius * radial - .005f * Vector3.up;
                    n = Vector3.up;
                }
                int k = Vertex(v, n, uv);
                int next = i == sides - 1 ? k + 1 - sides : k + 1;
                if (r == 1) Triangle(apex, k, next);
                else Quad(k-sides, k, next, next-sides);
            }
        }
    }
}
