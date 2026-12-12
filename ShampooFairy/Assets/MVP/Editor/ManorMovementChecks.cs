using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        static void CheckMovement()
        {
            var m = match;
            m.BeginRound(4, 1, 3, 5, 0);
            var actor = m.Selected;
            var origin = Point(32.5f, 11.5f);
            var camera = m.ViewCamera.transform;
            void Keys(params Key[] keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                keyboard.MakeCurrent();
                mouse.MakeCurrent();
                m.HandleInput(.05f);
                m.UpdateCamera();
            }
            Vector3 Travel() => MvpActor.Flat(actor.transform.position - origin);
            void ResetAt(float heading)
            {
                actor.Teleport(origin);
                actor.Face(origin + Quaternion.Euler(0, heading, 0) * Vector3.forward);
                m.Select(actor);
                m.UpdateCamera();
            }
            Keys();
            foreach (float heading in new[] { 0f, 43f, 90f, 180f, 270f, 352f })
            {
                ResetAt(heading);
                var f = MvpActor.Flat(camera.forward).normalized;
                var r = MvpActor.Flat(camera.right).normalized;
                float worst = 0;
                void Check(Vector3 direction, params Key[] keys)
                {
                    actor.Teleport(origin);
                    Keys(keys);
                    var expected = direction.normalized * (m.Settings.fairySpeed * .05f);
                    worst = Mathf.Max(worst, (Travel() - expected).magnitude);
                }
                Check(f, Key.W);
                Check(-f, Key.S);
                Check(-r, Key.A);
                Check(r, Key.D);
                Check(r + f, Key.D, Key.W);
                Check(-r - f, Key.LeftArrow, Key.DownArrow);
                Check(-r + f, Key.A, Key.UpArrow);
                Check(r - f, Key.RightArrow, Key.S);
                Check(f, Key.W, Key.UpArrow);
                Check(Vector3.zero, Key.W, Key.S, Key.LeftArrow, Key.D);
                Check(Vector3.zero);
                Require(worst < .012f && m.MoveInput == Vector3.zero,
                    $"WASD, arrows, reversal, diagonals and release follow yaw {heading}, max error {worst:F4}m");
            }
            ResetAt(0);
            Keys(Key.W);
            Keys(Key.Escape, Key.W);
            Keys(Key.W);
            var paused = actor.transform.position;
            Keys(Key.Escape, Key.W);
            Keys(Key.W, Key.D);
            var resumed = MvpActor.Flat(actor.transform.position - paused);
            Keys();
            Keys(Key.W);
            var fresh = MvpActor.Flat(actor.transform.position - paused) - resumed;
            Keys();
            Keys(Key.LeftMeta, Key.Tab);
            bool cmdTab = m.Selected == actor;
            Keys();
            var beforeAlt = m.Selected;
            Keys(Key.LeftAlt, Key.Tab);
            bool altTab = m.Selected == beforeAlt;
            Keys();
            Require((resumed - Vector3.right * .4f).magnitude < .012f && (fresh - Vector3.forward * .4f).magnitude < .012f,
                "pause drops held W, accepts fresh D and re-arms W on release");
            Require(cmdTab && altTab && Vector3.Dot(camera.forward, Vector3.forward) > .99f,
                "switching apps leaves the active character and heading unchanged");
            ResetAt(0);
            Keys(Key.W, Key.C);
            Keys(Key.W);
            Keys(Key.W, Key.C);
            Keys(Key.W, Key.UpArrow);
            Require((Travel() - Vector3.forward * .4f).magnitude < .012f && m.MoveInput == Vector3.forward,
                "a held key from the map cannot move the player, a new arrow key works immediately");
            Keys();
            ResetAt(0);
            for (int i = 0; i < 6; i++)
            {
                Input(Key.W, dx: 36);
                var expected = MvpActor.Flat(camera.forward).normalized * .4f;
                Require((Travel() - expected).magnitude < .012f,
                    $"turning with W follows the current view on frame {i + 1}");
                actor.Teleport(origin);
            }
            Keys();
            m.BotsEnabled = true;
            Sim(20);
            Require(Travel().magnitude < .005f && m.MoveInput == Vector3.zero, "idle player does not inherit bot movement");
            m.BotsEnabled = false;
        }
    }
}
