using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static ShampooFairy.Mvp.MvpManor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static Mesh[] SlimeMeshes(MvpMatch world) => world.GetComponentsInChildren<MeshFilter>()
            .Select(f => f.sharedMesh).Where(m => m && m.name == "Live contamination" && m.vertexCount > 0).ToArray();

        static void CheckSlime()
        {
            var m = match;
            m.BeginRound(4, 1, 3, 5, 0);
            m.BotsEnabled = false;
            var start = Point(32.5f, 11.5f);
            m.Selected.Teleport(start);
            m.Selected.Face(start + Vector3.right);
            m.Select(m.Selected);
            Input();
            var trail = new HashSet<int>();
            m.Grid.Spread(start + new Vector3(1.875f, 0, -.375f), trail);
            m.Grid.Spread(start + new Vector3(2.625f, 0, .375f), trail);
            int score = m.Grid.InfectionScore;
            Sim(1);
            var shader = Resources.Load<Shader>("ManorSlime");
            var pools = m.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial &&
                r.sharedMaterial.shader == shader).ToArray();
            Require(shader && shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(shader) &&
                pools.Length > 0 && pools.All(r => !r.TryGetComponent<Collider>(out _)),
                "supported slime shader and no extra movement or targeting colliders");
            var vertices = SlimeMeshes(m).SelectMany(mesh => mesh.vertices).ToArray();
            Require(vertices.Any(v => v.y < .005f) && vertices.Any(v => v.y > .1f) &&
                vertices.All(v => v.y < .2f) && m.Grid.InfectionScore == score,
                "slime rolls down to the floor, bubbles rise below bug aim height, score stays intact");
            var levels = (Texture2D)pools.First().sharedMaterial.GetTexture("_Levels");
            Require(levels.GetRawTextureData<byte>().ToArray().SequenceEqual(m.Grid.InfectionLevel.Select(v => (byte)(v * 127))),
                "light and heavy contamination reach the material with the same footprint");
            var bug = m.Bugs.Single().Root.transform;
            bug.position = start + new Vector3(2.45f, 0, .29f);
            bug.forward = (start - bug.position).normalized;
            PointAt(start + new Vector3(1.46f, .07f, 0));
            Capture(m.ViewCamera, "Manor-slime");
            PointAt(start + new Vector3(.91f, .07f, -.21f));
            Capture(m.ViewCamera, "Manor-slime-close");

            // Leave one patch shared by four render chunks, then wash it.
            var grid = m.Grid;
            grid.Reset();
            int patch = Enumerable.Range(0, grid.InfectionLevel.Length).First(i =>
                i % InfectionWidth % 12 == 11 && i / InfectionWidth % 12 == 11 &&
                grid.CanStand(Cell(InfectionCenter(i))));
            grid.Infect(Cell(InfectionCenter(patch)));
            grid.CleanPatch(patch - 1);
            grid.CleanPatch(patch - InfectionWidth);
            grid.CleanPatch(patch - InfectionWidth - 1);
            Sim(1);
            Require(grid.InfectionScore == 2 && SlimeMeshes(m).Length == 4,
                "one isolated patch joins across all four chunk corners");
            grid.CleanPatch(patch);
            Sim(1);
            Require(SlimeMeshes(m).Length == 0 && grid.InfectionScore == 0 &&
                levels.GetRawTextureData<byte>().ToArray().All(v => v == 0),
                "cleaning the last patch removes every rim, bubble, shadow and depth sample");
        }
    }
}
