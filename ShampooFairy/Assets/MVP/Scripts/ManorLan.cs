using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Only the host assigns seats, runs the world and announces results. A connection
    // owns exactly one seat and sends controls, never a player index or world changes.
    internal sealed class ManorLan : IDisposable
    {
        private enum Packet : byte
        {
            Join, Rejected, Lobby, Prefer, Start, Input, State, Bot, Notice, Effect, Heartbeat, Hit, Bubble, Gesture
        }

        // SFN + version byte. Discovery and direct joins must agree on gesture packets.
        private const uint Protocol = 0x004E4653u | ((uint)ManorWire.Version << 24);
        private readonly MvpMatch match;
        private ManorWire wire;
        private readonly Dictionary<int, double> heard = new();
        private readonly List<int> expired = new();
        private readonly MemoryStream stream = new MemoryStream(8192);
        private readonly BinaryWriter writer;
        private string nickname;
        private int round, sent;
        private double heartbeat;
        private float inputInterval, stateInterval;
        private ManorInput previous;
        private bool wasOver;
        private static double Now => Time.realtimeSinceStartupAsDouble;

        public LanStage Stage { get; private set; }
        public bool IsHost { get; private set; }
        public string RoomName { get; private set; } = "";
        public string Status { get; private set; } = "";
        public string Address { get; private set; } = "";
        public int Me { get; private set; } = -1;
        public int Humans { get; private set; }
        public int Portals { get; private set; } = 3;
        public int Charges { get; private set; } = 5;
        public List<LanSeat> Players { get; } = new();
        public List<LanRoom> Rooms { get; } = new();

        public ManorLan(MvpMatch match)
        {
            this.match = match;
            writer = new BinaryWriter(stream);
            NewWire();
        }

        private void NewWire()
        {
            wire = new ManorWire { Connected = Connected, Received = Receive,
                Disconnected = Disconnected, Found = Found };
            wire.Browse();
        }

        public void Dispose()
        {
            wire?.Dispose();
            writer.Dispose();
        }

        private void Found(string ip, string name, int humans, bool playing)
        {
            if (Stage != LanStage.Home) return;
            if (ip == ManorWire.LocalAddress) ip = "127.0.0.1";
            var room = Rooms.Find(x => x.Ip == ip);
            if (room == null)
            {
                if (Rooms.Count >= 64) return;
                Rooms.Add(room = new LanRoom { Ip = ip });
            }
            room.Name = Clean(name, 20, "버블 저택");
            room.Humans = humans;
            room.Playing = playing;
            room.Seen = Now;
        }

        private static string Clean(string value, int limit, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string name = new string(value.Where(c => !char.IsControl(c) && !char.IsSurrogate(c)
                && c != '<' && c != '>').Take(limit).ToArray()).Trim();
            return name.Length == 0 ? fallback : name;
        }

        public void Host(string player, string room)
        {
            if (Stage != LanStage.Home) return;
            if (!wire.Host(out var error)) { Status = error; return; }
            RoomName = Clean(room, 20, "버블 저택");
            Address = ManorWire.LocalAddress;
            IsHost = true;
            Me = 0;
            Status = "";
            Stage = LanStage.Lobby;
            AddPlayer(0, player);
        }

        public void Join(string player, string ip)
        {
            if (Stage != LanStage.Home) return;
            if (!wire.Connect(ip, out var error)) { Status = error; return; }
            nickname = Clean(player, 12, "요정");
            Address = ip.Trim();
            Status = "";
            Stage = LanStage.Connecting;
            heard[0] = Now;
        }

        public void Solo(int startRole = 0)
        {
            if (Stage != LanStage.Home) return;
            wire.Dispose();
            Stage = LanStage.Solo;
            match.Practice = false;
            match.BotsEnabled = true;
            match.Seed = 24;
            match.BeginRound(4, 1, 3, 5, startRole);
        }

        public void Leave() => GoHome("");

        private void GoHome(string reason)
        {
            wire.Dispose();
            Stage = LanStage.Home;
            Status = reason;
            Players.Clear();
            Rooms.Clear();
            heard.Clear();
            IsHost = false;
            Humans = 0;
            Me = -1;
            Address = RoomName = "";
            match.NetworkMenu();
            NewWire();
        }

        public void Poll()
        {
            if (Stage == LanStage.Solo) return;
            wire.Poll();
            double now = Now;
            if (Stage == LanStage.Home)
            {
                if (now >= heartbeat)
                {
                    heartbeat = now + 1;
                    wire.Browse();
                }
                for (int i = Rooms.Count - 1; i >= 0; i--)
                    if (now - Rooms[i].Seen > 3.8) Rooms.RemoveAt(i);
                return;
            }
            if (IsHost) wire.Advertise(RoomName, Humans, Stage == LanStage.Game);
            if (now < heartbeat) return;
            heartbeat = now + 1;
            expired.Clear();
            foreach (var pair in heard)
                if (now - pair.Value > 8) expired.Add(pair.Key);
            foreach (int peer in expired)
            {
                if (!IsHost) { GoHome("방장과의 연결 시간이 초과됐습니다."); return; }
                wire.Close(peer);
            }
            if (Stage != LanStage.Connecting) Send(Packet.Heartbeat);
        }

        private void Connected(int peer)
        {
            heard[peer] = Now;
            if (!IsHost) Send(Packet.Join, w => w.Write(nickname));
        }

        private void Disconnected(int peer, string reason)
        {
            if (!IsHost) { GoHome(reason); return; }
            heard.Remove(peer);
            int i = Players.FindIndex(s => s.Id == peer);
            if (i < 0) return;
            Humans--;
            if (Stage == LanStage.Game)
            {
                ReplaceWithBot(i);
                Send(Packet.Bot, w => w.Write((byte)i));
            }
            else
            {
                Players.RemoveAt(i);
                UpdateLobby();
            }
        }

        private void ReplaceWithBot(int i)
        {
            var old = Players[i];
            if (old.Id <= 0 || old.Id == Me) throw new InvalidDataException();
            Players[i] = LanSeat.Bot(old.Role);
            match.TakeOver(i);
            match.Message(old.Name + " 님이 나가서 봇이 이어받았어요.");
        }

        private void AddPlayer(int peer, string name)
        {
            Players.Add(new LanSeat { Id = peer, Name = Clean(name, 12, "요정") });
            Humans++;
            UpdateLobby();
        }

        public void Prefer(int role)
        {
            if (Stage != LanStage.Lobby || role < -1 || role > 4) return;
            if (IsHost)
            {
                Players.Find(p => p.Id == Me).Preference = role;
                UpdateLobby();
            }
            else Send(Packet.Prefer, w => w.Write((sbyte)role));
        }

        public void Configure(int portals, int charges)
        {
            if (!IsHost || Stage != LanStage.Lobby) return;
            Portals = Mathf.Clamp(portals, 1, match.PortalPoints.Length);
            Charges = Mathf.Clamp(charges, 0, 10);
            UpdateLobby();
        }

        private void UpdateLobby()
        {
            ManorSeats.Assign(Players);
            foreach (var seat in Players)
                if (seat.Id > 0) Send(Packet.Lobby, w =>
                {
                    w.Write(seat.Id);
                    w.Write(RoomName);
                    w.Write((byte)Portals);
                    w.Write((byte)Charges);
                    w.Write((byte)Players.Count);
                    foreach (var p in Players)
                    {
                        w.Write(p.Id); w.Write(p.Name);
                        w.Write((byte)p.Role); w.Write((sbyte)p.Preference);
                    }
                }, seat.Id);
        }

        private void ReadLobby(BinaryReader reader)
        {
            Me = reader.ReadInt32();
            RoomName = Clean(reader.ReadString(), 20, "버블 저택");
            Portals = reader.ReadByte();
            Charges = reader.ReadByte();
            int count = reader.ReadByte();
            if (Me <= 0 || Portals < 1 || Portals > match.PortalPoints.Length || Charges > 10 ||
                count < 5 || count > ManorSeats.Capacity) throw new InvalidDataException();
            Players.Clear();
            Humans = 0;
            int fairies = 0, viruses = 0;
            for (int i = 0; i < count; i++)
            {
                var p = new LanSeat { Id = reader.ReadInt32(), Name = Clean(reader.ReadString(), 12, "요정"),
                    Role = reader.ReadByte(), Preference = reader.ReadSByte() };
                if (p.Id < -1 || p.Role > 4 || p.Preference < -1 || p.Preference > 4 ||
                    (p.Id >= 0 && Players.Exists(x => x.Id == p.Id))) throw new InvalidDataException();
                if (p.Role == 4) viruses++;
                else if (viruses != 0 || p.Role != fairies++ % 4) throw new InvalidDataException();
                if (p.Id >= 0) Humans++;
                Players.Add(p);
            }
            if (fairies < 4 || fairies > 8 || viruses < 1 || viruses > 2 ||
                !Players.Exists(p => p.Id == 0) || !Players.Exists(p => p.Id == Me)) throw new InvalidDataException();
            Stage = LanStage.Lobby;
            match.NetworkMenu();
        }

        public void StartGame()
        {
            if (!IsHost || Stage != LanStage.Lobby) return;
            int seed = Guid.NewGuid().GetHashCode();
            round++;
            Send(Packet.Start, w => { w.Write(round); w.Write(seed); });
            Launch(seed);
        }

        private void Launch(int seed)
        {
            Stage = LanStage.Game;
            inputInterval = stateInterval = 0;
            sent = 0;
            previous = default;
            wasOver = false;
            match.LaunchNetworkGame(seed);
        }

        public void ReturnToLobby()
        {
            if (!IsHost || Stage != LanStage.Game) return;
            Stage = LanStage.Lobby;
            match.NetworkMenu();
            UpdateLobby();
        }

        // Do not trust a client-provided timestep. Hold movement between packets and
        // consume discrete actions once, even if several packets arrive in one frame.
        public void Step(float dt, ManorInput input)
        {
            if (Stage != LanStage.Game || dt <= 0) return;
            if (!IsHost)
            {
                if (!match.RoundOver)
                {
                    inputInterval -= dt;
                    if (inputInterval <= 0 || previous.X != input.X || previous.Z != input.Z ||
                        input.Keys != previous.Keys || (input.Keys & ~(ActionKey.Hold | ActionKey.ScreenAxes)) != 0)
                    {
                        sent++;
                        Send(Packet.Input, w => { w.Write(round); w.Write(sent); input.Write(w); });
                        inputInterval = 1f / 40f;
                        previous = input;
                    }
                    match.Predict(input, sent, dt);
                }
                match.AnimateReplica(dt);
                return;
            }
            if (!match.RoundOver)
            {
                double now = Now;
                for (int i = 0; i < Players.Count; i++)
                {
                    var seat = Players[i];
                    if (seat.Id < 0) continue;
                    var cmd = seat.Id == Me ? input : seat.Input;
                    seat.Applied = seat.Sequence;
                    Vector3? movement = null;
                    if (seat.Id != Me && now - seat.LastInput > .15)
                    {
                        seat.Pending.Clear();
                        cmd.X = cmd.Z = 0;
                        cmd.Keys = 0;
                    }
                    else if (!match.Actors[i].Alive)
                    {
                        seat.Pending.Clear();
                        seat.Input.Keys = 0;
                        seat.Input.X = seat.Input.Z = 0;
                    }
                    else if (seat.Pending.Count > 0)
                    {
                        // Actions keep their original target. Walk using the newest
                        // axes and yaw, even if the click was queued before a stop.
                        movement = seat.Input.WorldMovement;
                        (seat.Applied, cmd) = seat.Pending.Dequeue();
                    }
                    match.DriveActor(match.Actors[i], cmd, dt, false, movement);
                }
                match.Tick(dt);
            }
            stateInterval -= dt;
            if (Humans > 1 && (stateInterval <= 0 || wasOver != match.RoundOver))
            {
                Send(Packet.State, w => { w.Write(round); match.WriteGame(w); });
                wasOver = match.RoundOver;
                stateInterval = match.RoundOver ? 1f : Mathf.Max(0, stateInterval + .05f);
            }
        }

        internal void Bubble(int id, Vector3 position, Vector3 velocity, bool burst)
        {
            Send(Packet.Bubble, w => {
                w.Write(id); w.Write(burst);
                w.Write(position.x); w.Write(position.y); w.Write(position.z);
                if (burst) return;
                w.Write(velocity.x); w.Write(velocity.y); w.Write(velocity.z);
            });
        }

        // The guest can still be interpolating an older pose when the gesture arrives.
        internal void Gesture(int slot, bool thrown, Vector3 origin, Vector3 target)
        {
            Send(Packet.Gesture, w => {
                w.Write((byte)slot); w.Write(thrown);
                w.Write(origin.x); w.Write(origin.y); w.Write(origin.z);
                w.Write(target.x); w.Write(target.y); w.Write(target.z);
            });
        }

        internal void Effect(LanFx fx, int slot, Vector3 v, Color32 color)
        {
            Send(Packet.Effect, w => {
                w.Write((byte)fx); w.Write((byte)slot);
                w.Write(v.x); w.Write(v.y); w.Write(v.z);
                w.Write(color.r); w.Write(color.g); w.Write(color.b); w.Write(color.a);
            });
        }

        internal void ConfirmHit(int slot, bool suppressed)
        {
            int peer = Players[slot].Id;
            if (peer > 0) Send(Packet.Hit, w => w.Write(suppressed), peer);
        }

        internal void Tell(int slot, string text)
        {
            int peer = Players[slot].Id;
            if (peer > 0) Send(Packet.Notice, w => w.Write(text), peer);
        }

        private void Send(Packet kind, Action<BinaryWriter> body = null, int recipient = -1)
        {
            stream.SetLength(0);
            writer.Write(Protocol);
            writer.Write((byte)kind);
            body?.Invoke(writer);
            var packet = stream.ToArray();
            if (!IsHost) wire.Send(0, packet);
            else if (recipient > 0) wire.Send(recipient, packet);
            else foreach (var p in Players)
                if (p.Id > 0) wire.Send(p.Id, packet);
        }

        private void Reject(int peer, string reason)
        {
            Send(Packet.Rejected, w => w.Write(reason), peer);
            wire.Close(peer);
        }

        private void Receive(int peer, byte[] packet)
        {
            try
            {
                using var reader = new BinaryReader(new MemoryStream(packet, false));
                if (reader.ReadUInt32() != Protocol) throw new InvalidDataException();
                var kind = (Packet)reader.ReadByte();
                if (IsHost) FromPlayer(peer, kind, reader);
                else FromHost(kind, reader);
                if (Stage == LanStage.Home) return;
                if (reader.BaseStream.Position != packet.Length) throw new InvalidDataException();
                heard[peer] = Now;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException ||
                e is FormatException || e is OverflowException || e is IndexOutOfRangeException)
            {
                if (IsHost) wire.Close(peer);
                else GoHome("방 데이터가 올바르지 않습니다. 같은 버전인지 확인하세요.");
            }
        }

        private void FromPlayer(int peer, Packet kind, BinaryReader reader)
        {
            var seat = Players.Find(p => p.Id == peer);
            if (seat == null)
            {
                if (kind != Packet.Join) throw new InvalidDataException();
                string name = reader.ReadString();
                if (Stage != LanStage.Lobby) Reject(peer, "이미 시작된 경기입니다. 대기실에서 다시 참가하세요.");
                else if (Humans >= ManorSeats.Capacity) Reject(peer, "정원 10명이 모두 찼습니다.");
                else AddPlayer(peer, name);
                return;
            }
            switch (kind)
            {
                case Packet.Heartbeat: return;
                case Packet.Prefer:
                    int role = reader.ReadSByte();
                    if (role < -1 || role > 4) throw new InvalidDataException();
                    if (Stage == LanStage.Lobby && seat.Preference != role)
                    {
                        seat.Preference = role;
                        UpdateLobby();
                    }
                    return;
                case Packet.Input:
                    int game = reader.ReadInt32();
                    int seq = reader.ReadInt32();
                    var cmd = ManorInput.Read(reader);
                    if (Stage != LanStage.Game || game != round || seq <= seat.Sequence) return;
                    // Keep the aim of each click and preserve release/press ordering
                    // when multiple client frames arrive in the same TCP read.
                    if ((cmd.Keys & ~(ActionKey.Hold | ActionKey.ScreenAxes)) != 0 ||
                        (seat.Input.Has(ActionKey.Hold) && !cmd.Has(ActionKey.Hold)))
                    {
                        if (seat.Pending.Count >= 12) throw new InvalidDataException();
                        seat.Pending.Enqueue((seq, cmd));
                    }
                    seat.Sequence = seq;
                    seat.Input = cmd;
                    seat.Input.Keys &= ActionKey.Hold | ActionKey.ScreenAxes;
                    seat.LastInput = Now;
                    return;
                default: throw new InvalidDataException();
            }
        }

        private void FromHost(Packet kind, BinaryReader reader)
        {
            switch (kind)
            {
                case Packet.Heartbeat: return;
                case Packet.Rejected: GoHome(Clean(reader.ReadString(), 64, "참가할 수 없습니다.")); return;
                case Packet.Lobby: ReadLobby(reader); return;
                case Packet.Start when Stage == LanStage.Lobby:
                    round = reader.ReadInt32();
                    Launch(reader.ReadInt32());
                    return;
                case Packet.State when Stage == LanStage.Game:
                    if (reader.ReadInt32() != round) throw new InvalidDataException();
                    match.ReadGame(reader);
                    return;
                case Packet.Bot when Stage == LanStage.Game:
                    int index = reader.ReadByte();
                    if (index >= Players.Count) throw new InvalidDataException();
                    ReplaceWithBot(index);
                    Humans--;
                    return;
                case Packet.Hit when Stage == LanStage.Game:
                    match.ShowHitMarker(reader.ReadBoolean());
                    return;
                case Packet.Notice when Stage == LanStage.Game:
                    match.Message(Clean(reader.ReadString(), 80, ""));
                    return;
                case Packet.Bubble when Stage == LanStage.Game:
                    int bubbleId = reader.ReadInt32();
                    bool burst = reader.ReadBoolean();
                    var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var velocity = burst ? Vector3.zero : new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    match.ReceiveBubble(bubbleId, position, velocity, burst);
                    return;
                case Packet.Gesture when Stage == LanStage.Game:
                    int owner = reader.ReadByte();
                    bool thrown = reader.ReadBoolean();
                    var origin = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var target = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    if (owner >= match.Actors.Count || !match.Actors[owner].IsVirus ||
                        !(origin.sqrMagnitude < 10000f && target.sqrMagnitude < 10000f))
                        throw new InvalidDataException("Invalid virus gesture.");
                    match.Actors[owner].VirusAction.Play(thrown, origin, target);
                    return;
                case Packet.Effect when Stage == LanStage.Game:
                    var fx = (LanFx)reader.ReadByte();
                    int slot = reader.ReadByte();
                    var v = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var c = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
                    match.ShowEffect(fx, slot, v, c);
                    return;
                default: throw new InvalidDataException();
            }
        }
    }
}
