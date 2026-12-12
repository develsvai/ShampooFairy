using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static ShampooFairy.Mvp.MvpManor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CheckBomb()
        {
            var m = match;
            m.BeginRound(4, 2, 1, 5, 4);
            m.BotsEnabled = false;
            var grid = m.Grid;
            var virus = m.Selected;
            var start = Point(32.5f, 11.5f);
            var spot = start + Vector3.right * 3;
            var center = InfectionCenter(InfectionCell(spot));
            grid.SpreadBomb(center);
            int expected = 0, edge = 0;
            for (int i = 0; i < grid.InfectionLevel.Length; i++)
            {
                Vector3 p = InfectionCenter(i);
                float d = Vector3.Distance(p, center);
                bool inside = d <= 15 && grid.CanStand(Cell(p));
                if (inside && d == 15) edge++;
                if (inside) expected += 2;
                if (grid.InfectionLevel[i] != (inside ? 2 : 0))
                    throw new System.InvalidOperationException($"Incorrect splash at patch {i} distance {d}");
            }
            grid.SpreadBomb(center);
            Require(edge > 0 && expected > 0 && grid.InfectionScore == expected &&
                grid.InfectedCount == grid.Infected.Count(x => x),
                "exact 20-patch radius includes edge, excludes obstacles and never double scores");
            Require(grid.CleanPatch(InfectionCell(center)) && grid.InfectionScore == expected - 2,
                "fairy can wash a splash patch normally");
            grid.Reset();
            virus.Teleport(start);
            virus.Face(spot);
            m.Select(virus);
            Input();
            Input(Key.R);
            Sim(15);
            Require(virus.Bombs == 0 && grid.InfectionScore == 0, "no splash with empty inventory");
            var portal = m.Portals.Single();
            virus.AttackRemaining = 5;
            for (int i = 1; i <= 20; i++)
            {
                var bug = m.Bugs.FirstOrDefault() ?? m.SpawnBug(portal);
                bug.Root.transform.position = spot;
                Input();
                PointAt(spot + Vector3.up * .255f, 1);
                if (virus.CapturedBugs != i % 10 || virus.Bombs != i / 10 || m.Bugs.Contains(bug))
                    throw new System.InvalidOperationException($"Inventory mismatch at capture {i}");
                Sim(4);
                if (m.AttackBug(virus, bug)) throw new System.InvalidOperationException("Duplicate capture");
            }
            Require(m.Actors.Last().Bombs == 0 && m.RemovedBugs == 0 && virus.Bombs == 2,
                "20 clicks earn two personal charges, independent of fairy score and attack cooldown");
            portal.Active = false;
            var fairy = m.Actors[0];
            fairy.Teleport(spot);
            m.Actors[1].Teleport(spot + Vector3.right * 1.5f);
            var chest = spot + Vector3.up * .30f;
            var wall = new GameObject("Bubble test wall") { layer = 8 };
            wall.transform.position = start + Vector3.right * 1.5f + Vector3.up;
            wall.AddComponent<BoxCollider>().size = new Vector3(.2f, 2, 1);
            Physics.SyncTransforms();
            Input(Key.Enter);
            Require(virus.Bombs == 2 && virus.VirusAction.Thrown && m.BubbleEffectCount == 0,
                "Enter only plays a cosmetic throw even when the virus owns bombs");
            PointAt(chest, 2);
            Input(buttons: 2);
            Sim(7);
            Require(virus.Bombs == 1 && fairy.Alive && grid.InfectionScore > 0 && !fairy.CleanseBlocked,
                "one right press spends once, scenery stops the bubble and nearby fairies are safe");
            wall.SetActive(false);
            Object.Destroy(wall);
            Input();
            PointAt(chest);
            Input(Key.R);
            Input(Key.R);
            Require(virus.Bombs == 0 && fairy.Alive, "R throws before contact");
            m.Select(fairy);
            Input();
            Input(Key.Enter);
            Require(m.Spraying, "fairy is mid-pump before a direct hit");
            for (int i = 0; i < 8 && fairy.Alive; i++) Sim(1);
            var here = fairy.transform.position;
            m.UpdateCamera();
            Require(m.Spectating && fairy.RespawnRemaining == 30 && !fairy.Controller.enabled &&
                !m.Spraying && m.Actors.Skip(1).All(a => a.Alive), "direct hit alone interrupts spray for 30s");
            Require(m.SpectatorTarget == m.Actors[1] && m.FirstPerson &&
                Vector3.Distance(m.ViewCamera.transform.position, m.Actors[1].transform.position + Vector3.up * .48f) < .01f,
                "camera follows the next living teammate");
            Input(Key.D);
            m.UpdateCamera();
            Require(m.SpectatorTarget == m.Actors[2] && m.Selected == fairy, "cycle spectator without changing seat");
            Input(Key.A);
            Input(Key.T);
            Input(Key.Tab);
            m.UpdateCamera();
            Require(m.Playing2D && m.Spectating && m.SpectatorTarget == m.Actors[1],
                "2D spectator keeps the living teammate and the original seat");
            Input();
            Input(Key.Tab);
            m.UpdateCamera();
            Require(m.FirstPerson && m.Spectating, "3D spectator view returns without reviving");
            Input(Key.W, 2);
            Input(Key.Q);
            Require(m.SpectatorTarget == m.Actors[1] && m.Selected == fairy && !m.Spraying &&
                fairy.SkillRemaining == 0 && fairy.transform.position == here, "spectator cannot act or switch teams");
            for (int i = 1; i < 4; i++) m.Actors[i].KnockOut(.25f);
            m.UpdateCamera();
            Require(!m.FirstPerson && m.SpectatorTarget == null, "overview when all teammates are down");
            Sim(599);
            m.UpdateCamera();
            Require(m.Spectating && m.FirstPerson && m.SpectatorTarget != null,
                "returns to a teammate and remains down until 30 seconds");
            Sim(1);
            m.UpdateCamera();
            Require(fairy.Alive && !m.Spectating && m.SpectatorTarget == null && fairy.Controller.enabled &&
                fairy.transform.position == here && m.FirstPerson, "same-place revival at 30s with camera and controls restored");
            Input();
            Input(Key.Space);
            Require(fairy.Airborne, "revived player can jump");
            Input();
            virus.Bombs = 1;
            m.BeginRound(4, 1, 1, 5, 4);
            Require(m.Selected.Bombs == 0 && m.Selected.CapturedBugs == 0 && grid.InfectionScore == 0,
                "rematch clears inventory, spectators and contamination");
        }
    }
}
