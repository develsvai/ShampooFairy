using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp
{
    // Shared low-poly models. Each rigid part uses one mesh, with its colours sampled from a palette.
    public sealed class MvpVisuals
    {
        public static readonly Color Mint = new Color(.18f, .95f, .76f);
        public static readonly Color Violet = new Color(.75f, .36f, 1f);
        public static readonly Color Coral = new Color(1f, .4f, .32f);
        public static readonly Color[] FairyColors = { Mint, new Color(.38f, .68f, 1f), new Color(1f, .67f, .21f), new Color(1f, .61f, .83f) };

        private const int Ink = 0, Cream = 1, Blush = 2, Rose = 3, Gold = 4, Yellow = 5,
            Mauve = 7, Lilac = 8, Plum = 9, Foam = 11, Teal = 12, Ice = 14, Role = 16;
        private readonly MvpSettings settings;
        private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private readonly Texture2D palette;
        private readonly Material porcelain;
        public readonly Material Stream;
        internal readonly VirusArtwork VirusProps = new VirusArtwork();
        private readonly Material[] suds;
        private readonly List<(Transform model, Transform left, Transform right, MeshFilter echo, float phase)> characters = new();
        private readonly Mesh[] echoFrames = new Mesh[8];

        public MvpVisuals(MvpSettings settings)
        {
            this.settings = settings;
            palette = new Texture2D(32, 1, TextureFormat.RGBA32, false)
            { name = "Bubble Manor colours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var colors = new string[] { "20152F", "FFF7EA", "FFB1C0", "FF4884", "FFAE2C", "FFF36B", "432363",
                "A44ACD", "FCA6FF", "7129A1", "D953D3", "FFFFFF", "047671", "FF4539", "A4FDFF", "8C3AC1" };
            for (var i = 0; i < colors.Length; i++)
            {
                ColorUtility.TryParseHtmlString("#" + colors[i], out var c);
                palette.SetPixel(i, 0, c);
            }
            for (var i = 0; i < FairyColors.Length; i++) palette.SetPixel(Role + i, 0, FairyColors[i]);
            palette.Apply(false, true);
            porcelain = new Material(Mat(Color.white)) { name = "Bubble Manor porcelain" };
            porcelain.SetTexture("_BaseMap", palette);
            porcelain.SetFloat("_Smoothness", .2f);
            var liquid = Resources.Load<Shader>("ManorLiquid");
            Stream = new Material(Resources.Load<Shader>("ManorSpray"));
            Stream.SetTexture("_Cascade", Resources.Load<Texture2D>("Vinish/Waterfall"));
            Stream.SetTexture("_Splash", Resources.Load<Texture2D>("Vinish/Splash"));
            Stream.SetTexture("_Suds", Resources.Load<Texture2D>("LensSuds"));
            suds = System.Array.ConvertAll(new[] { Mint, Color.white, new Color(.55f, .94f, 1f),
                new Color(.82f, 1f, .9f) }, tint =>
            {
                var mat = new Material(liquid);
                mat.SetColor("_Tint", tint);
                return mat;
            });
        }

        public Material Mat(Color color)
        {
            if (materials.TryGetValue(color, out var mat)) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", .24f);
            materials.Add(color, mat);
            return mat;
        }

        public Transform Ring(string name, Transform parent, float radius, Color color, float y = .08f, float width = .1f)
        {
            var ring = Child(parent, name);
            ring.localPosition = Vector3.up * y;
            var line = ring.gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.generateLightingData = true;
            line.positionCount = 48;
            line.startWidth = line.endWidth = width;
            line.sharedMaterial = Mat(color);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            for (var i = 0; i < line.positionCount; i++)
            {
                var a = i * Mathf.PI * 2f / line.positionCount;
                line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius));
            }
            return ring;
        }

        private static Transform Child(Transform parent, string name)
        {
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            return part;
        }

        private Mesh Shared(string key, System.Action<Geometry> sculpt)
        {
            if (meshes.TryGetValue(key, out var mesh)) return mesh;
            var model = new Geometry();
            sculpt(model);
            mesh = new Mesh { name = key };
            model.Upload(mesh);
            meshes.Add(key, mesh);
            return mesh;
        }

        public Transform Bubble(Transform parent, int tint)
        {
            var bubble = Child(parent, "Foam");
            bubble.gameObject.AddComponent<MeshFilter>().sharedMesh =
                Shared("Foam drop", g => g.Oval(Foam, 0, 0, 0, .5f, .5f, .5f, slices: 16));
            var renderer = bubble.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = suds[tint];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return bubble;
        }

        private Transform Part(Transform parent, string name, Mesh mesh)
        {
            var part = Child(parent, name);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = porcelain;
            return part;
        }

        // Locally +Z is the direction of motion. Keep faces readable at player eye height.
        public Transform Bottle(Transform parent, int role)
        {
            var root = Child(parent, "Fairy");
            var tint = Role + role;
            var cat = Part(root, "Cat", Shared("Fairy " + role, g =>
            {
                g.Outlined(tint, 0, .67f, 0, .35f, .42f, .31f);
                g.Oval(Cream, 0, .7f, .18f, .28f, .34f, .18f);
                g.Oval(Cream, -.24f, .48f, -.31f, .1f, .1f, .4f, 0, 35);
                g.Oval(Blush, -.24f, .67f, -.59f, .14f, .13f, .13f);
                for (int side = -1; side <= 1; side += 2)
                {
                    g.Oval(Cream, side * .19f, .35f, .04f, .135f, .17f, .16f);
                    g.Oval(Cream, side * .36f, .73f, .12f, .13f, .21f, .135f, side * 44);
                    g.Oval(tint, side * .17f, .9f, .33f, .22f, .185f, .11f, side * 20);
                }
                g.Oval(Gold, 0, .9f, .41f, .12f, .115f, .09f);
                g.Pose(0, 1.33f, .09f, -5);
                g.Outlined(Cream, 0, 0, 0, .62f, .53f, .52f);
                for (int side = -1; side <= 1; side += 2)
                {
                    g.Outlined(Cream, side * .42f, .37f, 0, .205f, .36f, .16f, -side * 20, .7f);
                    g.Oval(Blush, side * .44f, .43f, .093f, .132f, .221f, .09f, -side * 20, 0, .72f);
                    g.Oval(Ink, side * .235f, .02f, .462f, .116f, .162f, .071f);
                    g.Oval(Foam, side * .235f - .027f, .086f, .524f, .04f, .05f, .02f);
                    g.Oval(Blush, side * .37f, -.12f, .388f, .109f, .054f, .041f);
                    g.Oval(Ink, side * .04f, -.132f, .503f, .052f, .017f, .012f, -side * 23);
                    for (var n = 0; n < 2; n++)
                        g.Oval(Ink, side * .56f, -.11f - n * .079f, .19f, .15f, .014f, .013f, side * (8 - n * 28));
                }
                g.Oval(Rose, 0, -.078f, .515f, .056f, .044f, .024f);
                // A different coloured flower identifies the class from above.
                for (var n = 0; n < 5; n++)
                {
                    var a = n * 2 * Mathf.PI / 5;
                    g.Oval(tint, .4f + Mathf.Cos(a) * .12f, .325f + Mathf.Sin(a) * .12f, .325f, .1f, .1f, .082f);
                }
                g.Oval(Gold, .4f, .325f, .386f, .08f, .08f, .06f);
            }));
            Transform Wing(int side)
            {
                var wing = Part(cat, "Wing", Shared("Wing " + role, g =>
                {
                    g.Outlined(tint, .39f, .14f, 0, .56f, .25f, .088f, 27);
                    g.Outlined(tint, .32f, -.125f, 0, .39f, .195f, .073f, -19);
                    g.Oval(Foam, .38f, .14f, -.045f, .46f, .176f, .056f, 27);
                    g.Oval(Foam, .31f, -.125f, -.041f, .29f, .12f, .047f, -19);
                    g.Oval(Foam, .76f, .32f, .055f, .074f, .06f, .035f);
                }));
                wing.localScale = new Vector3(side, 1, 1);
                wing.localPosition = new Vector3(side * .22f, .87f, -.22f);
                return wing;
            }
            characters.Add((cat, Wing(-1), Wing(1), null, characters.Count * 2.35f));
            return root;
        }

        // Prefabs are visual children. Movement, targeting and collection stay on the gameplay roots.
        private static Transform Model(GameObject prefab, Transform parent)
        {
            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = prefab.name;
            foreach (var collider in instance.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            return instance.transform;
        }

        public Transform Virus(Transform parent, bool bug)
        {
            var root = Child(parent, bug ? "Infection" : "Virus");
            var model = Model(bug ? settings.fuzzy : settings.phantom, root);
            // Imported faces look down -Z, actors and bugs move along +Z.
            model.localRotation = Quaternion.Euler(0, 180, 0);
            var echo = bug ? CreateEcho(model) : null;
            characters.Add((model, null, null, echo, characters.Count * 2.35f));
            return root;
        }

        // Three offset pulses share eight tiny 3D frames across the entire swarm.
        private MeshFilter CreateEcho(Transform model)
        {
            if (!echoFrames[0])
            {
                float[] widths = { .07f, .14f, .21f, .25f, .19f, .13f, .08f, .04f };
                for (int frame = 0; frame < echoFrames.Length; frame++)
                {
                    echoFrames[frame] = Shared("Glitch " + frame, g =>
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            int tick = (frame + 3 * i) % 8;
                            float angle = (i * 120 + tick * 3) * Mathf.Deg2Rad;
                            float distance = 1.02f + tick * .062f;
                            var point = new Vector3(Mathf.Cos(angle) * distance, .88f + tick * .103f,
                                Mathf.Sin(angle) * distance);
                            float w = widths[tick] * (i == 2 ? .72f : 1f);
                            g.Pixel(point, w, Mauve);
                            if (tick >= 2 && tick <= 4)
                                g.Pixel(point + new Vector3(-w, w, 0), w * .34f, Lilac);
                        }
                    });
                }
            }
            var part = Part(model, "Glitch", echoFrames[0]);
            part.localScale = Vector3.one * .39f;
            part.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return part.GetComponent<MeshFilter>();
        }

        public void AnimateCharacters(float elapsed)
        {
            for (var i = characters.Count - 1; i >= 0; i--)
            {
                var (model, left, right, echo, phase) = characters[i];
                if (!model) { characters.RemoveAt(i); continue; }
                if (left)
                {
                    var flap = 22 + Mathf.Sin(elapsed * 13 + phase) * 30;
                    left.localRotation = Quaternion.Euler(-31, -flap, 0);
                    right.localRotation = Quaternion.Euler(-31, flap, 0);
                    model.localPosition = Vector3.up * (.13f + Mathf.Sin(elapsed * 4 + phase) * .083f);
                }
                else
                {
                    var wave = Mathf.Sin(elapsed * 7 + phase);
                    model.localRotation = Quaternion.Euler(0, 180, wave * 4);
                    model.localPosition = Vector3.up * (wave * .035f);
                    if (echo)
                    {
                        var frame = echoFrames[Mathf.FloorToInt(elapsed * 12 + phase) % 8];
                        if (echo.sharedMesh != frame) echo.sharedMesh = frame;
                    }
                }
            }
        }

        public void BuildPortal(MvpMatch.Portal p)
        {
            p.Halo = Part(p.Root.transform, "Sigil", null);
            // The entrance faces the viewer and hides at point-blank range, including
            // this frozen aperture. Its floor ring remains visible from within.
            p.Entrance = Part(p.Root.transform, "Entrance", Shared("Paused portal", g =>
            {
                g.Oval(Ink, 0, 1.46f, 0, 1.23f, 1.23f, .20f);
                g.Pose(0, 1.46f, 0, -90);
                g.Hoop(Role + 1, 0, 1.18f, .14f);
                g.Hoop(Ice, .11f, 1.16f, .068f);
                g.Oval(Ice, -.31f, .22f, 0, .16f, .08f, .65f);
                g.Oval(Ice, .31f, .22f, 0, .16f, .08f, .65f);
            }));
            p.Entrance.localScale = Vector3.one * .8f;
            p.OpenModel = Model(settings.portalActive, p.Entrance).gameObject;
            p.ClosedModel = Model(settings.portalInactive, p.Entrance).gameObject;
            UpdatePortalVisual(p);
        }

        public void UpdatePortalVisual(MvpMatch.Portal p)
        {
            bool paused = p.PauseRemaining > 0 && !p.Sealed;
            p.Entrance.GetComponent<MeshRenderer>().enabled = paused;
            p.OpenModel.SetActive(p.Producing);
            p.ClosedModel.SetActive(!p.Sealed && !p.Active);
            var accent = p.Sealed || paused ? Ice : p.Active ? Lilac : Yellow;
            var rim = p.Sealed ? Teal : paused ? Role + 1 : p.Active ? Plum : Gold;
            p.Halo.GetComponent<MeshFilter>().sharedMesh = Shared("Sigil " + rim, g =>
            {
                if (p.Sealed)
                {
                    g.Oval(Ink, 0, .2f, 0, 1.19f, .095f, 1.19f);
                    g.Hoop(rim, .27f, 1.045f, .145f);
                    g.Hoop(accent, .34f, 1.035f, .066f);
                    g.Pose(0, .345f, 0, -90);
                    g.Oval(accent, 0, 0, 0, .144f, .86f, .07f, 45);
                    g.Oval(accent, 0, 0, 0, .144f, .86f, .07f, -45);
                    return;
                }
                g.Hoop(rim, .26f, 1.45f, .075f);
                g.Hoop(accent, .30f, 1.45f, .042f);
                for (var i = 0; i < 6; i++)
                {
                    var a = i * Mathf.PI / 3;
                    var h = p.Active ? .42f + .15f * (i % 3) : .31f;
                    g.Oval(accent, Mathf.Cos(a) * 1.55f, h, Mathf.Sin(a) * 1.55f, .065f, .1f, .065f);
                }
            });
            p.Halo.localRotation = Quaternion.identity;
        }

        public void AnimatePortal(MvpMatch.Portal p, float elapsed)
        {
            if (p.Sealed || p.PauseRemaining > 0) return;
            p.Halo.localRotation = Quaternion.Euler(0, elapsed * (p.Active ? 41 : 12), 0);
        }

        public void BuildPickup(MvpMatch.Pickup p)
        {
            p.Bottle = Model(p.Virus ? settings.poisonVial : settings.shampoo, p.Root.transform);
            p.Bottle.localScale = Vector3.one * 1.2f;
            var tint = p.Virus ? Lilac : Role;
            Part(p.Root.transform, "Refill marker", Shared("Refill " + tint,
                g => g.Hoop(tint, .40f, .70f, .052f)));
            AnimatePickup(p, 0);
        }

        public void AnimatePickup(MvpMatch.Pickup p, float elapsed)
        {
            p.Bottle.localPosition = Vector3.up * (.62f + .16f * Mathf.Sin(elapsed * 3 + p.Position.z));
            p.Bottle.localRotation = Quaternion.Euler(0, Mathf.Sin(elapsed * 2 + p.Position.x) * 14, 0);
        }

        // Discard references to the previous cast before spawning a new round.
        public void BeginRound() => characters.Clear();

        public void Dispose()
        {
            VirusProps.Dispose();
            foreach (var mat in materials.Values) if (mat) Object.Destroy(mat);
            foreach (var mesh in meshes.Values) if (mesh) Object.Destroy(mesh);
            Object.Destroy(porcelain);
            Object.Destroy(Stream);
            foreach (var mat in suds) Object.Destroy(mat);
            Object.Destroy(palette);
            materials.Clear();
            meshes.Clear();
            characters.Clear();
        }

        private sealed class Geometry
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector2> uv = new();
            private readonly List<int> indices = new();
            private Vector3 pivot;
            private Quaternion pose = Quaternion.identity;

            public void Upload(Mesh mesh)
            {
                mesh.Clear();
                if (vertices.Count == 0) return;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
            }

            public void Pose(float x, float y, float z, float tilt)
            {
                pivot = new Vector3(x, y, z);
                pose = Quaternion.Euler(tilt, 0, 0);
            }

            private void Vertex(Vector3 point, int tint)
            {
                vertices.Add(point);
                uv.Add(new Vector2((tint + .5f) / 32, .5f));
            }

            private void Triangle(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            // A back-facing shell keeps the silhouette visible on bright bathroom tiles.
            public void Outlined(int tint, float x, float y, float z, float w, float h, float d,
                float lean = 0, float taper = 0)
            {
                Oval(tint, x, y, z, w, h, d, lean, 0, taper);
                var first = indices.Count;
                const float stroke = .027f;
                Oval(Ink, x, y, z, w + stroke, h + stroke, d + stroke, lean, 0, taper);
                for (var i = first; i < indices.Count; i += 3)
                {
                    var a = indices[i];
                    indices[i] = indices[i + 1];
                    indices[i + 1] = a;
                }
            }

            public void Oval(int tint, float x, float y, float z, float w, float h, float d,
                float lean = 0, float tilt = 0, float taper = 0, int slices = 0)
            {
                var center = pivot + pose * new Vector3(x, y, z);
                var spin = pose * Quaternion.Euler(tilt, 0, lean);
                if (slices == 0) slices = w > .5f ? 16 : 10;
                int layers = slices / 2;
                for (var j = 0; j <= layers; j++)
                {
                    var a = j * Mathf.PI / layers - Mathf.PI * .5f;
                    var yPos = Mathf.Sin(a);
                    var r = Mathf.Cos(a) * (1 - taper * yPos);
                    for (var k = 0; k < slices; k++)
                    {
                        var b = k * 2 * Mathf.PI / slices;
                        Vertex(center + spin * new Vector3(w * r * Mathf.Cos(b), h * yPos, d * r * Mathf.Sin(b)), tint);
                    }
                    if (j > 0) JoinRows(slices);
                }
            }

            public void Hoop(int tint, float y, float radius, float thickness)
            {
                const int sides = 32;
                for (var j = 0; j <= 8; j++)
                {
                    var a = j * Mathf.PI / 4;
                    var radial = radius + Mathf.Cos(a) * thickness;
                    for (var k = 0; k < sides; k++)
                    {
                        var b = k * Mathf.PI / 16;
                        Vertex(pivot + pose * new Vector3(Mathf.Cos(b) * radial, y + Mathf.Sin(a) * thickness, Mathf.Sin(b) * radial), tint);
                    }
                    if (j > 0) JoinRows(sides);
                }
            }

            private void JoinRows(int slices)
            {
                var start = vertices.Count - 2 * slices;
                for (var i = 0; i < slices; i++)
                {
                    var a = start + i;
                    var b = start + (i + 1) % slices;
                    Triangle(a, a + slices, b + slices);
                    Triangle(a, b + slices, b);
                }
            }

            private void Square(Vector3 center, float r, int tint)
            {
                Vertex(center + new Vector3(-r, 0, -r), tint);
                Vertex(center + new Vector3(-r, 0, r), tint);
                Vertex(center + new Vector3(r, 0, r), tint);
                Vertex(center + new Vector3(r, 0, -r), tint);
            }

            public void Pixel(Vector3 center, float width, int tint)
            {
                int a = vertices.Count;
                float r = width * .5f;
                Square(center - Vector3.up * r, r, tint);
                Square(center + Vector3.up * r, r, tint);
                Triangle(a, a + 2, a + 1);
                Triangle(a, a + 3, a + 2);
                Triangle(a + 4, a + 5, a + 6);
                Triangle(a + 4, a + 6, a + 7);
                for (int j = 0; j < 4; j++)
                {
                    int b = a + j, c = a + (j + 1) % 4;
                    Triangle(b, c, c + 4);
                    Triangle(b, c + 4, b + 4);
                }
            }
        }
    }
}
