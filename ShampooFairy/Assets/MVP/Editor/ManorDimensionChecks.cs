using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ShampooFairy.Mvp.Editor
{
    [InitializeOnLoad]
    public static class ManorDimensionChecks
    {
        private const string Pending = "Manor.DimensionCheck";
        static ManorDimensionChecks() => EditorApplication.playModeStateChanged += OnMode;

        [MenuItem("Shampoo Fairy/Dimensions/Preview Virus 2D")]
        public static void PreviewVirus() => Start(1);
        [MenuItem("Shampoo Fairy/Dimensions/Preview Fairy 3D")]
        public static void PreviewFairy() => Start(2);
        [MenuItem("Shampoo Fairy/Dimensions/Validate Shared World")]
        public static void Validate() => Start(3);
        [MenuItem("Shampoo Fairy/Dimensions/Preview Skill Effects 2D")]
        public static void PreviewEffects() => Start(4);
        [MenuItem("Shampoo Fairy/Dimensions/Validate LAN Dimensions")]
        public static void ValidateLan() => Start(5);
        public static void TestLanDimensionsBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch project.");
            Start(5);
        }

        private static void Start(int mode)
        {
            EditorApplication.isPaused = false;
            if (EditorApplication.isPlaying)
            {
                Run(mode);
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(MvpBuilder.Path);
            SessionState.SetInt(Pending, mode);
            EditorApplication.isPlaying = true;
        }

        private static void OnMode(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            int mode = SessionState.GetInt(Pending, 0);
            if (mode == 0) return;
            SessionState.EraseInt(Pending);
            if (Application.isBatchMode) Run(mode);
            else EditorApplication.delayCall += () => Run(mode);
        }

        private static void Run(int mode)
        {
            var m = UnityEngine.Object.FindAnyObjectByType<MvpMatch>();
            if (!m) throw new InvalidOperationException("Open PortalHouse first.");
            if (mode == 5) { MvpValidation.ValidateLanInEditor(m); return; }
            if (mode != 3)
            {
                m.EnableLan().Solo();
                m.Select(m.Actors.First(a => a.IsVirus == (mode != 2)));
                m.SetView2D(mode != 2, false);
                m.Overview = false;
                m.UpdateCamera();
                if (mode == 4) StageEffects(m);
                return;
            }
            var report = new StringBuilder();
            void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException(message);
                report.AppendLine("PASS " + message);
            }
            Keyboard keyboard = null;
            Mouse mouse = null;
            var oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            int oldView = PlayerPrefs.GetInt("Manor.View2D", -1);
            try
            {
                m.enabled = false;
                m.BeginRound(4, 1, 3, 5, 4);
                m.SetView2D(true, false);
                m.BotsEnabled = false;
                var virus = m.Selected;
                var fairy = m.Actors[0];
                var origin = MvpManor.Point(32.5f, 11.5f);
                Check(m.Playing2D && !m.FirstPerson && m.ViewCamera.cullingMask == 0, "virus selects 2D presentation");
                int infection = m.Grid.InfectionScore, portals = m.Portals.Count;
                var identities = m.Actors.ToArray();
                foreach (float yaw in new[] { 0, 43, 90, 180, 270, 352 })
                {
                    virus.Teleport(origin);
                    m.DriveActor(virus, new ManorInput { Z = 1, Yaw = yaw, Keys = ActionKey.ScreenAxes }, .05f, false);
                    var delta = MvpActor.Flat(virus.transform.position - origin);
                    Check((delta - Vector3.forward * m.Settings.virusSpeed * .05f).magnitude < .015f,
                        "virus W stays north at yaw " + yaw);
                }
                m.Select(fairy);
                m.SetView2D(false, false);
                m.UpdateCamera();
                Check(m.FirstPerson && !m.FlatView && !m.ViewCamera.orthographic && m.ViewCamera.cullingMask != 0,
                    "fairy restores perspective camera and world rendering");
                fairy.Teleport(origin);
                m.DriveActor(fairy, new ManorInput { Z = 1, Yaw = 90 }, .05f, false);
                Check((MvpActor.Flat(fairy.transform.position - origin) - Vector3.right * m.Settings.fairySpeed * .05f).magnitude < .015f,
                    "fairy W retains camera-relative movement");
                m.Select(virus);
                m.SetView2D(true, false);
                m.UpdateCamera();
                Check(identities.SequenceEqual(m.Actors) && portals == m.Portals.Count && infection == m.Grid.InfectionScore,
                    "switching dimensions preserves actors, portals and infection");
                virus.Teleport(origin);
                m.DriveActor(virus, new ManorInput { X = 1, Z = 1, Yaw = 270, Keys = ActionKey.ScreenAxes }, .05f, false);
                Check(Mathf.Abs(MvpActor.Flat(virus.transform.position - origin).magnitude - m.Settings.virusSpeed * .05f) < .015f,
                    "virus diagonal speed is normalized");
                var wall = UnityEngine.Object.FindObjectsByType<BoxCollider>()
                    .First(c => c.gameObject.layer == 8 && c.bounds.size.x > 5 && c.bounds.size.z < .65f &&
                        m.Grid.CanStand(MvpGrid.Cell(c.bounds.center + Vector3.forward * 1.5f)));
                var start = new Vector3(wall.bounds.center.x, 0, wall.bounds.max.z + 1.5f);
                virus.Teleport(start);
                for (int i = 0; i < 15; i++) m.DriveActor(virus, new ManorInput { Z = -1 }, .05f, false);
                Check(virus.transform.position.z > wall.bounds.max.z, "2D movement stops at the shared 3D wall");

                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>("DimensionChecks");
                mouse = InputSystem.AddDevice<Mouse>("DimensionChecks");
                InputSystem.EnableDevice(keyboard);
                InputSystem.EnableDevice(mouse);
                void Keys(params Key[] keys)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                    InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(300, 90) });
                    InputSystem.Update();
                    keyboard.MakeCurrent(); mouse.MakeCurrent();
                    m.HandleInput(.05f);
                    m.UpdateCamera();
                }
                fairy.Teleport(m.FairySpawn);
                virus.Teleport(origin);
                Keys(); Keys(Key.W); Keys();
                Check((MvpActor.Flat(virus.transform.position - origin) - Vector3.forward * m.Settings.virusSpeed * .05f).magnitude < .015f,
                    $"real Input System WASD ignores mouse delta in 2D (delta={virus.transform.position - origin}, enabled={keyboard.enabled})");
                var pauseAt = virus.transform.position;
                Keys(Key.C); Keys(Key.D); Keys();
                Check(m.Overview && MvpActor.Flat(virus.transform.position - pauseAt).magnitude < .001f,
                    "overview blocks movement");
                Keys(Key.C); Keys();
                Check(m.Playing2D, "C returns to virus 2D");
                Keys(Key.Tab); Keys();
                Check(m.FirstPerson && m.Selected == virus && MvpActor.Flat(virus.transform.position - pauseAt).magnitude < .001f,
                    "Tab changes the same virus to 3D without teleporting");
                Keys(Key.Tab); Keys();
                Check(m.Playing2D, "Tab switches back to virus 2D");
                Keys(Key.T); Keys();
                Check(m.Selected == virus && m.Playing2D, "T no longer changes the round role");
                foreach (var key in new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 }) { Keys(key); Keys(); }
                Check(m.Selected == virus, "number keys no longer change the round role");
                m.Select(fairy); // Explicit editor fixture, not a gameplay control.
                Keys(Key.Tab); Keys();
                Check(m.Selected == fairy && m.FirstPerson, "the same fairy can switch to 3D");
                Keys(Key.Tab); Keys(); m.Select(virus);
                Keys(Key.Escape); Keys(Key.W); Keys();
                Check(m.MenuOpen, "Escape opens settings from 2D");
                Keys(Key.Escape); Keys();
                Check(!m.MenuOpen, "Escape resumes 2D");

                var cmd = new ManorInput { X = 1, Z = -1, Yaw = 123, Keys = ActionKey.Open | ActionKey.ScreenAxes };
                using (var stream = new MemoryStream())
                {
                    cmd.Write(new BinaryWriter(stream)); stream.Position = 0;
                    var remote = ManorInput.Read(new BinaryReader(stream));
                    Check(remote.WorldMovement == new Vector3(1, 0, -1) && remote.Has(ActionKey.Open),
                        "LAN roundtrip retains screen axes and actions for either role");
                    remote.Keys &= ~ActionKey.ScreenAxes;
                    Check((remote.WorldMovement - Quaternion.Euler(0, 123, 0) * new Vector3(1, 0, -1)).magnitude < .001f,
                        "3D packet retains camera-relative heading for either role");
                }
                var portal = m.Portals.First(p => !p.Active && !p.Sealed);
                virus.Teleport(portal.Position);
                Check(m.BeginChannel(virus, portal), "2D virus uses shared portal interaction");
                var channel = virus.Channel;
                m.SetView2D(false, false);
                Check(virus.Channel == channel && virus.Channeling, "view toggle preserves ongoing portal channel");
                for (int i = 0; i < 200 && virus.Channeling; i++) m.Tick(.05f);
                Check(portal.Active && !virus.Channeling, "2D portal channel spawns in shared world");
                m.SetView2D(true, false);
                virus.BlindRemaining = 2;
                Check(m.Playing2D && m.FoamOnScreen, "fairy blindness status remains active in 2D");
                foreach (var name in new[] { "phantom", "fairy", "portal-active", "portal-inactive", "bug", "shampoo", "poison", "furniture/sofa" })
                    Check(Resources.Load<Texture2D>("Virus2D/" + name) != null, "bundled v28 art: " + name);
                var sheet = Resources.Load<Texture2D>("Virus2D/phantom");
                Check(sheet.width == 384 && sheet.height == 1024, "sprite sheet preserves exact 128px frame grid");
                CheckPresentation(m, Check);
                CheckFlatFairy(m, keyboard, mouse, Check);
                CheckFlatVirus(m, keyboard, mouse, Check);
                CheckFlatAnimation(Check);
                CheckFlatMinimap(m, Check);
                CheckSpectator(m, keyboard, mouse, Check);
                report.AppendLine("DIMENSIONS_OK");
                Debug.Log(report.ToString());
            }
            catch (Exception error) { report.AppendLine(error.ToString()); Debug.LogException(error); }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
                if (oldView < 0) PlayerPrefs.DeleteKey("Manor.View2D"); else PlayerPrefs.SetInt("Manor.View2D", oldView);
                PlayerPrefs.Save();
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/Dimensions-validation.txt", report.ToString());
                m.enabled = true;
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode)
                {
                    int exitCode = report.ToString().Contains("DIMENSIONS_OK") ? 0 : 1;
                    EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
                }
            }
        }

        private static void CheckFlatMinimap(MvpMatch m, Action<bool, string> check)
        {
            var hud = m.GetComponent<MvpHud>();
            var origin = MvpManor.Point(32.5f, 11.5f);
            foreach (int role in new[] { 0, 4 })
            {
                m.BeginRound(4, 2, 3, 5, role); m.BotsEnabled = false;
                m.SetView2D(true, false);
                var actor = m.Selected;
                for (int row = 0; row < 8; row++)
                {
                    actor.Teleport(origin);
                    Call(hud, "LateUpdate");
                    var movement = Quaternion.Euler(0, row * 45, 0) * Vector3.forward;
                    m.DriveActor(actor, new ManorInput { X = movement.x, Z = movement.z,
                        Yaw = (row * 45 + 90) % 360, Keys = ActionKey.ScreenAxes }, .05f, false);
                    Call(hud, "LateUpdate");
                    var animation = (MvpFlatAnimation)((IDictionary)Member(hud, "flatAnimations"))[actor];
                    check(animation.Direction == row && Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), row * 45)) < .01f,
                        "2D minimap and sprite follow movement, not aim: role " + role + " row " + row);
                    actor.transform.rotation = Quaternion.Euler(0, row * 45 + 180, 0);
                    Call(hud, "LateUpdate");
                    check(!animation.Moving && Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), row * 45)) < .01f,
                        "idle minimap preserves sprite facing despite aim change: role " + role + " row " + row);
                }
                var before = actor.transform.position;
                Call(m, "ReconcileLocal", before + Vector3.right * .05f, 0f, false);
                Call(hud, "LateUpdate");
                check(actor.transform.position.x > before.x && Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), 315)) < .01f,
                    "LAN correction does not turn a stopped local sprite or minimap arrow " + role);
                m.Overview = true;
                check(Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), 315)) < .01f,
                    "2D tactical map preserves sprite facing " + role);
                m.Overview = false;
                m.SetView2D(false, false);
                m.ViewCamera.transform.rotation = Quaternion.Euler(35, 117, 0);
                check(Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), 117)) < .01f,
                    "3D minimap follows camera after dimension switch " + role);
                m.SetView2D(true, false);
                check(Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), 315)) < .01f,
                    "returning to 2D restores sprite heading " + role);
            }
        }

        private static void CheckFlatAnimation(Action<bool, string> check)
        {
            var directions = new[] { Vector3.forward, new Vector3(1, 0, 1), Vector3.right,
                new Vector3(1, 0, -1), Vector3.back, new Vector3(-1, 0, -1), Vector3.left, new Vector3(-1, 0, 1) };
            for (int row = 0; row < directions.Length; row++)
            {
                var animation = new MvpFlatAnimation(Vector3.zero, 180);
                animation.Sample(directions[row].normalized * .3f, .1f);
                check(animation.Moving && animation.Direction == row, "v28 movement sprite direction " + row);
                animation.Sample(directions[row].normalized * .3f, .1f);
                check(!animation.Moving && animation.Direction == row, "idle retains last movement direction " + row);
            }
            foreach (bool virus in new[] { true, false })
            {
                var animation = new MvpFlatAnimation(Vector3.zero, 0);
                float rate = virus ? 9f : 12f;
                var frames = new int[4];
                for (int i = 0; i < frames.Length; i++)
                {
                    animation.Sample(Vector3.forward * (i + 1) * .2f, i == 0 ? .01f : 1f / rate);
                    frames[i] = animation.Frame(virus);
                }
                check(frames.SequenceEqual(new[] { 0, 1, 2, 1 }), "original walk cadence and frame sequence " + virus);
                animation.Sample(Vector3.forward * .8f, .1f);
                check(!animation.Moving && animation.Frame(virus) == 0, "stopping resets to slow idle animation " + virus);
                animation.Sample(Vector3.forward * .8f, .31f);
                check(animation.Frame(virus) == 1, "idle animates at 2.5 frames per second " + virus);
                animation.Sample(Vector3.right * 100, .1f);
                check(!animation.Moving && animation.Direction == 0, "teleport does not face or animate as walking " + virus);
                float phase = animation.Phase;
                animation.Sample(Vector3.right * 100, 0);
                check(animation.Phase == phase, "paused presentation does not advance animation " + virus);
            }
        }

        private static void CheckSpectator(MvpMatch m, Keyboard keyboard, Mouse mouse, Action<bool, string> check)
        {
            void Frame(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update(); keyboard.MakeCurrent(); mouse.MakeCurrent();
                m.HandleInput(.05f); m.UpdateCamera();
            }
            foreach (int role in new[] { 0, 4 })
            {
                m.BeginRound(4, 2, 3, 5, role); m.BotsEnabled = false;
                m.SetView2D(false, false);
                Frame(); Frame(Key.V); Frame();
                var actor = m.Selected;
                check(!m.Spectating && m.SpectatorTarget == null, "healthy player cannot enter spectating " + role);
                actor.KnockOut(2f);
                m.UpdateCamera();
                var at = actor.transform.position;
                float energy = actor.Energy;
                check(m.Spectating && m.FirstPerson && m.SpectatorTarget != actor &&
                    m.SpectatorTarget.IsVirus == actor.IsVirus, "stun follows a living teammate in 3D " + role);
                var target = m.SpectatorTarget;
                var capture = typeof(MvpMatch).GetField("wantsCursorLock", BindingFlags.Instance | BindingFlags.NonPublic);
                capture.SetValue(m, false);
                Frame(Key.D); Frame();
                check((bool)capture.GetValue(m), "spectator cycle resumes a refocused solo round " + role);
                capture.SetValue(m, false);
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                InputSystem.Update(); mouse.MakeCurrent();
                m.HandleInput(.05f);
                check((bool)capture.GetValue(m), "spectator click resumes a refocused solo round " + role);
                Frame();
                check(m.SpectatorTarget.IsVirus == actor.IsVirus && m.Selected == actor &&
                    (role == 4 || m.SpectatorTarget != target), "cycling stays on team and preserves seat " + role);
                Frame(Key.W, Key.Space, Key.Q, Key.E, Key.F, Key.R, Key.Enter, Key.T, Key.Digit2, Key.V); Frame();
                check(m.Spectating && actor.transform.position == at && actor.Energy == energy && !actor.Airborne &&
                    actor.SkillRemaining == 0 && !actor.Channeling && !m.Spraying,
                    "stunned spectator cannot act, switch roles or exit with V " + role);
                Frame(Key.Tab); Frame();
                check(m.Spectating && m.Playing2D && m.Selected == actor, "2D spectator preserves ownership " + role);
                var hud = m.GetComponent<MvpHud>();
                var followed = m.SpectatorTarget;
                Call(hud, "LateUpdate");
                followed.Teleport(followed.transform.position + Vector3.left * .1f);
                followed.transform.rotation = Quaternion.Euler(0, 90, 0);
                Call(hud, "LateUpdate");
                check(Mathf.Abs(Mathf.DeltaAngle(MvpHud.MinimapHeading(m), 270)) < .01f,
                    "2D spectator minimap follows teammate sprite instead of aim or stunned player " + role);
                float time = m.Elapsed; m.Tick(.05f);
                check(m.Elapsed > time, "solo world continues while spectating " + role);
                foreach (var other in m.Actors)
                    if (other != actor && other.IsVirus == actor.IsVirus) other.KnockOut(.1f);
                m.UpdateCamera();
                check(m.SpectatorTarget == null, "no living teammate uses overview even with opponents alive " + role);
                check(MvpHud.MinimapHeading(m) == 0f, "empty 2D spectator overview has no stale heading " + role);
                m.SetView2D(false, false);
                check(!m.FirstPerson && m.ViewCamera.orthographic && !m.Interior.activeSelf,
                    "3D spectator overview exposes the map instead of the roof " + role);
                m.Tick(.1f); m.UpdateCamera();
                check(m.SpectatorTarget != null && m.SpectatorTarget.IsVirus == actor.IsVirus,
                    "spectator follows a recovered teammate " + role);
                check(m.FirstPerson && m.Interior.activeSelf,
                    "3D teammate recovery restores the interior " + role);
                m.Tick(1.9f); m.UpdateCamera(); Frame();
                check(actor.Alive && !m.Spectating && m.SpectatorTarget == null && m.Selected == actor,
                    "stun expiry restores the same body and role automatically " + role);
                Frame(Key.Space);
                check(actor.Airborne, "recovered player can act again " + role);
                actor.KnockOut(2f); m.UpdateCamera();
                m.BeginRound(4, 1, 3, 5, role);
                check(!m.Spectating && m.SpectatorTarget == null, "new round clears spectator state " + role);
            }
        }

        private static void CheckFlatVirus(MvpMatch m, Keyboard keyboard, Mouse mouse, Action<bool, string> check)
        {
            m.BeginRound(4, 1, 1, 5, 4);
            m.BotsEnabled = false;
            m.SetView2D(true, false);
            var virus = m.Selected;
            var fairy = m.Actors[0];
            var origin = MvpManor.Point(32.5f, 11.5f);
            var east = origin + Vector3.right * 3;
            var scale = Mathf.Min(Screen.width / 1360f, Screen.height / 768f);
            var pointer = new Vector2(Screen.width / 2f + 3 * MvpHud.FlatZoom * scale, Screen.height / 2f);
            void Frame(ushort buttons = 0, Key key = Key.None)
            {
                InputSystem.QueueStateEvent(keyboard, key == Key.None ? new KeyboardState() : new KeyboardState(key));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, buttons = buttons });
                InputSystem.Update();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
                m.HandleInput(.05f);
                m.UpdateCamera();
            }
            virus.Teleport(origin);
            var bug = m.Bugs.Single();
            bug.Root.transform.position = east;
            virus.CapturedBugs = 9;
            Frame();
            Frame(1);
            check(m.Bugs.Count == 0 && virus.CapturedBugs == 0 && virus.Bombs == 1,
                "stationary 2D virus aims at the cursor and captures its tenth bug");
            fairy.Teleport(east);
            Frame();
            Frame(1);
            check(fairy.CleanseBlocked && virus.Bombs == 1, "2D left click still blocks fairy cleansing");
            Frame(0, Key.W);
            check(virus.transform.position.z > origin.z && Mathf.Abs(virus.transform.position.x - origin.x) < .02f &&
                Mathf.Abs(Mathf.DeltaAngle(virus.transform.eulerAngles.y, 90)) < 1 && virus.Bombs == 1,
                "2D virus moves north and aims east without spending a bomb");
            virus.Teleport(origin);
            Frame();
            Frame(2);
            check(virus.Bombs == 0 && fairy.Alive && !virus.VirusAction.Busy && m.BubbleEffectCount == 1,
                "2D right click spends one bomb without also starting a cosmetic throw");
            Frame(0, Key.Tab);
            for (int i = 0; i < 5; i++) m.Tick(.05f);
            check(m.FirstPerson && !fairy.Alive && m.Grid.InfectionScore > 0,
                "bubble in flight survives switching to 3D and hits its original target");
            Frame();
            Frame(0, Key.Tab);
            virus.Bombs = 2;
            Frame(0, Key.R);
            Frame(0, Key.R);
            check(m.Playing2D && virus.Bombs == 1, "holding R in 2D throws once");
            m.BeginRound(4, 1, 1, 5, 4);
            virus = m.Selected;
            virus.Teleport(origin);
            Frame();
            Frame(2);
            var action = virus.VirusAction;
            check(action.Flying && m.BubbleEffectCount == 0 && virus.Bombs == 0,
                "empty right click in 2D uses only the cosmetic throw");
            for (var i = 0; i < 5; i++) m.Tick(.05f);
            var p = action.BallPosition;
            Frame(0, Key.Tab);
            check(m.FirstPerson && action.Flying && action.BallPosition == p && action.FlyingSprite != null,
                "switching to 3D preserves the same slime trajectory and frame");
            Frame(); Frame(0, Key.Tab);
            for (var i = 0; i < 22 && !action.Splashing; i++) m.Tick(.05f);
            check(m.Playing2D && action.Splashing && m.BubbleEffectCount == 0 && m.Grid.InfectionScore == 0,
                "switching back to 2D preserves cosmetic impact without contaminating the map");
        }

        private static void CheckFlatFairy(MvpMatch m, Keyboard keyboard, Mouse mouse, Action<bool, string> check)
        {
            var fairy = m.Actors[0];
            m.Select(fairy); m.SetView2D(true, false); m.MenuOpen = false;
            var origin = MvpManor.Point(32.5f, 11.5f);
            fairy.Teleport(origin); fairy.Energy = 100; fairy.SkillRemaining = 0;
            var hud = m.GetComponent<MvpHud>();
            Call(hud, "LateUpdate");
            var scale = Mathf.Min(Screen.width / 1360f, Screen.height / 768f);
            var pointer = new Vector2(Screen.width / 2f + 3 * MvpHud.FlatZoom * scale, Screen.height / 2f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer, buttons = 2 });
            InputSystem.Update(); keyboard.MakeCurrent(); mouse.MakeCurrent();
            m.HandleInput(.05f);
            Call(hud, "LateUpdate");
            var animation = (MvpFlatAnimation)((IDictionary)Member(hud, "flatAnimations"))[fairy];
            check(animation.Direction == 0 && animation.Moving,
                "2D sprite walks north while gameplay aim stays east");
            check(fairy.transform.position.z > origin.z && Mathf.Abs(fairy.transform.position.x - origin.x) < .02f &&
                Mathf.Abs(Mathf.DeltaAngle(fairy.transform.eulerAngles.y, 90)) < 1,
                "2D fairy moves north while independently aiming east at the cursor");
            check(m.Spraying && fairy.Energy < 100, "2D fairy right click uses the original cleansing pump");
            var localWater = m.EffectWater(fairy);
            check(localWater.Visible && Vector3.Distance(localWater.Origin, fairy.transform.position) < .6f,
                "2D spray starts at the moving fairy instead of the overhead camera");
            float charge = m.PumpFraction, energy = fairy.Energy;
            m.SetView2D(false, false);
            check(m.Spraying && m.PumpFraction == charge && fairy.Energy == energy && m.Selected == fairy,
                "view switch preserves pump charge, energy and actor identity");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
        }

        private static object Member(object target, string name) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
            ?? target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

        private static object Call(object target, string name, params object[] args) => target.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);

        private static void CheckFurniturePresentation(MvpHud hud, Action<bool, string> check)
        {
            if (Member(hud, "virusFloor") == null) Call(hud, "PrepareVirusMap");
            var props = ((IList)Member(hud, "virusProps")).Cast<object>().Select(p => (
                Name: (string)p.GetType().GetField("Name").GetValue(p),
                Bounds: (Bounds)p.GetType().GetField("Bounds").GetValue(p),
                Direction: (int)p.GetType().GetField("Direction").GetValue(p))).ToList();
            var furniture = UnityEngine.Object.FindObjectsByType<Transform>()
                .Single(t => t.name == "Furniture" && t.gameObject.scene == hud.gameObject.scene);
            var source = furniture.Cast<Transform>().SelectMany(room => room.Cast<Transform>()).ToArray();
            check(source.Length == MvpValidation.ExpectedFurnitureCount && props.Count == source.Length,
                $"shared furniture count 2D={props.Count}, 3D={source.Length}");
            var names = props.Select(p => p.Name).Distinct().ToArray();
            check(names.Length == 28, "all 28 furniture types represented in 2D");
            foreach (var name in new[] { "tablecoffee", "standinglamp", "tvnightstand", "pottedplant",
                         "kitchensink", "kitchenstove", "dresser", "toilet", "makeupvanity", "clothesrack", "fulllengthmirror" })
                check(names.Contains(name), "supplementary furniture visible in 2D: " + name);

            // The four sprite slots face south, north, east and west. Model fronts are local -Z.
            var fronts = new[] { Vector3.back, Vector3.forward, Vector3.right, Vector3.left };
            foreach (var item in source)
            {
                var bounds = item.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds)
                    .Aggregate((a, b) => { a.Encapsulate(b); return a; });
                string name = item.name.ToLowerInvariant();
                int index = props.FindIndex(p => p.Name == name &&
                    Vector3.Distance(p.Bounds.center, bounds.center) < .001f &&
                    Vector3.Distance(p.Bounds.size, bounds.size) < .001f &&
                    p.Direction >= 0 && p.Direction < fronts.Length &&
                    Vector3.Dot(fronts[p.Direction], -item.forward) > .99999f);
                if (index < 0)
                    throw new InvalidOperationException($"No matching 2D furniture at {item.parent.name}/{item.name} {item.position:F3}");
                props.RemoveAt(index);
            }
            check(props.Count == 0, $"all {source.Length} items have matching 2D and 3D positions, bounds and directions");
        }

        private static void CheckPresentation(MvpMatch m, Action<bool, string> check)
        {
            string settings = JsonUtility.ToJson(m.Settings);
            CheckFurniturePresentation(m.GetComponent<MvpHud>(), check);

            var virus = m.Actors.First(a => a.IsVirus);
            var origin = MvpManor.Point(32.5f, 11.5f);
            m.Practice = true;
            m.MenuOpen = false;
            m.Select(virus);
            m.SetView2D(true, false);
            foreach (var fairy in m.Actors.Where(a => !a.IsVirus))
            {
                fairy.Teleport(origin);
                fairy.SkillRemaining = 0; fairy.Energy = 100;
                virus.RespawnRemaining = virus.BlindRemaining = virus.SlowRemaining = 0;
                virus.Hits = 0; virus.Teleport(origin + Vector3.forward * 2);
                check(m.UseSkill(fairy, virus.transform.position), "3D skill usable while viewing 2D: " + fairy.Role);
                check(Mathf.Abs(fairy.Energy - (100 - m.Settings.skillCost)) < .001f &&
                    fairy.SkillRemaining == m.Settings.skillCooldown, "original skill cost and cooldown: " + fairy.Role);
                check(fairy.Role == 0 ? virus.BlindRemaining == m.Settings.statusDuration :
                    fairy.Role == 1 ? virus.SlowRemaining == m.Settings.statusDuration && fairy.BoostRemaining > 0 :
                    fairy.Role == 2 ? virus.Hits == 2 : !virus.Alive, "original skill outcome: " + fairy.Role);
            }
            m.Tick(.5f);
            check(!(bool)Member(Member(m, "EffectShampoo"), "Visible") && !((LineRenderer)Member(m, "EffectBeam")).enabled &&
                ((IList)Member(m, "effects")).Count == 0, "shared skill effects expire with the simulation");

            var shampoo = m.Actors[0];
            shampoo.Teleport(origin); shampoo.SkillRemaining = 0; shampoo.Energy = 100;
            virus.RespawnRemaining = virus.BlindRemaining = 0; virus.Hits = 0;
            virus.Teleport(origin + Vector3.forward * 3);
            var obstacle = new GameObject("Dimension validation obstacle");
            try
            {
                obstacle.layer = 8;
                obstacle.transform.position = origin + Vector3.forward * 1.5f + Vector3.up;
                var box = obstacle.AddComponent<BoxCollider>(); box.size = new Vector3(8, 2, .3f);
                Physics.SyncTransforms();
                m.UseSkill(shampoo, virus.transform.position);
                m.Tick(.18f);
                var burst = Member(m, "EffectShampoo");
                var drops = (Transform[])Member(burst, "drops");
                check(virus.Hits == 0 && virus.BlindRemaining == 0 && drops.All(t => t.position.z < box.bounds.min.z),
                    "wall blocks skill hit and the same bubble positions rendered in 2D");
                var ray = new Ray(origin + Vector3.up * .5f, Vector3.forward);
                Call(m, "Pump", shampoo, true, true, ray, .05f, false);
                var pump = Member(shampoo, "Pump");
                var water = (MvpSpray)pump.GetType().GetField("RemoteWater").GetValue(pump);
                check(water != null && (bool)Member(water, "Visible") && water.Contacts.All(p => p.z <= box.bounds.min.z + .01f),
                    "2D water uses the actual wall-clipped spray contacts");
                Call(m, "ShowEffect", Enum.ToObject(typeof(MvpMatch).Assembly.GetType("ShampooFairy.Mvp.LanFx"), 0),
                    0, Vector3.forward, (Color32)Color.white);
                check((bool)Member(burst, "Visible"), "received LAN shampoo effect reaches shared presentation");
                Call(m, "StopPump", shampoo);
                check(!(bool)Member(water, "Visible"), "stopping pump hides 2D water immediately");
            }
            finally { UnityEngine.Object.DestroyImmediate(obstacle); }
            check(JsonUtility.ToJson(m.Settings) == settings, "2D presentation never changes the original settings asset");
        }

        private static void StageEffects(MvpMatch m)
        {
            m.BotsEnabled = false;
            var origin = MvpManor.Point(32.5f, 11.5f);
            m.Selected.Teleport(origin);
            for (int i = 0; i < 4; i++)
            {
                var fairy = m.Actors.First(a => !a.IsVirus && a.Role == i);
                fairy.Teleport(origin + new Vector3(-5 + i * 3, 0, 3));
                fairy.Energy = 100; fairy.SkillRemaining = 0;
                m.UseSkill(fairy, fairy.transform.position + Vector3.back * m.Settings.skillRange);
            }
            m.Selected.BlindRemaining = m.Selected.RespawnRemaining = m.Selected.SlowRemaining = 0;
            m.Selected.Hits = 1; m.Selected.Teleport(origin);
            m.Tick(.16f);
            var rinse = m.Actors.First(a => !a.IsVirus && a.Role == 1);
            Call(m, "Pump", rinse, true, true, new Ray(rinse.transform.position + Vector3.up * .5f, Vector3.back), .05f, false);
            var bleach = m.Actors.First(a => !a.IsVirus && a.Role == 3);
            bleach.SkillRemaining = 0;
            m.UseSkill(bleach, bleach.transform.position + Vector3.back * 5);
            // Keep the observer alive in this frozen presentation demo.
            m.Selected.RespawnRemaining = m.Selected.BlindRemaining = 0;
            m.Selected.Hits = 1;
            m.Selected.Teleport(origin);
            EditorApplication.isPaused = true;
        }
    }
}
