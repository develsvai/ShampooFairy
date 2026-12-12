using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static ShampooFairy.Mvp.MvpManor;
using Object = UnityEngine.Object;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpBuilder
    {
        static Bounds Measure(GameObject item)
        {
            var rr=item.GetComponentsInChildren<Renderer>();
            var bounds=rr.First().bounds;
            foreach(var r in rr)bounds.Encapsulate(r.bounds);
            return bounds;
        }

        static Material Repaint(Material source,string accent)
        {
            var key=source ? source.name.ToLowerInvariant() : "white";
            string color=key.Contains("dark")?"55455C":
                key.Contains("white")?"FFF9EA":
                key.Contains("plant")||key.Contains("green")?"4CBA83":
                key.Contains("wood")?"BB724D":key.Contains("metal")?"95BACA":
                key.Contains("glass")?"8BE9EB":key.Contains("black")?"313044":
                key.Contains("fabric")||key.Contains("carpet")?"":key.Contains("light")?"FFF3C9":"";
            return Mat(color.Length==0?accent:color);
        }

        static void Surface(GameObject item,string accent)
        {
            foreach(var r in item.GetComponentsInChildren<Renderer>())
                r.sharedMaterials=r.sharedMaterials.Select(m=>Repaint(m,accent)).ToArray();
            foreach(var c in item.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        }

        // The layout is the JSON payload from the browser editor, never executable JS.
        [Serializable] sealed class Layout
        {
            public int version;
            public Entry[] items;
        }

        [Serializable] sealed class Entry
        {
            public string uid, stageId, type;
            public float x, y, size;
            public int direction;
        }

        // Same order as MvpManor.Names. The web plan is 3000 x 2000, north at the top.
        static readonly string[] StageIds = {
            "r18", "r19", "r20", "r22", "r23", "r24", "r25",
            "r01", "r02", "r03", "r04", "r05", "r06", "r07",
            "r08", "r09", "r10", "bath", "r27", "r28", "r29", "r31",
            "r11", "r12", "r13", "r14", "r15", "deck16", "deck17", "deck26"
        };
        static readonly int[] Yaw = { 0, 180, -90, 90 };
        const float PixelsPerCell = 50;
        const float MetresPerPixel = MvpGrid.CellSize / PixelsPerCell;

        static GameObject ModelFor(string type)
        {
            var item = ExtraFurniture(type);
            if (item) return item;
            string model = type switch
            {
                "potted_plant" => "pottedPlant",
                "coffee_table" => "tableCoffee",
                "kitchen_sink" => "kitchenSink",
                "stove" => "kitchenStove",
                "toilet" => "toilet",
                _ => null
            };
            if (model != null)
            {
                var root = Group(model, decor);
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(
                    $"Assets/ThirdParty/KenneyFurniture/Models/{model}.fbx");
                var child = Object.Instantiate(source, root, false);
                Surface(child, type == "potted_plant" ? "46B783" : "FFCB69");
                return root.gameObject;
            }

            var name = string.Concat(type.Split('_').Select(word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/FairyFurniture/Prefabs/{name}.prefab");
            if (!prefab) throw new InvalidOperationException("Unknown furniture type " + type);
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, decor);
        }

        // Convert measured geometry into a floor rectangle, including a little space for trim.
        static Rect Footprint(Vector3 at, Vector3 size, float pad = 0) =>
            new Rect(at.x - size.x / 2 - pad, at.z - size.z / 2 - pad, size.x + 2 * pad, size.z + 2 * pad);

        static bool InsideRoom(Rect rect, int room)
        {
            const float trim = .23f;
            int left = Mathf.FloorToInt((rect.xMin + MvpGrid.HalfWidth - trim) / MvpGrid.CellSize);
            int right = Mathf.FloorToInt((rect.xMax + MvpGrid.HalfWidth + trim) / MvpGrid.CellSize);
            int top = Mathf.FloorToInt((MvpGrid.HalfDepth - rect.yMax - trim) / MvpGrid.CellSize);
            int bottom = Mathf.FloorToInt((MvpGrid.HalfDepth - rect.yMin + trim) / MvpGrid.CellSize);
            for (int y = top; y <= bottom; y++)
            for (int x = left; x <= right; x++)
                if (RoomIndex(x, y) != room) return false;
            return true;
        }

        static void Furnish(Vector3 fairySpawn, Vector3 virusSpawn)
        {
            const string path = "Assets/MVP/Editor/FurnitureLayout.json";
            var layout = JsonUtility.FromJson<Layout>(AssetDatabase.LoadAssetAtPath<TextAsset>(path).text);
            if (layout.version != 1 || layout.items == null || layout.items.Length == 0)
                throw new InvalidOperationException("Invalid furniture layout " + path);

            var container = decor;
            var rooms = Names.Select(name => Group(name, container)).ToArray();
            var taken = new List<Rect>();
            // Leave both lanes of each door open, plus the two starting formations.
            foreach (var sill in architecture.GetComponentsInChildren<Renderer>().Where(r => r.name == "Brass sill"))
            {
                var b = sill.bounds;
                taken.Add(Footprint(b.center, Vector3.Max(b.size, Vector3.one * 2.6f)));
            }
            for (int i = 0; i < 8; i++)
                taken.Add(Footprint(fairySpawn + MvpMatch.FairySlot(i), Vector3.one * 1.1f));
            taken.Add(Footprint(virusSpawn, Vector3.one * 1.1f));
            taken.Add(Footprint(MvpGrid.Center(MvpGrid.Cell(virusSpawn + Vector3.forward * 2)), Vector3.one * 1.1f));

            // Test the exact exported center first. Only move objects that cannot fit the
            // snapped floor plan. Closest first, stable ties, 5 cm increments, up to two cells.
            var offsets = (from y in Enumerable.Range(-60, 121)
                           from x in Enumerable.Range(-60, 121)
                           let d = x * x + y * y
                           where d <= 3600 orderby d
                           select new Vector3(x, 0, y) * .05f).ToArray();
            var ids = new HashSet<string>();
            var report = new List<string>();
            foreach (var entry in layout.items)
            {
                int room = Array.IndexOf(StageIds, entry.stageId);
                if (room < 0 || string.IsNullOrEmpty(entry.uid) || !ids.Add(entry.uid) ||
                    entry.direction < 0 || entry.direction >= Yaw.Length || !(entry.size > 0))
                    throw new InvalidOperationException("Invalid furniture entry " + entry.uid);
                decor = rooms[room];
                var item = ModelFor(entry.type);
                var t = item.transform;
                var box = item.GetComponent<BoxCollider>();
                if (!box)
                {
                    var geometry = Measure(item);
                    box = item.AddComponent<BoxCollider>();
                    box.center = geometry.center;
                    box.size = geometry.size;
                }
                item.layer = 8;
                var size = box.size;
                // Layout size is the long dimension, not always the width (beds, lamps).
                float scale = entry.size * MetresPerPixel / Mathf.Max(size.x, size.y, size.z);
                var rotation = Quaternion.Euler(0, Yaw[entry.direction], 0);
                var dims = entry.direction < 2 ? size : new Vector3(size.z, size.y, size.x);
                float row = entry.y / PixelsPerCell;
                // The Unity bathroom extends two cells farther south than the web plan.
                // Keep the adjacent bedroom's north and south furniture on their own sides.
                if (entry.stageId == "r10") row = Mathf.Lerp(15, 20, Mathf.InverseLerp(13, 20, row));
                var target = Point(entry.x / PixelsPerCell, row);
                bool placed = false;
                foreach (var offset in offsets)
                {
                    var center = target + offset;
                    var area = Footprint(center, dims * scale);
                    if (!InsideRoom(area, room) || taken.Any(area.Overlaps)) continue;
                    taken.Add(Footprint(center, dims * scale, .045f));
                    t.localScale = Vector3.one * scale;
                    t.SetPositionAndRotation(center + Vector3.up * (size.y * scale / 2) - rotation * (box.center * scale), rotation);
                    if (PrefabUtility.IsPartOfPrefabInstance(item))
                    {
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    }
                    if (offset != Vector3.zero)
                        report.Add($"{entry.uid} {entry.stageId} {entry.type} {offset.magnitude:F2}m {offset:F2}");
                    placed = true;
                    break;
                }
                if (!placed) throw new InvalidOperationException($"Cannot fit {entry.uid} {entry.type} in {entry.stageId}");
            }
            decor = container;
            File.WriteAllLines("Logs/Manor-layout.txt", report);
            Debug.Log($"FURNITURE_PLACED {ids.Count}, adjusted {report.Count}");
        }

        static void Garden()
        {
            Shape("Lawn",grounds,Vector3.down*.25f,new Vector3(172,.48f,130),"26505C");
            var rng=new System.Random(42);
            for(int i=0;i<260;i++)
            {
                float x=(float)rng.NextDouble()*84-12;
                float y=(float)rng.NextDouble()*58-9;
                int c=Mathf.FloorToInt(x),r=Mathf.FloorToInt(y);
                if(Enumerable.Range(-1,3).Any(dx=>Enumerable.Range(-1,3).Any(dy=>RoomIndex(c+dx,r+dy)>=0)))continue;
                var p=Point(x,y);
                float s=.9f+(float)rng.NextDouble()*2.4f;
                Shape("Topiary",grounds,p,new Vector3(s,s*1.1f,s),new[]{"317873","39877B","37716B","2F696C"}[i%4],false,PrimitiveType.Sphere);
                if(i%3==0) Shape("Flower",grounds,p+Vector3.up*(s*.54f),new Vector3(.38f,.22f,.38f),"FFAF89",false,PrimitiveType.Sphere);
            }
        }
    }
}
