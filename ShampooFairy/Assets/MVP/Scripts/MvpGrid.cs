using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Bots and insects share the navigation graph. A second, finer grid records the
    // four independently scored patches of floor inside each walkable cell.
    public sealed class MvpGrid
    {
        public const int Width = 60, Depth = 40;
        public const float CellSize = 1.5f;
        public const int InfectionWidth = Width * 2, InfectionDepth = Depth * 2;
        public const float InfectionCellSize = CellSize / 2;
        public const int BombRadiusCells = 20;
        private const float CoreRadius = .55f, SpreadRadius = 1.1f;
        public const float HalfWidth = Width * CellSize / 2, HalfDepth = Depth * CellSize / 2;
        public const int ObstacleMask = 1 << 8;
        private const int Count = Width * Depth;
        public readonly bool[] Walkable = new bool[Count];
        // Per-navigation-cell occupancy lets the bots find partly stained tiles.
        public readonly bool[] Infected = new bool[Count];
        public readonly byte[] InfectionLevel = new byte[InfectionWidth * InfectionDepth];
        public int WalkableCount { get; private set; }
        public int InfectedCount { get; private set; }
        public int InfectionScore { get; private set; }
        public int MaxInfectionScore => WalkableCount * 4 * 2;
        public float InfectionRatio => MaxInfectionScore == 0 ? 0f : (float)InfectionScore / MaxInfectionScore;
        private readonly HashSet<int> footprint = new HashSet<int>();
        private readonly byte[] packedFloor = new byte[Count];
        public bool Dirty = true;

        // Reuse the search buffer for each BFS. No physics queries or allocations during traversal.
        private readonly int[] edges = new int[4 * Count], degree = new int[Count];
        private readonly int[] queue = new int[Count], previous = new int[Count];
        private readonly int[] visited = new int[Count];
        private int searchId;

        public MvpGrid()
        {
            Physics.SyncTransforms();
            for (var i = 0; i < Count; i++)
            {
                Walkable[i] = MvpManor.RoomIndex(i % Width, Depth - 1 - i / Width) >= 0
                              && Clear(Center(i), Vector3.zero);
                if (!Walkable[i]) continue;
                if (i % Width > 0) Link(i, i - 1);
                if (i >= Width) Link(i, i - Width);
            }
            KeepLargestComponent();
        }

        private static bool Clear(Vector3 position, Vector3 padding)
        {
            return !Physics.CheckBox(position + Vector3.up * .85f, new Vector3(.49f, .72f, .49f) + padding,
                Quaternion.identity, ObstacleMask, QueryTriggerInteraction.Ignore);
        }

        private void Link(int a, int b)
        {
            if (!Walkable[b]) return;
            var span = (Center(a) - Center(b)) * .5f;
            if (!Clear(Center(b) + span, span)) return;
            edges[a * 4 + degree[a]++] = b;
            edges[b * 4 + degree[b]++] = a;
        }

        private void KeepLargestComponent()
        {
            var largest = -1;
            for (var start = 0; start < Count; start++)
            {
                if (!Walkable[start] || visited[start] != 0) continue;
                searchId++;
                queue[0] = start;
                visited[start] = searchId;
                var length = 1;
                for (var n = 0; n < length; n++) Expand(queue[n], ref length);
                if (length <= WalkableCount) continue;
                largest = searchId;
                WalkableCount = length;
            }
            for (var i = 0; i < Count; i++) Walkable[i] = visited[i] == largest;
        }

        private void Expand(int cell, ref int length)
        {
            for (var i = 0; i < degree[cell]; i++)
            {
                var next = edges[cell * 4 + i];
                if (visited[next] == searchId) continue;
                visited[next] = searchId;
                previous[next] = cell;
                queue[length++] = next;
            }
        }

        public static Vector3 Center(int cell) => new Vector3((cell % Width + .5f) * CellSize - HalfWidth, 0f,
            (cell / Width + .5f) * CellSize - HalfDepth);

        public static int Cell(Vector3 p)
        {
            var x = Mathf.FloorToInt((p.x + HalfWidth) / CellSize);
            var z = Mathf.FloorToInt((p.z + HalfDepth) / CellSize);
            return x < 0 || z < 0 || x >= Width || z >= Depth ? -1 : z * Width + x;
        }

        public bool CanStand(int cell) => cell >= 0 && cell < Count && Walkable[cell];

        public int Nearest(Vector3 p)
        {
            var cell = Cell(p);
            if (CanStand(cell)) return cell;
            var best = -1;
            var distance = float.PositiveInfinity;
            for (var i = 0; i < Count; i++)
            {
                if (!Walkable[i]) continue;
                var d = (Center(i) - p).sqrMagnitude;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        public static Vector3 InfectionCenter(int patch) => new Vector3(
            (patch % InfectionWidth + .5f) * InfectionCellSize - HalfWidth, 0f,
            (patch / InfectionWidth + .5f) * InfectionCellSize - HalfDepth);

        public static int InfectionCell(Vector3 p)
        {
            var x = Mathf.FloorToInt((p.x + HalfWidth) / InfectionCellSize);
            var z = Mathf.FloorToInt((p.z + HalfDepth) / InfectionCellSize);
            return x < 0 || z < 0 || x >= InfectionWidth || z >= InfectionDepth ? -1 : z * InfectionWidth + x;
        }

        // A splash fills the circular footprint once, using the same patches
        // that a fairy can wash. Buildings and furniture have no scored floor.
        public void SpreadBomb(Vector3 impact)
        {
            int origin = InfectionCell(impact);
            if (origin < 0) return;
            int cx = origin % InfectionWidth, cz = origin / InfectionWidth;
            const int r = BombRadiusCells;
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(InfectionDepth - 1, cz + r); z++)
            for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(InfectionWidth - 1, cx + r); x++)
            {
                int dx = x - cx, dz = z - cz;
                if (dx * dx + dz * dz > r * r) continue;
                int cell = (z / 2) * Width + x / 2;
                if (!CanStand(cell)) continue;
                SetLevel(z * InfectionWidth + x, 2);
                SetOccupied(cell, true);
            }
        }

        private void SetLevel(int patch, byte value)
        {
            var old = InfectionLevel[patch];
            if (old == value) return;
            InfectionScore += value - old;
            InfectionLevel[patch] = value;
            Dirty = true;
        }

        private void SetOccupied(int cell, bool occupied)
        {
            if (Infected[cell] == occupied) return;
            Infected[cell] = occupied;
            InfectedCount += occupied ? 1 : -1;
        }

        private static int PatchCorner(int cell) => 2 * (cell % Width + cell / Width * InfectionWidth);

        private bool Paint(int cell, byte level)
        {
            if (!CanStand(cell)) return false;
            int before = InfectionScore;
            int patch = PatchCorner(cell);
            SetLevel(patch, level);
            SetLevel(patch + 1, level);
            SetLevel(patch + InfectionWidth, level);
            SetLevel(patch + InfectionWidth + 1, level);
            SetOccupied(cell, level != 0);
            return before != InfectionScore;
        }

        public bool Infect(int cell) => Paint(cell, 2);
        public bool Clean(int cell) => Paint(cell, 0);

        public bool CleanPatch(int patch)
        {
            if ((uint)patch >= InfectionLevel.Length || InfectionLevel[patch] == 0) return false;
            SetLevel(patch, 0);
            int x = patch % InfectionWidth / 2, z = patch / InfectionWidth / 2;
            int corner = 2 * (z * InfectionWidth + x);
            if (InfectionLevel[corner] + InfectionLevel[corner + 1] +
                InfectionLevel[corner + InfectionWidth] + InfectionLevel[corner + InfectionWidth + 1] == 0)
                SetOccupied(z * Width + x, false);
            return true;
        }

        // Each bug owns its previous contacts. A glancing pass scores once, a direct
        // crossing fully stains the patch, and leaving lets the next pass score again.
        public void Spread(Vector3 position, HashSet<int> contacts)
        {
            footprint.Clear();
            int origin = Cell(position);
            if (!CanStand(origin)) { contacts.Clear(); return; }
            int room = MvpManor.RoomIndex(origin % Width, Depth - 1 - origin / Width);
            int patch = InfectionCell(position);
            int px = patch % InfectionWidth, pz = patch / InfectionWidth;
            int reach = Mathf.CeilToInt(SpreadRadius / InfectionCellSize);
            position.y = 0;
            for (int z = Mathf.Max(0, pz - reach); z <= Mathf.Min(InfectionDepth - 1, pz + reach); z++)
            for (int x = Mathf.Max(0, px - reach); x <= Mathf.Min(InfectionWidth - 1, px + reach); x++)
            {
                int index = z * InfectionWidth + x;
                var center = InfectionCenter(index);
                float distanceSq = (center - position).sqrMagnitude;
                if (distanceSq > SpreadRadius * SpreadRadius) continue;
                int cell = z / 2 * Width + x / 2;
                if (!CanStand(cell) || MvpManor.RoomIndex(x / 2, Depth - 1 - z / 2) != room
                    || !LineClear(position, center)) continue;
                footprint.Add(index);
                var old = InfectionLevel[index];
                if (old == 2) continue;
                var core = distanceSq <= CoreRadius * CoreRadius;
                if (contacts.Contains(index) && (!core || old == 0)) continue;
                SetLevel(index, core ? (byte)2 : (byte)(old + 1));
                SetOccupied(cell, true);
            }
            contacts.Clear();
            contacts.UnionWith(footprint);
        }

        public void Reset()
        {
            Array.Clear(Infected, 0, Count);
            Array.Clear(InfectionLevel, 0, InfectionLevel.Length);
            InfectedCount = InfectionScore = 0;
            Dirty = true;
        }

        // Four 2-bit patches per navigation cell. Every packet is a complete 2,400-byte
        // floor, so catching up or skipping a snapshot requires no earlier deltas.
        internal void WriteInfection(BinaryWriter writer)
        {
            for (int cell = 0; cell < Count; cell++)
            {
                int p = PatchCorner(cell);
                packedFloor[cell] = (byte)(InfectionLevel[p] | InfectionLevel[p + 1] << 2 |
                    InfectionLevel[p + InfectionWidth] << 4 | InfectionLevel[p + InfectionWidth + 1] << 6);
            }
            writer.Write(packedFloor);
        }

        internal void ReadInfection(BinaryReader reader)
        {
            int offset = 0;
            while (offset < Count)
            {
                int n = reader.Read(packedFloor, offset, Count - offset);
                if (n == 0) throw new InvalidDataException("Incomplete infection map.");
                offset += n;
            }
            // Reject the reserved value 3 and unwalkable stains before mutating the grid.
            for (int cell = 0; cell < Count; cell++)
            {
                int bits = packedFloor[cell];
                if ((bits & (bits >> 1) & 0x55) != 0 || (bits != 0 && !Walkable[cell]))
                    throw new InvalidDataException("Invalid infection map.");
            }
            for (int cell = 0; cell < Count; cell++)
            {
                int bits = packedFloor[cell];
                if (bits == 0 && !Infected[cell]) continue;
                int p = PatchCorner(cell);
                SetLevel(p, (byte)(bits & 3));
                SetLevel(p + 1, (byte)((bits >> 2) & 3));
                SetLevel(p + InfectionWidth, (byte)((bits >> 4) & 3));
                SetLevel(p + InfectionWidth + 1, (byte)(bits >> 6));
                SetOccupied(cell, bits != 0);
            }
        }

        public IEnumerable<int> Neighbors(int cell)
        {
            if (!CanStand(cell)) yield break;
            for (var i = 0; i < degree[cell]; i++) yield return edges[cell * 4 + i];
        }

        public List<Vector3> Path(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            Path(from, to, path);
            return path;
        }

        public void Path(Vector3 from, Vector3 to, List<Vector3> path)
        {
            path.Clear();
            var start = Nearest(from);
            var end = Nearest(to);
            if (start < 0 || end < 0) return;
            searchId++;
            visited[start] = searchId;
            queue[0] = start;
            var length = 1;
            for (var n = 0; n < length && visited[end] != searchId; n++) Expand(queue[n], ref length);
            if (visited[end] != searchId) return;
            for (var cell = end; cell != start; cell = previous[cell]) path.Add(Center(cell));
            path.Reverse();
        }

        // Choose one of the clean cells a few steps away, so successive bugs take different routes.
        public int FindCleanTarget(Vector3 from, System.Random random)
        {
            var start = Nearest(from);
            if (start < 0 || degree[start] == 0) return -1;
            var fallback = edges[start * 4 + random.Next(degree[start])];
            if (InfectedCount == WalkableCount) return fallback;
            searchId++;
            visited[start] = searchId;
            queue[0] = start;
            var length = 1;
            var distance = random.Next(3, 8);
            var choice = -1;
            var options = 0;
            for (var n = 0; n < length; distance--)
            {
                var layerEnd = length;
                for (; n < layerEnd; n++)
                {
                    var cell = queue[n];
                    if (cell != start && !Infected[cell] && random.Next(++options) == 0) choice = cell;
                    Expand(cell, ref length);
                }
                if (distance <= 0 && choice >= 0) return choice;
            }
            return choice >= 0 ? choice : fallback;
        }

        // Visibility on the navigation grid is planar even while an actor jumps.
        public bool LineClear(Vector3 a, Vector3 b)
        {
            a.y = b.y = .8f;
            return !Physics.Linecast(a, b, ObstacleMask, QueryTriggerInteraction.Ignore);
        }
    }
}
