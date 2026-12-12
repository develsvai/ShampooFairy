#if MANOR_LAN_PROBE
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Exists only in the separate BuildLanProbe executable. Run two OS processes
    // with -manorHost and -manorGuest respectively and distinct absolute -logFile paths.
    internal sealed class ManorLanProbe : MonoBehaviour
    {
        private static bool host, jumped, cast, paused;
        private static bool capture;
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
            if (host) return input;
            if (m.Elapsed < .5f) { if (flat) input.X = 1; else input.Z = 1; }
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
            bool placed = false, checkedPause = false;
            while (game.Elapsed < 4.5f)
            {
                var guest = game.Actors[0];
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
                if (host && !placed && game.Elapsed > 2.65f)
                {
                    placed = true;
                    var target = MvpManor.Point(36.5f, 11.5f);
                    foreach (var portal in game.Portals) portal.Active = portal.Position == target;
                    var active = game.Portals.FirstOrDefault(p => p.Active) ?? game.Portals[0];
                    active.Active = true;
                    active.Root.transform.position = target;
                    game.Art.UpdatePortalVisual(active);
                    game.Selected.Teleport(target + Vector3.right * 3);
                }
                if (!checkedPause && game.Portals.Any(p => p.PauseRemaining > 0) && game.Elapsed > 3.6f)
                {
                    checkedPause = true;
                    if (!host) yield return Shot("paused");
                }
                yield return null;
            }
            var ok = air && skill && moved && hit && checkedPause && game.Actors[0].Energy < 59 && game.Grid.InfectionScore > 0 &&
                game.Actors.Count(a => a.Human) == 2 && lan.Stage == LanStage.Game;
            Debug.Log($"PROBE_DONE success={ok} host={host} jump={air} move={moved} skill={skill} " +
                $"hit={hit} paused={checkedPause} flat={game.FlatView} energy={game.Actors[0].Energy} infected={game.Grid.InfectionScore} elapsed={game.Elapsed}");
            if (host) yield return new WaitForSecondsRealtime(1);
            Application.Quit(ok ? 0 : 1);
        }

        private bool captured;
        private IEnumerator Shot(string label)
        {
            if (!capture) yield break;
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(directory, "Lan-" + label + ".png"), tex.EncodeToPNG());
            Destroy(tex);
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
