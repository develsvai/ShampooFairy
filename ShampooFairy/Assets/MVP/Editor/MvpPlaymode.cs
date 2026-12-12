using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static ShampooFairy.Mvp.MvpManor;
using static ShampooFairy.Mvp.MvpGrid;

namespace ShampooFairy.Mvp.Editor
{
    [InitializeOnLoad]
    public static partial class MvpValidation
    {
        const string Pending = "Manor.Validation";
        static MvpMatch match;
        static Keyboard keyboard;
        static Mouse mouse;
        static readonly StringBuilder Results = new StringBuilder();

        static MvpValidation()
        {
            if (Application.isBatchMode) EditorApplication.playModeStateChanged += OnMode;
        }

        // Run without -quit. Unity exits after returning to Edit mode.
        public static void TestBatch()
        {
            if(!Application.isBatchMode) throw new Exception("Use a disposable project.");
            EditorSceneManager.OpenScene(MvpBuilder.Path);
            CheckFurniture();
            SessionState.SetInt(Pending,1);
            EditorApplication.isPlaying=true;
        }

        public static void TestLanBatch()
        {
            SessionState.SetBool(Pending + ".lan", true);
            TestBatch();
        }

        static void OnMode(PlayModeStateChange mode)
        {
            if(SessionState.GetInt(Pending,0)==0)return;
            if(mode==PlayModeStateChange.EnteredEditMode)
            {
                int status=SessionState.GetInt(Pending,1);
                SessionState.EraseInt(Pending);
                EditorApplication.Exit(status==2?0:1);
            }
            if(mode!=PlayModeStateChange.EnteredPlayMode)return;
            try
            {
                match=UnityEngine.Object.FindAnyObjectByType<MvpMatch>();
                match.enabled=false;
                Application.runInBackground=true;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard=InputSystem.AddDevice<Keyboard>("ManorTests");
                mouse=InputSystem.AddDevice<Mouse>("ManorTests");
                InputSystem.EnableDevice(keyboard);
                InputSystem.EnableDevice(mouse);
                // The v24 camera regression suite explicitly exercises first-person mode.
                match.SetView2D(false, false);
                Input(); Input();
                CheckLayout();
                CheckSpread();
                CheckControls();
                CheckMovement();
                CheckMinimapHeading();
                CheckJump();
                CheckSlime();
                CheckPump();
                CheckCleanseBlock();
                CheckBomb();
                CheckSound();
                CheckVirusActions();
                CheckPortals();
                CheckRespawnProtection();
                CheckModels();
                CheckRound();
                if (SessionState.GetBool(Pending + ".lan", false))
                {
                    SessionState.EraseBool(Pending + ".lan");
                    CheckLan();
                }
                SessionState.SetInt(Pending,2);
                Results.AppendLine("MVP_PLAY_OK");
            }
            catch(Exception e){Results.AppendLine(e.ToString());Debug.LogException(e);}
            finally
            {
                File.WriteAllText("Logs/MVP-tests.txt",Results.ToString());
                Debug.Log(Results.ToString());
                EditorApplication.isPlaying=false;
            }
        }

        static void Require(bool ok,string context)
        {
            if(!ok)throw new InvalidOperationException(context);
            Results.AppendLine("PASS  "+context);
        }

        static void SetDevices(Key key=Key.None, ushort buttons=0, float dx=0,float dy=0)
        {
            InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
            InputSystem.QueueStateEvent(mouse,new MouseState{buttons=buttons,delta=new Vector2(dx,dy)});
            InputSystem.Update();
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
        }

        static void Input(Key key=Key.None, ushort buttons=0, float dx=0,float dy=0)
        {
            SetDevices(key, buttons, dx, dy);
            match.HandleInput(.05f);
        }

        static void Sim(int frames)
        {
            for(int n=0;n<frames;n++)match.Tick(.05f);
        }

        static void CheckLayout()
        {
            var m=match;
            var graph=m.Grid;
            var ids=Enumerable.Range(0,graph.Walkable.Length).Where(graph.CanStand).ToArray();
            var rooms=ids.Select(i=>RoomName(Center(i))).Distinct().Count();
            int links=ids.SelectMany(i=>graph.Neighbors(i).Select(j=>(i,j)))
                .Count(pair=>pair.i<pair.j && RoomName(Center(pair.i))!=RoomName(Center(pair.j)));
            Require(rooms==30 && links>=38,$"{rooms} rooms connected, {links} cross-room edges, {ids.Length} playable cells");
            var points=m.PortalPoints.Concat(m.FairySupplies).Concat(m.VirusSupplies).Append(m.VirusSpawn);
            Require(m.PortalPoints.Length==50 && points.Distinct().Count()==63 &&
                points.All(p=>graph.CanStand(Cell(p))&&graph.Path(m.FairySpawn,p).Count>0),"50 portal candidates, 12 supplies and virus spawn reachable");
            Require(m.FirstPerson && m.Interior.activeSelf && !m.ViewCamera.orthographic && !m.Selected.Visual.gameObject.activeSelf,"first-person camera and interior active");
            Require(m.Actors.All(a=>a==m.Selected || Mathf.Abs(a.Spawn.z-m.FairySpawn.z)>.5f || a.IsVirus),
                "fairies leave the starting sightline to the first portal clear");
            Require(m.ViewCamera.transform.childCount==0 && m.Actors.Where(a=>!a.IsVirus).All(a=>a.Visual.localScale.x<=.11f)
                && m.ViewCamera.transform.position.y<.55f
                && m.Portals.All(p=>p.Root.transform.localScale.x<.35f)
                && m.Pickups.All(p=>p.Root.transform.localScale.x<.25f),"miniature eye level, fairies, items and portals");
            Capture(m.ViewCamera,"Manor-first-person");
            CaptureFurniture(m.ViewCamera);
        }

        static void CheckSpread()
        {
            var grid=match.Grid;
            var contacts=new System.Collections.Generic.HashSet<int>();
            var patch=InfectionCell(Point(34.5f,11.5f));
            var point=InfectionCenter(patch);
            grid.Spread(point,contacts);
            Require(grid.InfectionLevel[patch]==2 && grid.InfectionLevel[patch+1]==1 &&
                grid.InfectionScore==10 && Mathf.Approximately(grid.InfectionRatio,10f/(8*grid.WalkableCount)),
                $"v10 core 2 / fringe 1 and weighted denominator (score {grid.InfectionScore}, cells {contacts.Count})");
            grid.Spread(point,contacts);
            Require(grid.InfectionScore==10,"continuous contact does not repeatedly stain");
            grid.Spread(point,new System.Collections.Generic.HashSet<int>());
            Require(grid.InfectionScore==18,"a different bug can deepen the fringe");
            grid.Reset();
            contacts.Clear();
            grid.Spread(point,contacts);
            grid.Spread(Point(37.5f,11.5f),contacts);
            grid.Spread(point,contacts);
            Require(grid.InfectionLevel[patch+1]==2,"re-entering a patch deepens its stain");
            grid.Reset();
        }

        static void CheckControls()
        {
            var m=match;
            var actor=m.Selected;
            var camera=m.ViewCamera.transform;
            m.BotsEnabled=false;
            var start=actor.transform.position;
            var forward=MvpActor.Flat(camera.forward).normalized;
            Input(Key.W);
            float travel=Vector3.Dot(actor.transform.position-start,forward);
            Require(Mathf.Abs(travel-.4f)<.03f,$"camera-relative W movement {travel:F3} m / 50 ms");
            Input(dx:150,dy:70);
            Require(Mathf.Abs(Vector3.Angle(forward,MvpActor.Flat(camera.forward))-48.75f)<.1f && camera.forward.y>.2f,"mouse yaw and pitch at 2.5x sensitivity");
            var aim = camera.forward;
            m.HandleInput(.05f);
            Require((camera.forward - aim).sqrMagnitude < 1e-8f, "one mouse delta is applied only once per input update");
            Input(dx:1900,dy:-900);
            Input();
            Require((camera.forward - aim).sqrMagnitude < 1e-8f, "cursor warp is ignored without residual rotation");
            m.ResumePlay();
            Input(dx:130);
            Input(dx:120);
            Require((camera.forward - aim).sqrMagnitude < 1e-8f, "relocking the pointer absorbs delayed recenter events");
            Input(dx:10);
            Require(Mathf.Abs(Vector3.Angle(MvpActor.Flat(aim), MvpActor.Flat(camera.forward))-3.25f)<.02f,
                "normal mouse response resumes at the configured sensitivity");
            Input(Key.T);
            Require(m.Selected==actor,"T cannot switch team during the round");
            m.Select(m.Actors.First(a => a.IsVirus));
            Input(Key.Enter);
            Require(m.Selected.IsVirus && !m.Spraying,"Enter neither changes teams nor sprays as a virus");
            m.Select(actor);
            Require(m.Selected==actor,"editor fixture restores fairy");
            Input(Key.C);
            Require(m.Overview && !m.FirstPerson,"C overview");
            m.UpdateCamera();
            Capture(m.ViewCamera,"Manor-overview");
            Input();
            Input(Key.C);
            m.UpdateCamera();
            var before=m.Elapsed;
            Input(Key.Escape);
            Sim(10);
            Require(!m.Overview && m.MenuOpen && m.Elapsed==before,$"Esc pauses simulation (overview {m.Overview}, menu {m.MenuOpen}, elapsed {before} to {m.Elapsed})");
            Input();
            Input(Key.Escape);
            Input();

            actor.Teleport(Point(54.5f,11.5f));
            for(int n=0;n<25;n++)actor.Move(Vector3.right,.05f,m.Settings);
            Require(actor.transform.position.x<Point(56.9f,11.5f).x && actor.transform.position.x>Point(54.5f,11.5f).x,"bathtub blocks movement");
            actor.Teleport(Point(54.5f,12.5f));
            for(int n=0;n<24;n++)actor.Move(Vector3.back,.05f,m.Settings);
            Require(RoomName(actor.transform.position)==Names[17] && actor.transform.position.z<Point(54.5f,14f).z,"bathroom wall blocks movement");

            m.BeginRound(4,1,3,5,0);
            var bug=m.Bugs.Single();
            Sim(19);
            Require(m.Grid.InfectedCount==0 && Vector3.Distance(bug.Position,m.Portals.First(p=>p.Active).Position)>.1f,"moving bug, no early contamination");
            Sim(2);
            Require(m.Grid.InfectedCount>0 && m.Grid.InfectionScore>0,"one weighted footprint after one second");
            Capture(m.ViewCamera,"Manor-bug");
            actor=m.Selected;
            int cell=Cell(bug.Position);
            int from=m.Grid.Neighbors(cell).First();
            actor.Teleport(Center(from));
            actor.Face(bug.Position);
            m.Select(actor);
            float tilt=Mathf.Atan2(.225f,MvpActor.Flat(bug.Position-actor.transform.position).magnitude)*Mathf.Rad2Deg;
            Input(buttons:1,dy:(5-tilt)/m.Settings.mouseSensitivity);
            Require(m.Bugs.Count==0 && m.RemovedBugs==1,"one left click removes targeted bug");
            actor.Face(Center(cell));
            m.Select(actor);
            tilt=Mathf.Atan2(.41f,MvpActor.Flat(Center(cell)-actor.transform.position).magnitude)*Mathf.Rad2Deg;
            Input(buttons:2,dy:(5-tilt)/m.Settings.mouseSensitivity);
            Require(m.CleanedCells>=1 && actor.Energy<100 && !m.Grid.Infected[cell],"right click cleans in view direction");
            int cleaned=m.Grid.InfectionScore;
            Sim(30);
            Require(m.Grid.InfectionScore==cleaned,"no contamination without bugs");
        }

        static void CheckJump()
        {
            var m=match;
            m.BeginRound(4,1,3,5,0);
            m.BotsEnabled=false;
            var fairy=m.Selected;
            var camera=m.ViewCamera.transform;
            float floor=fairy.transform.position.y;
            Input(Key.Space,dy:-9f/m.MouseSensitivity);
            Sim(1);
            Require(m.Selected==fairy && fairy.Airborne && fairy.transform.position.y>floor+.15f,
                "Space jumps on the first frame without switching teams");
            float peak=0;
            for (int i=1; i<=19; i++)
            {
                Input(Key.Space);
                Sim(1);
                peak=Mathf.Max(peak,fairy.transform.position.y-floor);
                if (i!=5) continue;
                Require(Mathf.Abs(camera.position.y-fairy.transform.position.y-.48f)<.005f,
                    "first-person camera follows the jump");
                Capture(m.ViewCamera,"Manor-jump");
            }
            Require(Mathf.Abs(peak-m.Settings.jumpHeight)<.04f && !fairy.Airborne
                && Mathf.Abs(fairy.transform.position.y-floor)<.05f,
                $"held Space lands once without bouncing (peak {peak:F3}m)");
            Input();
            Input(Key.Space);
            Sim(1);
            var from=fairy.transform.position;
            Input(Key.W);
            Sim(1);
            Require(fairy.Airborne && MvpActor.Flat(fairy.transform.position-from).magnitude>.3f,
                "re-press after landing jumps again and WASD works in the air");
            for(int i=0; i<11; i++){ Input(i==4 ? Key.Space : Key.None); Sim(1); }
            Require(!fairy.Airborne, "pressing again in midair does not double jump");
            var virus=m.Actors.First(a => a.IsVirus);
            m.Select(virus);
            Input(Key.Space);
            Sim(1);
            Require(virus.IsVirus && virus.Airborne && Mathf.Abs(camera.position.y-virus.transform.position.y-.53f)<.005f,
                "virus has the same Space jump and its own eye height");
            m.Select(fairy);
            Sim(15);
            Require(!virus.Airborne && m.Selected==fairy,"switched actor lands with bots disabled");
            Input(Key.C);
            Input(Key.Space);
            Require(m.Overview && !fairy.Airborne && m.Selected==fairy, "map ignores jump");
            Input(Key.C);
            Input(Key.Escape);
            Input(Key.Space);
            Require(m.MenuOpen && !fairy.Airborne && m.Selected==fairy, "pause ignores jump");
            Input(Key.Escape);
            fairy.Teleport(Point(54.5f,13.5f));
            fairy.Face(Point(54.5f,16.5f));
            m.Select(fairy);
            Input(Key.Space);
            for (int i=0; i<16; i++){ Input(Key.W); Sim(1); }
            Require(!fairy.Airborne && fairy.transform.position.z>Point(54.5f,15).z,
                "jump cannot climb through the bathroom wall");
            m.BeginRound(4,1,3,5,0);
            Input(Key.Q);
            Sim(4);
            Capture(m.ViewCamera,"Manor-wave");
            Require(m.Selected.SkillRemaining>0 && m.Selected.Energy==80, "Q casts one shampoo wave");
        }

        static void CheckVirusActions()
        {
            var m = match;
            m.BeginRound(4,1,1,5,4);
            m.BotsEnabled = false;
            m.SetView2D(false, false);
            m.Bugs.Clear(); // Isolate cosmetic actions from creature stains.
            var virus = m.Selected;
            var start = Point(32.5f, 11.5f);
            virus.Teleport(start);
            virus.Face(start + Vector3.right);
            m.Select(virus);
            Input();
            var sprites = m.GetComponentsInChildren<SpriteRenderer>();
            var bat = sprites.Single(s => s.name == "Virus bat");
            var ball = sprites.Single(s => s.name == "Flying slime");
            var splash = sprites.Single(s => s.name == "Virus splash");
            void Shot(string phase)
            {
                m.UpdateCamera();
                Capture(m.ViewCamera, "Virus-" + phase);
            }
            m.ViewCamera.aspect = 1.6f;
            Shot("ready");
            Require(bat.enabled && !ball.enabled && !splash.enabled, "virus holds the short bat at rest");
            Input(buttons:1);
            Sim(3);
            Shot("swing");
            Require(!splash.enabled && !virus.Channeling, "the swing precedes the mud impact");
            Input();
            Sim(3);
            Shot("mud");
            Require(splash.enabled && splash.sprite.name == "Mud", "bat throws a crown of mud");
            Sim(10);
            Input(buttons:2);
            Sim(9);
            Shot("flight");
            Require(ball.enabled && !splash.enabled && ball.transform.position.y > .6f,
                "slime ball arcs above the floor");
            Sim(11);
            Shot("pop");
            Require(!ball.enabled && splash.enabled && splash.sprite.name == "Pop",
                "landing switches from the ball to the comic burst");
            Sim(13);
            Input(buttons:2);
            m.UpdateCamera();
            m.ViewCamera.ResetAspect();
            Require(!splash.enabled && !ball.enabled && !virus.VirusAction.Busy && !m.Spraying &&
                m.Grid.InfectionScore == 0 && virus.Energy == 100 && m.PortalCharges == 5,
                "holding the button cannot repeat a throw, spend energy or infect the floor");
            Input();
            var dormant = m.AddPortal(start, false);
            virus.Teleport(dormant.Position + Vector3.right * 1.5f);
            virus.Face(dormant.Position);
            m.Select(virus);
            Input();
            PointAt(dormant.Position + Vector3.up * .37f, 1);
            Require(virus.Channeling && !virus.VirusAction.Busy, "an aimed dormant portal takes priority over a swing");
            Input();
        }

        static void CheckPortals()
        {
            var m=match;
            m.BeginRound(4,1,3,5,4);
            var virus=m.Selected;
            var portal=m.Portals.First(p=>!p.Active);
            virus.Teleport(portal.Position);
            Input(Key.E);
            Input(Key.Space);
            Require(virus.Channeling && !virus.Airborne && m.Selected==virus, "portal opening prevents jump");
            Input(Key.W);
            Sim(195);
            Require(virus.Channeling && !portal.Active && MvpActor.Flat(virus.transform.position)==portal.Position,"opening locks movement for ten seconds");
            int count=m.Bugs.Count;
            Sim(6);
            Require(portal.Active && m.Bugs.Count==count+1,"activation immediately spawns a bug");
            Require(portal.OpenModel.activeSelf && !portal.ClosedModel.activeSelf,
                "activation replaces the inactive model with the open portal");
            var bleach=m.Actors[3];
            bleach.Teleport(portal.Position);
            m.Select(bleach);
            Input();
            Input(Key.E);
            Sim(62);
            Require(portal.Sealed && !portal.Active && m.Bugs.Count>=count+1 && !m.BeginChannel(virus,portal) && m.SpawnBug(portal)==null,"permanent seal preserves existing bugs");
            Require(!portal.OpenModel.activeSelf && !portal.ClosedModel.activeSelf && portal.Halo.gameObject.activeInHierarchy,
                "sealed portal retains only the seal marker");
            virus.Teleport(m.PortalPoints.First(p=>m.Portals.All(q=>Vector3.Distance(q.Position,p)>6)));
            m.Select(virus);
            Input(Key.F);
            Require(virus.Channeling && m.PortalCharges==4 && virus.Energy==80,"F creates portal and consumes a charge");
            Require(virus.Channel.Created && virus.Channel.ClosedModel.activeSelf && !virus.Channel.OpenModel.activeSelf,
                "skill portal starts with the inactive prefab");
            var fairy=m.Actors[0];
            fairy.Teleport(Center(m.Grid.Neighbors(Cell(virus.transform.position)).First()));
            m.UseSkill(fairy,virus.transform.position);
            Require(virus.BlindRemaining>0 && virus.Hits==1,"shampoo disrupts virus");
            CheckFoam(virus, fairy);
            var soap=m.Actors[2];
            soap.Teleport(fairy.transform.position);
            m.UseSkill(soap,virus.transform.position);
            Require(!virus.Alive && !virus.Channeling,"soap suppresses, clearing reservation");
            virus.Timers(30);
            Require(virus.Alive && virus.transform.position==virus.Spawn,"virus returns at base");
            var supply=m.Pickups.First(p=>!p.Virus && p.Remaining<=0);
            Require(m.RefillAmount(fairy,m.VirusSpawn)>m.RefillAmount(fairy,m.FairySpawn)
                && m.Collect(fairy,supply) && fairy.Energy==100,"distance-based recharge");
            Require(m.Collect(fairy,m.Pickups.First(p=>p.Virus && p.Remaining<=0)) && fairy.Energy==100,"enemy item denial");
        }

        static void CheckRespawnProtection()
        {
            var m = match;
            m.BeginRound(4, 2, 1, 5, 0);
            m.BotsEnabled = false;
            var start = Point(32.5f, 11.5f);
            var goal = start + Vector3.right * 3;
            var virus = m.Actors[4];
            var second = m.Actors[5];
            Require(m.Actors.All(a => !a.Invulnerable && a.InvulnerableRemaining == 0),
                "new match starts without immunity");
            for (int i = 0; i < 4; i++) m.Actors[i].Teleport(start);
            virus.Teleport(goal);
            m.UseSkill(m.Actors[0], goal);
            m.UseSkill(m.Actors[2], goal);
            Require(!virus.Alive && !virus.Invulnerable, "normal suppression has no early immunity");
            Sim(600);
            Require(virus.Invulnerable && virus.InvulnerableRemaining == 10 &&
                virus.transform.position == virus.Spawn && !second.Invulnerable,
                "only the returning virus receives ten seconds at base");
            virus.Teleport(goal);
            for (int i = 0; i < 4; i++)
            {
                var fairy = m.Actors[i];
                m.Select(fairy);
                Require(m.UseSkill(fairy, goal) && virus.Alive && virus.Hits == 0 &&
                    virus.BlindRemaining == 0 && virus.SlowRemaining == 0 && m.HitMarkerRemaining == 0,
                    $"{fairy.DisplayName} cannot harm, blind, slow or suppress a protected virus");
            }
            Require(m.Actors[0].BoostRemaining > 0, "rinse still helps teammates during protection");
            Sim(100);
            second.Teleport(goal + Vector3.right);
            m.Select(m.Actors[1]);
            Require(m.UseSkill(m.Selected, goal) && second.Hits == 1 && second.SlowRemaining > 0 &&
                virus.Hits == 0 && virus.SlowRemaining == 0 && m.HitMarkerRemaining > 0,
                "one cast can hit an unprotected second virus independently");
            Sim(99);
            m.Select(m.Actors[3]);
            Require(m.UseSkill(m.Selected, goal) && virus.Invulnerable && virus.Alive,
                "bleach still blocked on the final protected tick");
            Sim(1);
            m.Select(m.Actors[0]);
            Require(!virus.Invulnerable && m.UseSkill(m.Selected, goal) &&
                virus.Hits == 1 && virus.BlindRemaining > 0 && m.HitMarkerRemaining > 0,
                "normal shampoo damage and foam resume after ten seconds");
        }

        static void CheckFoam(MvpActor virus, MvpActor fairy)
        {
            var m = match;
            m.ViewCamera.aspect = 1.6f;
            m.UpdateCamera();
            Require(m.FoamOnScreen, "shampoo blocks the hit player's vision during opening");
            m.Select(fairy);
            m.UpdateCamera();
            Require(!m.FoamOnScreen, "switching to an unaffected player clears the lens");
            m.Select(virus);
            Input(Key.C);
            m.UpdateCamera();
            Require(m.Overview && m.FoamOnScreen, "overview cannot bypass shampoo foam");
            Input();
            Input(Key.C);
            // Keep the camera pose identical through the splash, hold and release.
            Color32[] first = null, spreading = null, full = null, held = null, clearing = null, clear = null;
            m.UpdateCamera();
            Capture(m.ViewCamera, "Manor-foam-start", tex => first = tex.GetPixels32());
            virus.Timers(.18f);
            m.UpdateCamera();
            Capture(m.ViewCamera, "Manor-foam-spread", tex => spreading = tex.GetPixels32());
            virus.Timers(.50f);
            m.UpdateCamera();
            Capture(m.ViewCamera, "Manor-foam", tex => full = tex.GetPixels32());
            virus.Timers(virus.BlindRemaining * .7f);
            m.UpdateCamera();
            Capture(m.ViewCamera, "Manor-held", tex => held = tex.GetPixels32());
            virus.Timers(virus.BlindRemaining - .32f);
            m.UpdateCamera();
            Capture(m.ViewCamera, "Manor-clearing", tex => clearing = tex.GetPixels32());
            virus.Timers(.33f);
            m.UpdateCamera();
            int width = 0, height = 0;
            Capture(m.ViewCamera, "Manor-clear", tex => {
                width = tex.width;
                height = tex.height;
                clear = tex.GetPixels32();
            });
            m.ViewCamera.ResetAspect();
            float Covered(Color32[] shot, bool centerOnly = false)
            {
                int changed = 0, samples = 0;
                for (int i = 0; i < clear.Length; i++)
                {
                    if (centerOnly && (Mathf.Abs(i % width - width / 2) > width / 4 ||
                                       Mathf.Abs(i / width - height / 2) > height / 4)) continue;
                    samples++;
                    if (Mathf.Abs(clear[i].r - shot[i].r) + Mathf.Abs(clear[i].g - shot[i].g)
                        + Mathf.Abs(clear[i].b - shot[i].b) > 30) changed++;
                }
                return (float)changed / samples;
            }
            var opening = Covered(first);
            var building = Covered(spreading);
            var covered = Covered(full);
            var sustained = Covered(held);
            var fading = Covered(clearing);
            Require(opening > .005f && opening < .25f && building > opening + .12f && covered > building + .12f,
                $"separate shampoo splats spread in stages ({opening:P1}, {building:P1}, {covered:P1})");
            Require(covered > .78f && covered < .97f && Covered(full, true) > .96f,
                $"shampoo obscures the center with peripheral gaps ({covered:P1} overall)");
            Require(sustained > .78f && sustained < .97f && Covered(held, true) > .96f,
                $"coverage stays high ({sustained:P1}) late in the effect");
            Require(fading > .02f && fading < covered - .1f && !m.FoamOnScreen,
                $"suds pop before expiry ({fading:P1} left) and clear on time");
        }

        static void CheckRound()
        {
            var m=match;
            m.BeginRound(8,2,50,10,4);
            Require(m.Actors.Select(a=>a.Spawn).Distinct().Count()==10 && m.Portals.Count==50 && m.Grid.InfectedCount==0,"8 vs 2, all portals and restart");
            Require(m.Actors.All(a=>m.Grid.CanStand(Cell(a.Spawn)) &&
                RoomName(a.Spawn)==RoomName(a.IsVirus?m.VirusSpawn:m.FairySpawn) &&
                m.Portals.All(p=>p.Position!=a.Spawn) && m.Pickups.All(p=>p.Position!=a.Spawn)),
                "all ten starting positions clear furniture, supplies and portal candidates");
            for(int i=0;i<m.Grid.Walkable.Length && m.Grid.InfectionRatio<m.TargetRatio;i++)m.Grid.Infect(i);
            m.Practice=true;
            Sim(2);
            Require(!m.RoundOver,"practice ignores threshold");
            m.Practice=false;
            Sim(2);
            Require(m.RoundOver && m.VirusWon,"infection threshold ends timed game");
            m.BeginRound(4,1,3,5,0);
            m.BotsEnabled=true;
            for(int i=1;i<=3602&&!m.RoundOver;i++)
            {
                Sim(1);
                if(i%400==0)Results.AppendLine($"{m.Elapsed:F0}s active={m.Portals.Count(p=>p.Active)} bugs={m.Bugs.Count} infected={m.Grid.InfectionRatio:P1}");
            }
            Require(m.RoundOver && m.Elapsed<=180 && (m.VirusWon || m.TimeLeft==0) && m.RemovedBugs>0 && m.CleanedCells>0,"default bot round completes with removal and cleanup");
        }
    }
}
