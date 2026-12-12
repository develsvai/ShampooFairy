using System;
using System.IO;
using UnityEngine;

#if UNITY_EDITOR
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif

namespace ShampooFairy.Mvp
{
    [Flags]
    internal enum ActionKey : byte
    {
        Jump = 1, Attack = 2, Skill = 4, Open = 8, Create = 16, Press = 32, Hold = 64
    }

    internal enum LanFx : byte { Shampoo, Beam, Pulse, MudSwing, SlimeBomb }

    // No positions, targets, damage or elapsed time are trusted to the client.
    internal struct ManorInput
    {
        public float X, Z, Yaw, Pitch;
        public ActionKey Keys;
        public Vector3 WorldMovement => Quaternion.Euler(0, Yaw, 0) * new Vector3(X, 0, Z);

        public bool Has(ActionKey key) => (Keys & key) != 0;
        public void Write(BinaryWriter w)
        {
            w.Write((sbyte)X); w.Write((sbyte)Z);
            w.Write(Mathf.Repeat(Yaw, 360f)); w.Write(Pitch); w.Write((byte)Keys);
        }

        public static ManorInput Read(BinaryReader r)
        {
            var c = new ManorInput { X = r.ReadSByte(), Z = r.ReadSByte(), Yaw = r.ReadSingle(),
                Pitch = r.ReadSingle(), Keys = (ActionKey)r.ReadByte() };
            if (!(Mathf.Abs(c.X) <= 1 && Mathf.Abs(c.Z) <= 1 && c.Yaw >= 0 && c.Yaw <= 360 &&
                c.Pitch >= -79 && c.Pitch <= 82 && (byte)c.Keys < 128)) throw new InvalidDataException();
            return c;
        }
    }

    public sealed partial class MvpMatch
    {
        private int jumpSequence, directionSequence, receivedSequence;
        private ManorInput lastDirection;

        internal ManorLan EnableLan() => Lan ??= new ManorLan(this);

        private void ResetNetworkInput()
        {
            jumpSequence = directionSequence = receivedSequence = 0;
            lastDirection = default;
            foreach (var actor in Actors)
                if (actor != null) actor.Pump.RemoteWater?.Dispose();
        }

        internal void NetworkMenu()
        {
            StopPump();
            foreach (var actor in Actors)
            {
                actor.Human = false;
                actor.Pump.RemoteWater?.Hide();
            }
            MenuOpen = false;
            wantsCursorLock = false;
            if (foam) foam.gameObject.SetActive(false);
            SyncPointer();
        }

        internal void LaunchNetworkGame(int seed)
        {
            Practice = false;
            BotsEnabled = true;
            Seed = seed;
            int fairies = Lan.Players.FindIndex(s => s.Role == 4);
            BeginRound(fairies, Lan.Players.Count - fairies, Lan.Portals, Lan.Charges, 0);
            for (int i = 0; i < Actors.Count; i++)
            {
                var seat = Lan.Players[i];
                var actor = Actors[i];
                actor.Human = seat.Id >= 0;
                seat.Input = new ManorInput { Yaw = actor.transform.eulerAngles.y, Pitch = 5 };
                seat.Pending.Clear();
                seat.Sequence = seat.Applied = 0;
                if (seat.Id == Lan.Me) Select(actor);
            }
            UpdateCamera();
            wantsCursorLock = true;
            ResetMouseLook();
            Message(Selected.IsVirus ? "바이러스 · 포탈을 열어 감염체를 퍼뜨리세요" :
                Selected.DisplayName + " · 감염체를 제거하고 오염을 정화하세요");
        }

        internal void TakeOver(int slot)
        {
            var actor = Actors[slot];
            actor.Human = false;
            StopPump(actor);
            actor.Route.Clear();
            actor.ThinkRemaining = 0;
        }

        internal void ResumePlay()
        {
            MenuOpen = false;
            wantsCursorLock = true;
            ResetMouseLook();
        }

        internal ManorInput ReadLanInput(float dt)
        {
#if MANOR_LAN_PROBE
            return ManorLanProbe.Controls(this);
#else
            TryReadControls(dt, false, out var input);
            return input;
#endif
        }

        internal void Predict(ManorInput input, int sequence, float dt)
        {
            // Only protect a changed direction until it reaches the host. Steady
            // movement must still accept corrections even with packets in flight.
            if (input.X != lastDirection.X || input.Z != lastDirection.Z ||
                ((input.X != 0 || input.Z != 0) && Mathf.Abs(Mathf.DeltaAngle(lastDirection.Yaw, input.Yaw)) >= 45))
            {
                lastDirection = input;
                directionSequence = sequence;
            }
            if (input.Has(ActionKey.Jump)) jumpSequence = sequence;
            DriveActor(Selected, input, dt, true);
        }

        private void ReconcileLocal(Vector3 position, float verticalSpeed, bool airborne)
        {
            if (!RoundOver && Selected.Alive && Selected.Controller.enabled && !Selected.Channeling)
            {
                if (receivedSequence < jumpSequence) return;
                if (receivedSequence < directionSequence)
                {
                    // An older snapshot cannot undo a local stop or reversal.
                    position.x = Selected.transform.position.x;
                    position.z = Selected.transform.position.z;
                }
            }
            Selected.CorrectMotion(position, verticalSpeed, airborne);
        }

        // Acknowledgements precede authoritative movement. A delayed pre-jump sample
        // must not take the predicted jump away while the button is still in flight.
        internal void WriteGame(BinaryWriter w)
        {
            foreach (var s in Lan.Players) w.Write(s.Applied);
            WriteSnapshot(w);
            foreach (var a in Actors)
            {
                w.Write(a.Pump.Spraying && a.Alive && !RoundOver);
                w.Write(a.LookPitch);
                w.Write(a.Pump.Fraction);
            }
        }

        internal void ReadGame(BinaryReader r)
        {
            foreach (var seat in Lan.Players)
            {
                int sequence = r.ReadInt32();
                if (seat.Id == Lan.Me) receivedSequence = sequence;
            }
            ReadSnapshot(r);
            foreach (var a in Actors)
            {
                bool on = r.ReadBoolean();
                float look = r.ReadSingle(), fraction = r.ReadSingle();
                if (!(look >= -79 && look <= 82 && fraction >= 0 && fraction <= 1)) throw new InvalidDataException();
                if (a == Selected)
                {
                    if (!a.Alive || RoundOver) StopPump();
                    continue;
                }
                a.Pump.Spraying = on;
                if (!on) { a.Pump.RemoteWater?.Hide(); continue; }
                a.LookPitch = look;
                var ray = SightRay(a);
                var water = WaterFor(a);
                for (int j = 0; j < water.Contacts.Length; j++)
                {
                    float side = 2f * j / (water.Contacts.Length - 1) - 1;
                    var turn = Quaternion.AngleAxis(Settings.sprayHalfAngle * side, Vector3.up);
                    TraceSpray(new Ray(ray.origin, turn * ray.direction), out water.Contacts[j]);
                }
                DrawWater(a, ray, water, fraction);
            }
        }

        private void Tell(MvpActor actor, string text)
        {
            if (actor == Selected) Message(text);
            else if (actor.Human && Multiplayer && Lan.IsHost) Lan.Tell(Actors.IndexOf(actor), text);
        }

        private void SendEffect(LanFx fx, MvpActor actor, Vector3 vector, Color color = default)
        {
            if (Multiplayer && Lan.IsHost && Lan.Humans > 1)
                Lan.Effect(fx, actor != null ? Actors.IndexOf(actor) : 0, vector, color);
        }

        internal void ShowEffect(LanFx fx, int slot, Vector3 value, Color32 color)
        {
            if (slot >= Actors.Count || !(value.sqrMagnitude < 10000f)) throw new InvalidDataException();
            var a = Actors[slot];
            switch (fx)
            {
                case LanFx.Shampoo:
                    shampooBurst.Fire(a.transform.position + Vector3.up * .30f, value, Settings.skillRange);
                    break;
                case LanFx.Beam: Beam(a, value); break;
                case LanFx.Pulse: Pulse(value, color); break;
                case LanFx.MudSwing:
                case LanFx.SlimeBomb:
                    if (!a.IsVirus) throw new InvalidDataException();
                    a.VirusAction.Play(fx == LanFx.SlimeBomb, value);
                    break;
                default: throw new InvalidDataException();
            }
        }
    }
}
