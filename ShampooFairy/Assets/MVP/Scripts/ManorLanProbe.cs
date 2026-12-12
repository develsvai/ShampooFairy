#if MANOR_LAN_PROBE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Exists only in the separate BuildLanProbe executable. Run two OS processes
    // with -manorHost and -manorGuest respectively and distinct absolute -logFile paths.
    internal sealed class ManorLanProbe : MonoBehaviour
    {
        private static bool host, jumped, cast, paused, fired, thrown, capture, slime;
        private float deadline;
        private string directory;
        private MvpMatch game;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            var args = Environment.GetCommandLineArgs();
            host = args.Contains("-manorHost");
            capture = !args.Contains("-manorNoCapture");
            if (host || args.Contains("-manorGuest"))
                UnityEngine.Object.FindAnyObjectByType<MvpMatch>().gameObject.AddComponent<ManorLanProbe>();
        }

        public static ManorInput Controls(MvpMatch m)
        {
            bool flat = host ? ((int)m.Elapsed % 2 == 1) : ((int)m.Elapsed % 2 == 0);
            if (m.FlatView != flat) m.SetView2D(flat, false);
            var input = new ManorInput { Yaw = host ? 270 : 90, Pitch = m.Elapsed < 1.5f ? 4 : 7 };
            if (flat) input.Keys |= ActionKey.ScreenAxes;
            if (host)
            {
                if (!slime && m.Elapsed > .18f)
                {
                    slime = true;
                    input.Keys |= ActionKey.Press | ActionKey.Bomb;
                }
                if (m.Elapsed > 6.15f) input.Pitch = 3.65f;
                if (!thrown && m.Elapsed > 6.65f)
                {
                    thrown = true;
                    input.Keys |= ActionKey.Bomb;
                }
                if (!fired && m.Elapsed > 5.3f)
                {
                    fired = true;
                    input.Keys |= ActionKey.Attack;
                }
                return input;
            }
            if (m.Elapsed < .5f)
            {
                if (flat) input.X = 1;
                else input.Z = 1;
            }
            if (!jumped && m.Elapsed > .12f) { input.Keys |= ActionKey.Jump; jumped = true; }
            if (!cast && m.Elapsed > .85f) { input.Keys |= ActionKey.Skill; cast = true; }
            if (!paused && m.Elapsed > 3.25f) { input.Keys |= ActionKey.Open; paused = true; }
            if (m.Elapsed > 1.5f && m.Elapsed < 2.5f)
            {
                input.Keys |= ActionKey.Hold;
                if (!pumped) { input.Keys |= ActionKey.Press; pumped = true; }
            }
            return input;
        }

        private static bool pumped;
        private IEnumerator Start()
        {
            game = GetComponent<MvpMatch>();
            deadline = Time.realtimeSinceStartup + 45;
            directory = Path.GetDirectoryName(Application.consoleLogPath);
            var lan = game.Lan;
            while (capture && !UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            if (host)
            {
                yield return Shot("home");
                lan.Host("민트", "거품 파티");
                lan.Prefer(4);
                Debug.Log("PROBE_HOST_READY " + lan.Status);
                while (lan.Humans != 2) yield return null;
                yield return new WaitForSecondsRealtime(1.3f);
                if (capture) yield return new WaitForEndOfFrame();
                yield return Shot("lobby");
                lan.StartGame();
                var origin = MvpManor.Point(32.5f, 11.5f);
                game.Actors[0].Teleport(origin);
                game.Selected.Teleport(origin + Vector3.right * 6.75f);
            }
            else
            {
                while (!lan.Rooms.Any(r => r.Ip == "127.0.0.1" && r.Name == "거품 파티")) yield return null;
                if (capture) yield return new WaitForEndOfFrame();
                yield return Shot("found");
                lan.Join("포도", "127.0.0.1");
                while (lan.Stage != LanStage.Lobby) yield return null;
                lan.Prefer(0);
                while (lan.Stage != LanStage.Game) yield return null;
            }
            Debug.Log("PROBE_START seed=" + game.Seed + " id=" + lan.Me);
            bool air = false, skill = false, moved = false, hit = false;
            var initial = game.Actors[0].transform.position;
            bool placed = false, checkedPause = false, checkedBlock = false, duel = false;
            bool armed = false, observed = false, flatSpray = false, flatFoam = false, flatSlime = false;
            int switches = 0;
            bool lastFlat = game.FlatView;
            bool returned = false, protection = false;
            while (game.Elapsed < 8.65f)
            {
                var guest = game.Actors[0];
                if (game.FlatView != lastFlat)
                {
                    switches++;
                    lastFlat = game.FlatView;
                }
                air |= guest.transform.position.y > .35f;
                skill |= guest.SkillRemaining > 0;
                moved |= (guest.transform.position - initial).sqrMagnitude > 2;
                if (host) hit |= game.FoamOnScreen && game.HitMarkerRemaining == 0;
                else if (!hit && game.HitMarkerRemaining > .18f && game.HitMarkerRemaining < .42f)
                {
                    hit = !game.HitMarkerSuppressed;
                    yield return Shot("hit");
                }
                if (!host && game.Elapsed > 1.75f && !captured)
                {
                    captured = true;
                    if (capture) yield return new WaitForEndOfFrame();
                    yield return Shot("game");
                }
                if (!host && !flatSlime && game.Playing2D && game.Elapsed > .5f &&
                    game.Actors.Any(a => a.IsVirus && a.VirusAction.Flying))
                {
                    flatSlime = true;
                    yield return Shot("flat-slime");
                }
                if (host && !flatFoam && game.Playing2D && game.FoamOnScreen && game.Elapsed > 1.75f)
                {
                    flatFoam = true;
                    yield return Shot("flat-foam");
                }
                if (!host && !flatSpray && game.Playing2D && game.Spraying && game.Elapsed > 2.08f)
                {
                    flatSpray = true;
                    yield return Shot("flat-spray");
                }
                if (host && !placed && game.Elapsed > 2.65f)
                {
                    placed = true;
                    var target = MvpManor.Point(36.5f, 11.5f);
                    foreach (var portal in game.Portals) portal.Active = portal.Position == target;
                    var active = game.Portals.FirstOrDefault(p => p.Active) ?? game.Portals[0];
                    active.Active = true;
                    active.Root.transform.position = target;
                    game.Art.UpdatePortalVisual(active);
                    // Keep the interaction within reach regardless of the two renderers'
                    // startup frame times. Movement and jumping are checked independently.
                    guest.Teleport(target - Vector3.right * 2);
                    game.Selected.Teleport(target + Vector3.right * 3);
                }
                if (!checkedPause && game.Portals.Any(p => p.PauseRemaining > 0) && game.Elapsed > 3.6f)
                {
                    checkedPause = true;
                    if (!host) yield return Shot("paused");
                }
                if (host && !duel && game.Elapsed > 4.3f)
                {
                    // Put both players on the same side of the paused portal so
                    // the screenshots show the target instead of its doorway.
                    duel = true;
                    var lane = MvpManor.Point(32.5f, 11.5f);
                    guest.Teleport(lane);
                    game.Selected.Teleport(lane + Vector3.right * 3.6f);
                }
                if (!checkedBlock && guest.CleanseBlockedRemaining > 0 && game.Elapsed > 5.46f)
                {
                    checkedBlock = host ? game.HitMarkerRemaining > 0 : game.Selected.CleanseBlocked;
                    yield return Shot(host ? "virus" : "blocked");
                }
                if (host && !armed && game.Elapsed > 6.1f)
                {
                    armed = true;
                    game.Selected.Bombs = 1;
                    var teammate = game.Actors[1];
                    var lane = MvpManor.Point(32.5f, 11.5f);
                    teammate.Teleport(lane + Vector3.right * 5.3f);
                    teammate.Face(lane);
                    teammate.LookPitch = 5;
                }
                if (!observed && !guest.Alive && game.Elapsed > 7.04f)
                {
                    observed = host ? game.HitMarkerSuppressed && game.Selected.Bombs == 0 :
                        game.Spectating && game.SpectatorTarget == game.Actors[1];
                    if (observed) yield return Shot(host ? "bomb" : "spectator");
                }
                // Exercise both HUDs without adding a full respawn wait to the capture.
                var virus = game.Actors.Last();
                if (host && !returned && game.Elapsed > 7.65f)
                {
                    returned = true;
                    var point = virus.transform.position;
                    var bleach = game.Actors[3];
                    bleach.Teleport(point - Vector3.right * 2);
                    game.UseSkill(bleach, point);
                    virus.Timers(game.Settings.respawnSeconds);
                    virus.Teleport(point);
                }
                if (!protection && virus.Invulnerable && game.Elapsed > 8.05f)
                {
                    protection = true;
                    yield return Shot(host ? "protected" : "immunity");
                }
                yield return null;
            }
            var ok = switches >= 6 && protection && observed && game.Actors[1].Alive && checkedBlock && air && skill && moved && hit && checkedPause && game.Actors[0].Energy < 59 && game.Grid.InfectionScore > 0 &&
                game.Actors.Count(a => a.Human) == 2 && lan.Stage == LanStage.Game;
            Debug.Log($"PROBE_DONE success={ok} host={host} jump={air} move={moved} skill={skill} " +
                $"hit={hit} paused={checkedPause} blocked={checkedBlock} direct={observed} protection={protection} switches={switches} flat={game.FlatView} energy={game.Actors[0].Energy} infected={game.Grid.InfectionScore} elapsed={game.Elapsed}");
            // PNG compression can starve the input heartbeat during a held spray.
            // Save the match captures only after both peers have finished playing.
            foreach (var shot in frames)
            {
                File.WriteAllBytes(Path.Combine(directory, "Lan-" + shot.label + ".png"), shot.texture.EncodeToPNG());
                Destroy(shot.texture);
            }
            if (host) yield return new WaitForSecondsRealtime(1);
            Application.Quit(ok ? 0 : 1);
        }

        private readonly List<(string label, Texture2D texture)> frames = new();
        private bool captured;
        private IEnumerator Shot(string label)
        {
            if (!capture) yield break;
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            tex.Apply();
            frames.Add((label, tex));
        }

        private void Update()
        {
            if (deadline <= 0 || Time.realtimeSinceStartup < deadline) return;
            Debug.LogError("PROBE_TIMEOUT " + game.Lan.Stage + " " + game.Lan.Status);
            Application.Quit(2);
        }
    }
}
#endif
