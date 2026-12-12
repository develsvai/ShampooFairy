using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static ShampooFairy.Mvp.MvpManor;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpBuilder
    {
        // All first-person details are decorative. The overhead view can hide this entire branch.
        static void InteriorDetails(Transform details)
        {
            var windows = Group("Sunroom windows", details);
            var gallery = Group("Gallery", details);
            var lamps = Group("Opal pendants", details);
            var trim = Group("Skirting", details);
            var blocked = decor.GetComponentsInChildren<Renderer>()
                .Select(r => r.bounds).Where(b => b.max.y >= 1.86f).ToArray();
            var sills = architecture.GetComponentsInChildren<Renderer>()
                .Where(r => r.name == "Brass sill").Select(r => r.bounds).ToArray();
            var view = InteriorPrint(0);
            var art = Enumerable.Range(1, 4).Select(InteriorPrint).ToArray();
            var casement = Fixture(windows, "Casement", WindowFrame);
            var picture = Fixture(gallery, "Gilt frame", PictureFrame);
            var pendant = Fixture(lamps, "Glass pendant", GlassPendant);

            void Dress(Vector3 at, Vector3 normal, bool outside, float length, int room)
            {
                if (room < 0 || length < 4.5f) return;
                var rotation = Quaternion.LookRotation(-normal);
                var along = rotation * Vector3.right;
                var copies = Mathf.Max(1, Mathf.FloorToInt(length / (outside ? 6.7f : 11f)));
                var width = outside ? 3.45f : 2.22f;
                var height = outside ? 2.19f : 1.43f;
                for (int j = 0; j < copies; j++)
                {
                    var position = at + along * (length * ((j + .5f) / copies - .5f))
                        + Vector3.up * (outside ? 2.91f : 2.55f);
                    var space = new Bounds(position + normal * .46f,
                        Vector3.Scale(along, along) * width + Vector3.Scale(normal, normal) * .85f + Vector3.up * height);
                    if (blocked.Any(space.Intersects)) continue;
                    var fixture = Object.Instantiate(outside ? casement : picture, outside ? windows : gallery);
                    fixture.SetPositionAndRotation(position + normal * .205f, rotation);
                    var panel = Shape("Print", fixture, position + normal * .239f,
                        new Vector3(width, height, 1), "FFFFFF", false, PrimitiveType.Quad);
                    var renderer = panel.GetComponent<Renderer>();
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    int variant = room + j + (normal.z < 0 ? 1 : normal.x < 0 ? 2 : normal.x > 0 ? 3 : 0);
                    renderer.sharedMaterial = outside ? view : art[variant % art.Length];
                }
            }

            // Split the actual wall runs at room boundaries and at the generated doorways.
            foreach (var vertical in new[] { true, false })
            for (int k = 0; k <= (vertical ? 60 : 40); k++)
            {
                var normal = vertical ? Vector3.left : Vector3.forward;
                var limit = vertical ? 40 : 60;
                Vector3 At(float t) => vertical ? Point(k, t) : Point(t, k);
                int start = 0, left = -1, right = -1;
                for (int i = 0; i <= limit; i++)
                {
                    int a = vertical ? RoomIndex(k - 1, i) : RoomIndex(i, k - 1);
                    int b = vertical ? RoomIndex(k, i) : RoomIndex(i, k);
                    if (a == b || i == limit || sills.Any(s => s.Contains(At(i + .5f) + Vector3.up * .018f)))
                        a = b = -1;
                    if (left == a && right == b) continue;
                    if (left != right)
                    {
                        var at = At((i + start) * .5f);
                        float length = (i - start) * 1.5f;
                        Shape("Skirting", trim, at + Vector3.up * .115f,
                            vertical ? new Vector3(.425f, .23f, length) : new Vector3(length, .23f, .425f), "A46D51");
                        Dress(at, normal, right < 0, length, left);
                        Dress(at, -normal, left < 0, length, right);
                    }
                    left = a;
                    right = b;
                    start = i;
                }
            }

            // One pendant in small rooms, spaced along the centre lines of halls and larger rooms.
            var anchors = new List<Vector3>();
            for (int radius = 4; radius >= 1; radius--)
            for (int row = radius; row < 40 - radius; row++)
            for (int col = radius; col < 60 - radius; col++)
            {
                int room = RoomIndex(col, row);
                if (room < 0 || RoomIndex(col + radius, row) != room || RoomIndex(col - radius, row) != room
                    || RoomIndex(col, row - radius) != room || RoomIndex(col, row + radius) != room) continue;
                var p = Point(col + .5f, row + .5f);
                if (anchors.Any(q => (p - q).sqrMagnitude < 81f)) continue;
                if (blocked.Any(b => b.Contains(p + Vector3.up * 3.45f))) continue;
                anchors.Add(p);
                Object.Instantiate(pendant, lamps).position = p + Vector3.up * 4.6f;
            }
            Object.DestroyImmediate(pendant.gameObject);
            Object.DestroyImmediate(casement.gameObject);
            Object.DestroyImmediate(picture.gameObject);
        }

        // Batch the repeated parts once per fixture. Copies share the mesh and its material slots.
        static Transform Fixture(Transform parent, string name, Action<Transform> build)
        {
            var go = Group(name, parent);
            build(go);
            var groups = go.GetComponentsInChildren<MeshFilter>()
                .GroupBy(part => part.GetComponent<Renderer>().sharedMaterial).ToArray();
            var pieces = new List<CombineInstance>();
            foreach (var group in groups)
            {
                var mesh = new Mesh();
                mesh.CombineMeshes(group.Select(part => new CombineInstance {
                    mesh = part.sharedMesh, transform = go.worldToLocalMatrix * part.transform.localToWorldMatrix
                }).ToArray());
                pieces.Add(new CombineInstance { mesh = mesh });
            }
            string path = $"Assets/MVP/Materials/{name}.asset";
            var result = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!result)
            {
                result = new Mesh { name = name };
                AssetDatabase.CreateAsset(result, path);
            }
            result.Clear();
            result.CombineMeshes(pieces.ToArray(), false, false);
            EditorUtility.SetDirty(result);
            foreach (var part in pieces) Object.DestroyImmediate(part.mesh);
            while (go.childCount > 0) Object.DestroyImmediate(go.GetChild(0).gameObject);
            go.gameObject.AddComponent<MeshFilter>().sharedMesh = result;
            var renderer = go.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = groups.Select(g => g.Key).ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static void WindowFrame(Transform frame)
        {
            const string linen = "FFF9E7";
            Shape("Reveal", frame, Vector3.zero, new Vector3(3.72f, 2.45f, .05f), "755849");
            foreach (var side in new[] { -1, 1 })
            {
                Shape("Stile", frame, new Vector3(side * 1.77f, 0, -.08f), new Vector3(.15f, 2.43f, .15f), linen);
                Shape("Rail", frame, new Vector3(0, side * 1.15f, -.079f), new Vector3(3.4f, .15f, .15f), linen);
                Shape("Mullion", frame, new Vector3(side * .56f, 0, -.067f), new Vector3(.068f, 2.16f, .06f), linen);
            }
            Shape("Transom", frame, new Vector3(0, .39f, -.075f), new Vector3(3.42f, .068f, .057f), linen);
            Shape("Sill", frame, new Vector3(0, -1.22f, -.12f), new Vector3(3.93f, .11f, .34f), "FFF0CE");
            Shape("Sill lip", frame, new Vector3(0, -1.295f, -.09f), new Vector3(3.67f, .065f, .21f), "CF9060");
        }

        static void PictureFrame(Transform frame)
        {
            Shape("Walnut", frame, Vector3.zero, new Vector3(2.72f, 1.94f, .048f), "674657");
            Shape("Mat", frame, new Vector3(0, 0, -.022f), new Vector3(2.56f, 1.77f, .014f), "FFF4D6");
            foreach (var side in new[] { -1, 1 })
            {
                Shape("Gilt", frame, new Vector3(side * 1.31f, 0, -.054f), new Vector3(.054f, 1.89f, .06f), "E2A75B");
                Shape("Gilt", frame, new Vector3(0, side * .912f, -.054f), new Vector3(2.57f, .054f, .06f), "E2A75B");
            }
        }

        static void GlassPendant(Transform frame)
        {
            void Disc(float y, float diameter, float depth, string tint) =>
                Shape("Brass", frame, Vector3.down * y, new Vector3(diameter, depth / 2, diameter),
                    tint, false, PrimitiveType.Cylinder);
            Disc(.05f, .52f, .1f, "875F4A");
            Disc(.12f, .32f, .08f, "D49A52");
            Disc(.405f, .038f, .52f, "674657");
            Disc(.681f, .26f, .16f, "D49A52");
            Disc(.8f, .74f, .08f, "875F4A");
            Disc(.872f, 1.02f, .088f, "D49A52");
            var glass = Shape("Opal", frame, Vector3.down * .998f, new Vector3(.845f, .552f, .845f),
                "FFF8CE", false, PrimitiveType.Sphere);
            var opal = Mat("FFF8CE", "Warm opal");
            opal.EnableKeyword("_EMISSION");
            opal.SetColor("_EmissionColor", Tint("FFD98A") * .82f);
            glass.GetComponent<Renderer>().sharedMaterial = opal;
            Disc(1.271f, .19f, .075f, "D49A52");
        }

        // Small flat-colour illustrations fit the furniture palette. All five are generated
        // in the editor and reused as regular textures, with no player-side generation.
        static Material InteriorPrint(int variant)
        {
            var id = variant == 0 ? "Daylight" : "Silkscreen " + variant;
            string path = $"Assets/MVP/Materials/{id}.asset";
            const int width = 384, height = 248;
            var image = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!image)
            {
                image = new Texture2D(width, height, TextureFormat.RGBA32, true);
                image.name = id;
                image.wrapMode = TextureWrapMode.Clamp;
                AssetDatabase.CreateAsset(image, path);
            }
            var colors = new[] {
                "56BAE6 ABEBFF FFF5CA FFFCF1 8ACCCA 4DB9A0 348F8A",
                "EF9278 F3C78E FFF5BA FFF4D9 C87978 624F79 35405E",
                "243A6B 7565AB F6D9A0 EEC9DA 9E89BF 6B6193 393568",
                "EFE2BF FFCC99 F18968 FFF0C5 D1AC6C 4D978F 185C68",
                "86D6CC BDE5CC FFFFF2 E9F6E9 579D9E 3C7589 354461"
            }[variant].Split(' ').Select(Tint).ToArray();
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (x + .5f) / width;
                if (variant % 2 == 1) u = 1 - u;
                float v = (y + .5f) / height;
                bool Disk(float px, float py, float radius)
                {
                    float dx = (u - px) * width / height;
                    float dy = v - py;
                    return dx * dx + dy * dy < radius * radius;
                }

                Color c = Color.Lerp(colors[0], colors[1], 1f - v);
                if (Disk(.736f, .695f, variant == 0 ? .112f : .176f)) c = colors[2];
                if (variant == 0)
                {
                    if (v > .645f && (Disk(.12f, .646f, .061f) || Disk(.17f, .646f, .12f)
                        || Disk(.253f, .646f, .086f) || Disk(.32f, .646f, .036f))) c = colors[3];
                    if (v > .53f && (Disk(.83f, .53f, .061f) || Disk(.93f, .53f, .145f)
                        || Disk(.99f, .53f, .108f))) c = colors[3];
                }
                else if (variant == 2 && Disk(.79f, .732f, .155f)) c = colors[0];
                else if (variant == 4 && (Disk(.33f,.795f,.078f) || Disk(.426f,.88f,.03f))) c = colors[3];
                if (v < .398f + Mathf.Sin(u * 11 + variant) * .092f) c = colors[4];
                if (v < .242f + Mathf.Sin(u * 7.3f + variant + 1.7f) * .14f) c = colors[5];
                if (v < .12f + Mathf.Sin(u * 8.6f - variant + .44f) * .095f) c = colors[6];
                if (variant != 0 && (Disk(.172f, .241f, .133f) || Disk(.078f, .165f, .152f)))
                    c = colors[6];
                pixels[x + y * width] = c;
            }
            image.SetPixels32(pixels);
            image.Apply();
            EditorUtility.SetDirty(image);
            var material = Mat("FFFFFF", id);
            material.mainTexture = image;
            if (variant == 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", image);
                material.SetColor("_EmissionColor", Color.white * .48f);
            }
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
