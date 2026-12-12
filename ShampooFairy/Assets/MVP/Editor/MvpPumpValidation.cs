using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using static ShampooFairy.Mvp.MvpGrid;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        // Use the same mouse delta as real play to sweep through a known row of patches.
        static void PointAt(Vector3 target, ushort buttons = 0)
        {
            var cam = match.ViewCamera.transform;
            var desired = Quaternion.LookRotation(target - cam.position).eulerAngles;
            var current = cam.eulerAngles;
            Input(buttons:buttons, dx:Mathf.DeltaAngle(current.y, desired.y) / match.MouseSensitivity,
                dy:-Mathf.DeltaAngle(current.x, desired.x) / match.MouseSensitivity);
        }

        static void CheckStream()
        {
            var water = match.Art.Stream;
            Require(water.GetTexture("_Cascade")?.width == 2048 && water.GetTexture("_Splash")?.width == 2048,
                "waterfall and splash use the two 64-frame VFX atlases");
            var stream = match.GetComponentsInChildren<MeshRenderer>().Single(r => r.sharedMaterial == water);
            Require(water.shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(water.shader) &&
                !stream.GetComponentInChildren<LineRenderer>(), "one connected spray mesh and a supported water shader");

            // Compare exactly the same pose with and without water. Require a thick,
            // connected flow at the bottom and a broader curtain near the reticle.
            Color32[] dry = null;
            stream.enabled = false;
            try { Capture(match.ViewCamera, "Manor-pump-background", t => dry = t.GetPixels32()); }
            finally { stream.enabled = true; }
            int throat = 0, fan = 0, width = 0;
            Capture(match.ViewCamera, "Manor-pump", t =>
            {
                var wet = t.GetPixels32();
                int Width(float y)
                {
                    int row = (int)(t.height * y) * t.width;
                    int longest = 0, run = 0;
                    for (int x = 0; x < t.width; x++)
                    {
                        var a = dry[row+x];
                        var b = wet[row+x];
                        int delta = Mathf.Abs(a.r-b.r) + Mathf.Abs(a.g-b.g) + Mathf.Abs(a.b-b.b);
                        run = delta > 30 ? run + 1 : 0;
                        longest = Mathf.Max(run, longest);
                    }
                    return longest;
                }
                width = t.width;
                throat = Width(.10f);
                fan = Width(.38f);
            });
            Require(throat > width * .30f && fan > width * .34f && fan > throat * 1.5f,
                $"unbroken water widens from {throat}px to {fan}px");
        }

        static void CheckCleanseBlock()
        {
            var m = match;
            m.BeginRound(4, 1, 1, 5, 4);
            m.BotsEnabled = false;
            var virus = m.Selected;
            var fairy = m.Actors[0];
            var grid = m.Grid;
            var start = Point(32.5f, 11.5f);
            var goal = start + Vector3.right * 3;
            var chest = goal + Vector3.up * .30f;
            virus.Teleport(start);
            virus.Face(goal);
            fairy.Teleport(goal);
            m.Select(virus);
            Input();

            // Furniture and walls must stop a click even with a target on the reticle.
            var screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
            screen.layer = 8;
            screen.transform.position = start + Vector3.right * 1.5f + Vector3.up * .6f;
            screen.transform.localScale = new Vector3(.2f, 1.5f, 1.5f);
            Physics.SyncTransforms();
            PointAt(chest, 1);
            Require(!m.TargetingFairy && !fairy.CleanseBlocked, "obstacle protects fairy from virus attack");
            screen.SetActive(false);
            Object.Destroy(screen);
            Input();
            fairy.Teleport(start + Vector3.right * 7);
            PointAt(fairy.transform.position + Vector3.up * .30f, 1);
            Require(!fairy.CleanseBlocked && virus.AttackRemaining == 0, "out of reach does not block or spend cooldown");
            Input();
            fairy.Teleport(goal);
            PointAt(chest, 1);
            Require(m.TargetingFairy && m.HitMarkerRemaining > 0 && fairy.CleanseBlockedRemaining == 20 &&
                m.Actors.Skip(1).All(a => !a.CleanseBlocked),
                $"one targeted fairy blocked for 20 seconds (target={m.TargetingFairy}, time={fairy.CleanseBlockedRemaining}, channel={virus.Channeling}, marker={m.HitMarkerRemaining})");
            Input();
            Sim(1);
            PointAt(chest, 1);
            Require(fairy.CleanseBlockedRemaining < 20 && virus.SkillRemaining == 0,
                "repeat click obeys cooldown independently of portal creation");
            fairy.Face(start);
            m.Select(fairy);
            Input();
            var bug = m.Bugs.Single();
            bug.Root.transform.position = goal - Vector3.right * 1.5f;
            PointAt(bug.Position + Vector3.up * .255f, 1);
            Require(m.RemovedBugs == 1 && fairy.CleanseBlocked && m.UseSkill(fairy, start),
                "block leaves bug removal and Q available");
            Input();
            var floorPoint = start + Vector3.right * .375f + Vector3.forward * .375f;
            int patch = InfectionCell(floorPoint);
            grid.Infect(Cell(floorPoint));
            float energy = fairy.Energy;
            PointAt(floorPoint + Vector3.up * .07f, 2);
            Require(!m.Spraying && grid.InfectionLevel[patch] == 2 && fairy.Energy == energy,
                "blocked mouse spray leaves energy and stain intact");
            Sim(398);
            Input();
            Input(Key.NumpadEnter);
            Require(fairy.CleanseBlocked && !m.Spraying && fairy.Energy == energy && grid.InfectionLevel[patch] == 2,
                "keypad Enter still blocked immediately before expiry");
            Sim(1);
            Input(Key.NumpadEnter);
            Require(!fairy.CleanseBlocked && !m.Spraying, "held key never auto-fires at 20 seconds");
            Input();
            Input(Key.Enter);
            Require(m.Spraying && grid.InfectionLevel[patch] == 0 && fairy.Energy < energy,
                "fresh press after 20 seconds cleans normally");
            Input();
        }

        static void CheckPump()
        {
            var m = match;
            m.BeginRound(4,1,3,5,0);
            m.BotsEnabled = false;
            var actor = m.Selected;
            var grid = m.Grid;
            var start = Point(32.5f,11.5f);
            actor.Teleport(start);
            actor.Face(start + Vector3.right);
            m.Select(actor);
            Input();

            var bug = m.Bugs.Single();
            bug.Root.transform.position = start + new Vector3(3.6f,0,.51f);
            PointAt(start + new Vector3(3.6f,.25f,0));
            Require(m.TargetingBug, "slight miss still acquires a visible moving bug");
            bug.Root.transform.position += Vector3.forward * .20f;
            Input(buttons:1);
            Require(!m.Bugs.Contains(bug), "short aim grace catches a moving target");
            Input();
            Sim(12);

            for (int x=33;x<=38;x++)
            for (int row=10;row<=12;row++) grid.Infect(Cell(Point(x+.5f,row+.5f)));
            // Aim far enough apart for the second target to start outside the 72-degree fan.
            var first = InfectionCell(start + new Vector3(3.375f,0,1.875f));
            var last = first - 5 * InfectionWidth;
            var untouched = first - 2;
            Vector3 AimAt(int i) => InfectionCenter(i) + Vector3.up * .07f;
            PointAt(AimAt(first),2);
            Require(m.Spraying && grid.InfectionLevel[first]==0 && grid.InfectionLevel[last]>0 &&
                grid.InfectionLevel[untouched]>0, "first splash cleans its impact area only");
            Require(grid.InfectionLevel[first+InfectionWidth]==0 && grid.InfectionLevel[first-InfectionWidth]==0 &&
                grid.InfectionLevel[first-3*InfectionWidth]==0,
                "a stationary shot spans both sides and reaches 2.25m across the floor");
            PointAt(AimAt(last),2);
            Require(Enumerable.Range(0,6).All(i=>grid.InfectionLevel[first-i*InfectionWidth]==0) &&
                grid.InfectionLevel[untouched]>0 && grid.InfectionLevel[last+2]>0,
                "swept fan leaves no gaps and preserves ink outside the spread");
            Sim(1);
            CheckStream();
            for (int i=0;i<22;i++) Input(buttons:2);
            float remaining=actor.Energy;
            Require(m.PumpNeedsRelease && !m.Spraying && m.PumpFraction==0 &&
                Mathf.Abs(remaining - (100 - m.Settings.pumpDuration * m.Settings.pumpEnergyPerSecond))<.005f,
                "a held press is capped at one dose");
            PointAt(AimAt(untouched),2);
            Require(grid.InfectionLevel[untouched]>0 && actor.Energy==remaining,
                "holding over clean or fresh patches never starts another pump");
            Input();
            Require(!m.PumpNeedsRelease && m.PumpFraction==1,"release primes the next press");
            Input(buttons:2);
            Require(m.Spraying && grid.InfectionLevel[untouched]==0,"second press cleans again");
            Input();
            Require(!m.Spraying && Mathf.Abs(remaining-actor.Energy-.05f*m.Settings.pumpEnergyPerSecond)<.001f,
                "early release charges only the time pressed");
            Require(!m.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial == m.Art.Stream),
                "releasing the button hides the water");
            float beforeEnter = actor.Energy;
            Input(Key.Enter);
            Require(m.Spraying && m.Selected == actor, "Enter sprays without switching teams");
            for (int i=0;i<22;i++) Input(Key.Enter);
            Input(Key.Enter, 2);
            Input(buttons:2);
            Require(m.PumpNeedsRelease && !m.Spraying &&
                Mathf.Abs(beforeEnter - actor.Energy - m.Settings.pumpDuration * m.Settings.pumpEnergyPerSecond) < .005f,
                "holding Enter and overlapping right click cannot dispense a second dose");
            Input();
            Input(Key.NumpadEnter);
            Require(m.Spraying && m.Selected == actor, "numpad Enter starts a fresh pump after release");
            Input();
            Require(!m.Spraying && !m.PumpNeedsRelease, "releasing numpad Enter stops the pump");
            Input(buttons:2);
            Input(Key.C,2);
            Require(!m.Spraying && m.Overview,"map interrupts active spray");
            Input(buttons:2);
            Input(Key.C,2);
            Require(!m.Spraying,"holding through map never restarts a dose");
            Input();
            int score=grid.InfectionScore;
            PointAt(start+new Vector3(2,4,0),2);
            Require(!m.AimingAtFloor && grid.InfectionScore==score,"aiming into the air leaves the floor intact");
            Input();

            // Block the centre of the sheet. Water on either side should still hit the floor.
            int middle = InfectionCell(start + new Vector3(3.375f,0,.375f));
            foreach (int patch in new[]{middle, middle-InfectionWidth, middle+InfectionWidth})
                grid.Infect(Cell(InfectionCenter(patch)));
            var post = new GameObject("Spray test post") { layer = 8 };
            post.AddComponent<BoxCollider>().size = new Vector3(.18f,2f,.18f);
            post.transform.position = Vector3.Lerp(start,InfectionCenter(middle),.5f) + Vector3.up;
            Physics.SyncTransforms();
            PointAt(AimAt(middle),2);
            Require(!m.AimingAtFloor && grid.InfectionLevel[middle]>0 &&
                grid.InfectionLevel[middle-InfectionWidth]==0 && grid.InfectionLevel[middle+InfectionWidth]==0,
                "a narrow obstacle blocks only the middle of the fan");
            post.SetActive(false);
            Object.Destroy(post);
            Input();

            PointAt(start + new Vector3(1.2f, .07f, 0), 2);
            Capture(m.ViewCamera, "Manor-pump-near");
            PointAt(start + new Vector3(4.85f, .07f, 0), 2);
            Capture(m.ViewCamera, "Manor-pump-far");
            Input();

            // With 20 ms of liquid left in a 50 ms input frame the far end of
            // the move must remain stained, even if a refill arrives while held.
            grid.Infect(Cell(InfectionCenter(untouched)));
            PointAt(start + new Vector3(4.85f, .07f, 0), 2);
            actor.Energy = .02f * m.Settings.pumpEnergyPerSecond;
            PointAt(AimAt(untouched), 2);
            Require(m.PumpNeedsRelease && grid.InfectionLevel[untouched] > 0,
                "partial final frame stops before the end of the sweep");
            actor.Energy = 100;
            Input(buttons:2);
            Require(!m.Spraying && grid.InfectionLevel[untouched] > 0 && actor.Energy == 100,
                "refill while held does not start another pump");
            Input();

            // The solid wall between the bath and east bedroom must block both actions.
            float xWall=Enumerable.Range(51,8).Select(i=>i+.5f).First(x =>
                grid.CanStand(Cell(Point(x,14.5f))) && grid.CanStand(Cell(Point(x,15.5f))));
            var front=Point(xWall,14.5f);
            var behind=Point(xWall,15.5f);
            actor.Teleport(front);
            actor.Face(behind);
            m.Select(actor);
            var hidden=m.SpawnBug(m.Portals.First(p=>p.Active));
            hidden.Root.transform.position=behind;
            Require(grid.Infect(Cell(behind)), "stained test floor on the far side of the wall");
            Input();
            PointAt(behind + Vector3.up*.25f,1);
            Require(m.Bugs.Contains(hidden) && !m.TargetingBug,"wall blocks assisted click");
            PointAt(behind + Vector3.up*.07f,2);
            Require(!m.AimingAtFloor && grid.Infected[Cell(behind)],$"wall blocks shampoo spray at {xWall}, end {m.Aim}");
            Input();
            Input(Key.Space);
            for (int i=0;i<4;i++) Input();
            PointAt(behind+Vector3.up*.07f,2);
            Require(actor.Airborne && m.ViewCamera.transform.position.y>1.12f &&
                !m.AimingAtFloor && grid.Infected[Cell(behind)], "jumping does not let the fan rinse through a wall");
            Input();
            actor.Energy=.1f;
            Input(buttons:2);
            Require(m.PumpNeedsRelease && actor.Energy<=.0001f,"low energy stops the pump");
            Input();
        }
    }
}
