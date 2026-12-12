using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    // A second presentation of the authoritative world, never a second simulation.
    public sealed partial class MvpHud
    {
        private Texture2D virusFloor;
        private readonly Dictionary<string, Texture2D> virusArt = new();
        private readonly List<FlatProp> virusProps = new();
        private readonly List<FlatEntity> virusEntities = new();
        private readonly List<Rect> virusWalls = new();
        private readonly List<Rect> flatLabels = new();
        private readonly Dictionary<MvpActor, MvpFlatAnimation> flatAnimations = new();
        private MvpActor animationRoundOwner;
        private float virusZoom;
        private MvpActor FlatViewer => match.Spectating ? match.SpectatorTarget : match.Selected;
        private bool FlatOverview => FlatViewer == null || (match.Overview && !match.Spectating);
        private Vector3 virusCenter;
        private static readonly Color Void2D = new Color32(25, 20, 31, 255);
        private static readonly Color Wood2D = new Color32(231, 164, 89, 255);

        private void LateUpdate()
        {
            if (match == null || match.Actors.Count == 0) return;
            bool playing = match.Running && !match.RoundOver && (!match.MenuOpen || LanGame);
            foreach (var actor in match.Actors)
                FlatAnimation(actor).Sample(actor.transform.position, playing && actor.Alive ? Time.deltaTime : 0f);
        }

        // A host correction is not a step. Measure only the movement predicted after it.
        internal void RebaseFlatAnimation(MvpActor actor) => FlatAnimation(actor).Sample(actor.transform.position, 0f);

        private MvpFlatAnimation FlatAnimation(MvpActor actor)
        {
            if (animationRoundOwner != match.Actors[0])
            {
                flatAnimations.Clear();
                animationRoundOwner = match.Actors[0];
            }
            if (!flatAnimations.TryGetValue(actor, out var animation))
                flatAnimations[actor] = animation = new MvpFlatAnimation(actor.transform.position, actor.transform.eulerAngles.y);
            return animation;
        }

        private struct FlatProp
        {
            public Bounds Bounds;
            public string Art;
            public string Name;
            public Color Color;
            public bool Rug;
            public int Direction;
        }
        private struct FlatEntity
        {
            public float Depth;
            public int Kind, Index;
        }

        private Texture2D VirusArt(string name)
        {
            if (!virusArt.TryGetValue(name, out var texture))
                virusArt[name] = texture = Resources.Load<Texture2D>("Virus2D/" + name);
            return texture;
        }

        private static string FurnitureArt(string name)
        {
            switch (name.Replace("(Clone)", "").ToLowerInvariant())
            {
                case "sofa": return "sofa";
                case "armchair": return "armchair";
                case "bed": return "bed";
                case "bookshelf": return "bookshelf";
                case "chair": return "chair";
                case "desk": return "desk";
                case "diningtable": return "dining_table";
                case "floorlamp": return "floor_lamp";
                case "fridge": return "fridge";
                case "kitchencounter": return "kitchen_counter";
                case "nightstand": return "nightstand";
                case "wardrobe": return "wardrobe";
                case "bathtub": return "bathtub";
                case "bathroomvanity": return "bathroom_vanity";
                case "arcadecabinet": return "arcade_cabinet";
                case "bench": return "bench";
                case "crate": return "crate";
                default: return null;
            }
        }

        private void PrepareVirusMap()
        {
            virusWalls.Clear();
            virusProps.Clear();
            const int density = 16;
            int width = MvpGrid.Width * density, height = MvpGrid.Depth * density;
            var colors = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int room = MvpManor.RoomIndex(x / density, MvpGrid.Depth - 1 - y / density);
                Color c = Void2D;
                if (room >= 0)
                {
                    bool tile = room == 17 || room == 26;
                    int row = y / 8;
                    bool seam = y % (tile ? 16 : 8) == 0 || (x + (tile ? 0 : row % 2 * 24)) % (tile ? 16 : 48) == 0;
                    float grain = Mathf.Sin(x * .32f + Mathf.Sin(y * 1.8f)) * .025f;
                    float shade = 1 + grain + ((x / 48 + row * 7 + room * 3) % 5 - 2) * .018f;
                    c = tile ? new Color(.64f, .82f, .78f) : Wood2D;
                    if (room >= 27) c *= .77f;
                    c *= seam ? .78f : shade;
                    c.a = 1;
                }
                colors[y * width + x] = c;
            }
            virusFloor = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "Virus dimension floor", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            virusFloor.SetPixels32(colors);
            virusFloor.Apply(false, true);
            // Architecture is identified by ownership, not shape: narrow bookshelves are furniture.
            foreach (var collider in FindObjectsByType<Collider>())
            {
                if (collider.gameObject.scene != match.gameObject.scene || collider.gameObject.layer != 8 ||
                    collider.isTrigger || !collider.enabled) continue;
                var b = collider.bounds;
                if (b.min.y > 1.5f || b.max.y < .1f) continue;
                if (HasAncestor(collider.transform, "Walls and 38 doors"))
                    virusWalls.Add(new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
            }
            // Read every placed model, including rugs and tabletop props without colliders.
            // No web coordinates, inferred nearest owner, or replacement collision geometry.
            foreach (var container in FindObjectsByType<Transform>())
            {
                if (container.name != "Furniture" || container.gameObject.scene != match.gameObject.scene) continue;
                foreach (Transform room in container)
                foreach (Transform item in room)
                {
                    var renderers = item.GetComponentsInChildren<MeshRenderer>();
                    if (renderers.Length == 0) continue;
                    var b = renderers[0].bounds;
                    foreach (var renderer in renderers) b.Encapsulate(renderer.bounds);
                    // The prefab faces -Z at rest. The lower-left frame faces east, lower-right west.
                    int quadrant = Mathf.RoundToInt(Mathf.Repeat(item.eulerAngles.y, 360) / 90f) % 4;
                    int direction = quadrant switch { 0 => 0, 2 => 1, 3 => 2, _ => 3 };
                    var material = renderers[0].sharedMaterial;
                    virusProps.Add(new FlatProp { Bounds = b, Art = FurnitureArt(item.name),
                        Name = item.name.ToLowerInvariant(), Direction = direction,
                        Rug = item.name.StartsWith("rug", StringComparison.OrdinalIgnoreCase),
                        Color = material && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Wood2D });
                }
            }
        }

        private static bool HasAncestor(Transform item, string name)
        {
            for (; item != null; item = item.parent) if (item.name == name) return true;
            return false;
        }

        private Vector2 VirusPoint(Vector3 world) => new Vector2(
            W / 2 + (world.x - virusCenter.x) * virusZoom,
            H / 2 - (world.z - virusCenter.z) * virusZoom);

        private Rect VirusRect(float x, float z, float width, float depth)
        {
            var p = VirusPoint(new Vector3(x, 0, z + depth));
            return new Rect(p.x, p.y, width * virusZoom, depth * virusZoom);
        }

        private static bool OnScreen(Rect r) => r.xMax >= 0 && r.xMin <= W && r.yMax >= 0 && r.yMin <= H;

        private void DrawVirusDimension()
        {
            if (Event.current.type != EventType.Repaint || match.Grid == null) return;
            if (virusFloor == null) PrepareVirusMap();
            virusZoom = FlatOverview ? Mathf.Min((W - 48) / 90, (H - 230) / 60) : FlatZoom;
            virusCenter = FlatOverview ? Vector3.zero : MvpActor.Flat(FlatViewer.transform.position);
            Fill(new Rect(0, 0, W, H), Void2D);
            GUI.DrawTexture(VirusRect(-45, -30, 90, 60), virusFloor);
            foreach (var prop in virusProps) if (prop.Rug) DrawVirusProp(prop);
            // Infection patches are the same scored cells used by the 3D match and LAN snapshots.
            for (int i = 0; i < match.Grid.InfectionLevel.Length; i++)
            {
                byte level = match.Grid.InfectionLevel[i];
                if (level == 0) continue;
                var p = VirusPoint(MvpGrid.InfectionCenter(i));
                float size = MvpGrid.InfectionCellSize * virusZoom;
                var r = new Rect(p.x - size / 2, p.y - size / 2, size, size);
                if (OnScreen(r)) Fill(r, new Color(.39f, .12f, .54f, level == 1 ? .48f : .78f), size * .28f);
            }
            foreach (var wall in virusWalls)
            {
                var r = VirusRect(wall.x, wall.y, wall.width, wall.height);
                if (!OnScreen(r)) continue;
                Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color32(54, 32, 40, 255), 3);
                Fill(r, new Color32(147, 83, 51, 255), 2);
                Fill(new Rect(r.x + 1, r.y + 1, Mathf.Max(1, r.width - 2), Mathf.Min(3, r.height)), new Color32(255, 211, 128, 255));
            }
            flatLabels.Clear();
            virusEntities.Clear();
            for (int i = 0; i < virusProps.Count; i++)
                if (!virusProps[i].Rug) virusEntities.Add(new FlatEntity { Depth = -virusProps[i].Bounds.min.z + virusProps[i].Bounds.min.y, Kind = 0, Index = i });
            for (int i = 0; i < match.Portals.Count; i++) virusEntities.Add(new FlatEntity { Depth = -match.Portals[i].Position.z, Kind = 1, Index = i });
            for (int i = 0; i < match.Pickups.Count; i++) virusEntities.Add(new FlatEntity { Depth = -match.Pickups[i].Position.z, Kind = 2, Index = i });
            for (int i = 0; i < match.Bugs.Count; i++) virusEntities.Add(new FlatEntity { Depth = -match.Bugs[i].Position.z, Kind = 3, Index = i });
            for (int i = 0; i < match.Actors.Count; i++) virusEntities.Add(new FlatEntity { Depth = -match.Actors[i].transform.position.z, Kind = 4, Index = i });
            virusEntities.Sort((a, b) => a.Depth.CompareTo(b.Depth));
            foreach (var entity in virusEntities) DrawVirusEntity(entity);
            DrawVirusEffects();
            if (!FlatOverview && !match.Spectating && !match.FoamOnScreen && !match.MenuOpen && !match.RoundOver && match.Selected.Alive)
            {
                var pointer = Event.current.mousePosition;
                var screen = new Vector2(pointer.x * Scale, Screen.height - pointer.y * Scale);
                if (screen.x > 0 && screen.y > 0 && screen.x < Screen.width && screen.y < Screen.height &&
                    !BlocksWorldInput(screen, match.Selected.IsVirus))
                    DrawReticle(match.Selected, pointer.x, pointer.y);
            }
            if (match.FoamOnScreen) DrawVirusFoam();
            if (!FlatOverview)
            {
                Fill(FlatBadge, Panel, 12);
                Label(34, 108, 210, 24, $"2D 시점 · {FlatViewer.DisplayName}", 17, Lilac, true);
                Label(34, 132, 210, 22, MvpManor.RoomName(FlatViewer.transform.position), 14, Soft);
            }
        }

        // Keep nearby teammates' names and timers legible when they converge on a portal.
        private Rect FlatLabel(float x, float bottom, float width, bool timer = false)
        {
            float w = timer ? Mathf.Max(96, width) : width;
            float h = timer ? 43 : 22;
            var area = new Rect(x - w / 2, bottom - h, w, h);
            for (int i = 0; i < flatLabels.Count; i++)
            {
                if (!area.Overlaps(flatLabels[i])) continue;
                area.y = flatLabels[i].yMin - h - 2;
                i = -1;
            }
            flatLabels.Add(area);
            return new Rect(x - width / 2, area.yMax - 22, width, 22);
        }

        private void DrawVirusEntity(FlatEntity entity)
        {
            if (entity.Kind == 0)
            {
                DrawVirusProp(virusProps[entity.Index]);
                return;
            }
            if (entity.Kind == 1)
            {
                var portal = match.Portals[entity.Index];
                var p = VirusPoint(portal.Position);
                float size = virusZoom * 2.1f;
                var r = new Rect(p.x - size / 2, p.y - size * .9f, size, size);
                if (!OnScreen(r)) return;
                DrawVirusPortalEffect(portal, p, size);
                var color = GUI.color;
                if (portal.Sealed) GUI.color = new Color(.5f, .7f, .7f, .65f);
                GUI.DrawTexture(r, VirusArt(portal.Producing ? "portal-active" : "portal-inactive"), ScaleMode.ScaleToFit);
                GUI.color = color;
                if (!FlatOverview)
                {
                    string status = portal.Sealed ? "봉쇄" : portal.ReservedBy != null ? (portal.ReservedBy.IsVirus ? "개방 중" : "봉쇄 중") : portal.Producing ? "활성" : portal.PauseRemaining > 0 ? "정지" : FlatViewer.IsVirus ? "E 개방" : "대기";
                    var tag = FlatLabel(p.x, r.y, 66);
                    Fill(tag, Panel, 8);
                    Center(tag.x, tag.y, 66, 22, status, 13, portal.Producing ? Lilac : Gold);
                }
                return;
            }
            if (entity.Kind == 2)
            {
                var item = match.Pickups[entity.Index];
                if (item.Remaining > 0) return;
                DrawVirusIcon(item.Position, item.Virus ? "poison" : "shampoo", virusZoom * .9f);
                return;
            }
            if (entity.Kind == 3)
            {
                DrawVirusIcon(match.Bugs[entity.Index].Position, "bug", virusZoom * .85f);
                return;
            }
            var actor = match.Actors[entity.Index];
            var spot = VirusPoint(actor.transform.position);
            DrawVirusActorStatus(actor, spot);
            if (!actor.Alive) return;
            float s = Mathf.Max(FlatOverview ? 12 : 0, virusZoom * (actor.IsVirus ? 1.6f : 1.4f));
            var animation = FlatAnimation(actor);
            float frequency = animation.Moving ? (actor.IsVirus ? 10f : 13f) : 3.8f;
            float wave = Mathf.Sin(animation.Phase * frequency);
            float artSize = actor.IsVirus ? 55.9f : 45f;
            float bob = wave * (animation.Moving ? (actor.IsVirus ? 1.7f : 2.5f) : 1.2f) * s / artSize;
            float hover = (actor.IsVirus ? 2f : 7f) * s / artSize;
            float stretch = wave * (animation.Moving ? .035f : .014f);
            float spriteWidth = s * (1 + stretch), spriteHeight = s * (1 - stretch);
            var rect = new Rect(spot.x - spriteWidth / 2,
                spot.y - hover + bob - spriteHeight * .88f - actor.transform.position.y * virusZoom, spriteWidth, spriteHeight);
            if (!OnScreen(rect)) return;
            DrawCrop(rect, VirusArt(actor.IsVirus ? "phantom" : "fairy"),
                new Rect(animation.Frame(actor.IsVirus) * 128, animation.Direction * 128, 128, 128));
            if (!FlatOverview)
            {
                var name = actor == match.Selected ? "나 · " + actor.DisplayName :
                    LanGame ? LanName(actor) : actor.DisplayName;
                var width = Mathf.Clamp(14 + name.Length * 13, 58, 170);
                var label = FlatLabel(spot.x, rect.y - 1, width, actor.Invulnerable || actor.CleanseBlocked);
                Fill(label, Panel, 10);
                Center(label.x, label.y, label.width, label.height, name, 13, actor.IsVirus ? Lilac : Accent(actor.Role));
                if (actor.Invulnerable || actor.CleanseBlocked)
                {
                    var status = actor.Invulnerable ? $"무적 {Mathf.CeilToInt(actor.InvulnerableRemaining)}초" :
                        $"정화 불가 {Mathf.CeilToInt(actor.CleanseBlockedRemaining)}초";
                    Fill(new Rect(spot.x - 48, label.y - 21, 96, 20), actor.Invulnerable ? Ice : Peach, 10);
                    Center(spot.x - 48, label.y - 21, 96, 20, status, 13, Ink);
                }
            }
        }

        private void DrawVirusIcon(Vector3 position, string name, float size)
        {
            var p = VirusPoint(position);
            var r = new Rect(p.x - size / 2, p.y - size * .8f, size, size);
            var texture = VirusArt(name);
            if (texture != null && OnScreen(r)) GUI.DrawTexture(r, texture, ScaleMode.ScaleToFit);
        }

        private static void DrawCrop(Rect destination, Texture2D texture, Rect crop)
        {
            if (texture == null) return;
            GUI.DrawTextureWithTexCoords(destination, texture, new Rect(crop.x / texture.width,
                1 - crop.yMax / texture.height, crop.width / texture.width, crop.height / texture.height));
        }

        private void DrawVirusFoam()
        {
            // The 3D foam mesh is behind the GUI canvas. Preserve blindness in this dimension too.
            float alpha = Mathf.Clamp01(match.Selected.BlindRemaining / .68f);
            Fill(new Rect(0, 0, W, H), new Color(.77f, .96f, .91f, alpha));
            for (int i = 0; i < 48; i++)
            {
                float x = (i * 179.3f) % W, y = (i * 97.7f) % H;
                Disc(x, y, 26 + i % 6 * 12, new Color(.94f, 1, .99f, alpha * .7f));
            }
        }
    }
}
