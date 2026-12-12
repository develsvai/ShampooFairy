using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEditor;
using System.IO;
using static ShampooFairy.Mvp.MvpGrid;
using static ShampooFairy.Mvp.MvpManor;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpValidation
    {
        public static void ValidateLanInEditor(MvpMatch running)
        {
            match = running;
            match.enabled = false;
            Results.Clear();
            var old = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            try
            {
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>("LanChecks");
                mouse = InputSystem.AddDevice<Mouse>("LanChecks");
                InputSystem.EnableDevice(keyboard);
                InputSystem.EnableDevice(mouse);
                CheckLan();
            }
            catch (Exception e) { Results.AppendLine(e.ToString()); Debug.LogException(e); }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                InputSystem.settings.backgroundBehavior = oldBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = old;
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/LAN-dimensions-validation.txt", Results.ToString());
                Debug.Log(Results.ToString());
                EditorApplication.isPlaying = false;
                if (Application.isBatchMode)
                {
                    int exitCode = Results.ToString().Contains("MVP_LAN_OK") ? 0 : 1;
                    EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
                }
            }
        }
        // Independent world instances and real TCP connections on loopback. No simulated
        // transport, shared character references or copying state around the network layer.
        static void CheckLan()
        {
            var host = match.EnableLan();
            var games = new List<MvpMatch> { match };
            MvpMatch MakeClient()
            {
                var go = new GameObject("LAN test peer");
                go.SetActive(false);
                var world = go.AddComponent<MvpMatch>();
                world.Settings = match.Settings;
                world.ViewCamera = new GameObject("Guest camera").AddComponent<Camera>();
                world.ViewCamera.transform.SetParent(go.transform, false);
                world.ViewCamera.enabled = false;
                world.PortalPoints = match.PortalPoints;
                world.VirusSupplies = match.VirusSupplies;
                world.FairySupplies = match.FairySupplies;
                world.FairySpawn = match.FairySpawn;
                world.VirusSpawn = match.VirusSpawn;
                world.AutoStart = false;
                go.SetActive(true);
                world.enabled = false;
                world.EnableLan();
                games.Add(world);
                return world;
            }

            void Wait(Func<bool> done, string reason, double timeout = 3)
            {
                var deadline = Time.realtimeSinceStartupAsDouble + timeout;
                do
                {
                    foreach (var game in games) game.Lan.Poll();
                    if (done()) return;
                    Thread.Sleep(1);
                } while (Time.realtimeSinceStartupAsDouble < deadline);
                throw new InvalidOperationException(reason + " | " + string.Join(", ", games.Select(
                    g => $"{g.Lan.Stage}/{g.Lan.Humans} {g.Lan.Status}")));
            }

            try
            {
                host.Host("방장", "물방울");
                var peer = MakeClient();
                var client = peer.Lan;
                Require(host.IsHost && host.Humans == 1 && host.Players.Count == 5,
                    "host with four bots in the minimum five-seat room " + host.Status);
                Wait(() => client.Rooms.Any(x => x.Name == "물방울"), "discover host via UDP");
                Require(client.Rooms.Any(x => x.Name == "물방울" && x.Humans == 1 && !x.Playing),
                    "UDP room discovery with name, population and availability");
                client.Join("친구", "127.0.0.1");
                Wait(() => client.Stage == LanStage.Lobby && client.Humans == 2, "join over TCP");
                client.Prefer(4);
                host.Prefer(0);
                host.Configure(2, 4);
                Wait(() => client.Players.Last().Id == client.Me && client.Portals == 2 &&
                    client.Charges == 4 && client.Players[0].Id == 0, "lobby roles");
                client.StartGame();
                client.Configure(10, 9);
                Require(client.Stage == LanStage.Lobby && client.Portals == 2 && client.Players.Count(s => s.Id < 0) == 3,
                    "guest cannot launch or configure, two players receive three bots");
                host.StartGame();
                Wait(() => client.Stage == LanStage.Game, "guest receives start");
                Require(peer.Selected.IsVirus && !match.Selected.IsVirus && peer.Seed == match.Seed &&
                    peer.Actors.Count == 5 && match.Actors.Count(a => a.Human) == 2,
                    "seed, 4:1 roles and independent control");
                var virus = match.Actors.Last();
                var start = Point(32.5f, 11.5f);
                virus.Teleport(start);
                match.BotsEnabled = false;
                LanSeat Remote() => host.Players.First(p => p.Id == client.Me);
                void Frame(ManorInput remote = default, ManorInput local = default)
                {
                    int previous = Remote().Sequence;
                    client.Step(.05f, remote);
                    Wait(() => Remote().Sequence > previous, "receive input");
                    host.Step(.05f, local);
                    Wait(() => peer.Elapsed == match.Elapsed || client.Stage != LanStage.Game, "receive world");
                    if (client.Stage != LanStage.Game) throw new InvalidOperationException(client.Status);
                    match.UpdateSound(.05f);
                    peer.UpdateSound(.05f);
                }
                Frame();
                Wait(() => peer.Elapsed > 0, "initial snapshot");
                var owner = peer.Selected;
                var hostOwner = match.Selected;
                var hostPosition = hostOwner.transform.position;
                virus.KnockOut(2f); hostOwner.KnockOut(2f);
                Frame(); match.UpdateCamera(); peer.UpdateCamera();
                Require(peer.Spectating && match.Spectating && peer.SpectatorTarget == null &&
                    match.SpectatorTarget != null, "host stun drives guest virus overview and host fairy teammate spectating");
                Require(peer.ReadLanInput(.05f).Keys == 0, "stunned client sends no gameplay actions");
                client.Prefer(0); host.Prefer(4);
                Require(peer.Selected == owner && match.Selected == hostOwner && Remote().Role == 4,
                    "mid-round role requests cannot reassign either player");
                int queued = Remote().Sequence;
                client.Step(.05f, new ManorInput { Keys = ActionKey.Create });
                Wait(() => Remote().Sequence > queued, "queued action before spectating");
                float spectatorTime = match.Elapsed;
                for (int i = 0; i < 16; i++)
                    Frame(new ManorInput { X = 1, Keys = ActionKey.Jump | ActionKey.Create },
                          new ManorInput { Z = 1, Keys = ActionKey.Skill | ActionKey.Press });
                Require(MvpActor.Flat(virus.transform.position - start).magnitude < .001f && hostOwner.transform.position == hostPosition &&
                    !virus.Airborne && !virus.Channeling && !hostOwner.Pump.Spraying && hostOwner.SkillRemaining == 0 &&
                    match.Portals.Count == 2 && Remote().Pending.Count == 0,
                    "host stun blocks host and guest actions and clears pending actions over TCP");
                Require(peer.Elapsed == match.Elapsed && match.Elapsed > spectatorTime &&
                    peer.Selected == owner && match.Selected == hostOwner && host.Humans == 2,
                    "LAN spectator keeps seat, role, connection and advancing shared clock");
                peer.SetView2D(true, false); match.SetView2D(false, false);
                Require(peer.Playing2D && match.FirstPerson, "LAN spectator supports independent 2D and 3D views");
                for (int i = 0; i < 25; i++) Frame();
                match.UpdateCamera(); peer.UpdateCamera();
                Require(!peer.Spectating && !match.Spectating && peer.Selected == owner && match.Selected == hostOwner,
                    "both spectators return to their original actors");
                match.SetView2D(false, false);
                peer.SetView2D(true, false);
                virus.Teleport(start); Frame();
                float began = match.Elapsed;
                for (int i = 0; i < 4; i++) Frame(new ManorInput { Z = 1, Yaw = 90, Keys = ActionKey.ScreenAxes });
                Require(virus.transform.position.z > start.z + 1 && Mathf.Abs(virus.transform.position.x - start.x) < .02f &&
                    !match.FlatView && peer.FlatView && peer.Elapsed == match.Elapsed && match.Elapsed > began,
                    "3D host and 2D guest share time and screen-axis movement over TCP");
                virus.Teleport(start); Frame();
                Require(!peer.ViewCamera.TryGetComponent<AudioListener>(out _) &&
                    peer.GetComponentsInChildren<AudioSource>().Length == 0,
                    "simulated peers do not add a second listener or song");
                for (int i=0; i<5; i++)
                    Frame(new ManorInput { Z = 1, Yaw = 90, Keys = i == 0 ? ActionKey.Jump : 0 });
                Require(virus.transform.position.x > start.x + 1 && virus.Airborne && peer.Selected.Airborne,
                    "remote movement and jump reach host");
                for (int i=0; i<18; i++) Frame();
                var free = match.PortalPoints.First(p => match.Portals.All(q => Vector3.Distance(q.Position,p)>6));
                virus.Teleport(free);
                Frame(new ManorInput { Keys = ActionKey.Attack });
                Require(virus.VirusAction.Busy && peer.Selected.VirusAction.Busy &&
                    !peer.Selected.VirusAction.Thrown && peer.Selected.VirusAction.Target == virus.VirusAction.Target,
                    "guest bat and host agree on the mud splash point");
                for (int i = 0; i < 16; i++) Frame();
                Frame(new ManorInput { Keys = ActionKey.Press, Yaw = 45 });
                Require(virus.VirusAction.Thrown && peer.Selected.VirusAction.Thrown &&
                    peer.Selected.VirusAction.Target == virus.VirusAction.Target &&
                    peer.Selected.VirusAction.Origin == virus.VirusAction.Origin &&
                    virus.Bombs == 0 && match.BubbleEffectCount == 0,
                    "guest and host share the cosmetic throw origin and landing without a real bomb");
                for (int i = 0; i < 31; i++) Frame();
                Frame(new ManorInput { Keys = ActionKey.Create });
                Frame();
                Require(virus.Channeling && peer.Selected.Channeling && peer.PortalCharges == 3 && peer.Portals.Count == 3,
                    "remote portal creation, reservation, payment and countdown");
                for (int i = 0; i < 8; i++)
                {
                    var selected = peer.Selected;
                    float time = peer.Selected.ChannelElapsed;
                    peer.SetView2D(!peer.FlatView, false);
                    match.SetView2D(!match.FlatView, false);
                    Require(peer.Selected == selected && peer.Selected.Channeling && peer.Selected.ChannelElapsed == time,
                        "view toggle keeps the guest's in-progress channel " + i);
                    Frame();
                }
                match.MenuOpen = true;
                for (int i=0; i<202; i++) Frame();
                match.MenuOpen = false;
                Wait(() => peer.Portals.Last().Active, "portal activation");
                Require(match.Portals.Last().Active && peer.Grid.InfectionScore > 0 &&
                    peer.Grid.InfectionLevel.SequenceEqual(match.Grid.InfectionLevel) &&
                    peer.Bugs.Select(b => b.Id).SequenceEqual(match.Bugs.Select(b => b.Id)),
                    "opening continues through host menu, live swarm and all 9600 infection levels agree");
                match.Selected.Teleport(start);
                virus.Teleport(start + Vector3.right * 3);
                Frame();
                var virusAttack = new ManorInput { Yaw = 270, Pitch = 4.4f, Keys = ActionKey.Attack | ActionKey.ScreenAxes };
                Frame(virusAttack);
                Require(match.Selected.CleanseBlockedRemaining > 19.9f &&
                    match.Selected.CleanseBlockedRemaining == peer.Actors[0].CleanseBlockedRemaining &&
                    match.Actors.Skip(1).All(a => a.CleanseBlockedRemaining == 0),
                    "guest virus attack blocks only the targeted host fairy on both peers");
                var late = MakeClient();
                late.Lan.Join("늦은 참가", "127.0.0.1");
                Wait(() => late.Lan.Stage == LanStage.Home, "in-progress join");
                Require(late.Lan.Status.Contains("시작") && host.Humans == 2, "no mid-game join");
                host.ReturnToLobby();
                Wait(() => client.Stage == LanStage.Lobby, "return to lobby");

                // A fresh round keeps the guest's captures independent of the first swarm.
                host.StartGame();
                Wait(() => client.Stage == LanStage.Game, "guest virus bomb round");
                match.BotsEnabled = false;
                var thrower = match.Actors.Last();
                thrower.Teleport(start + Vector3.right * 3);
                var hatch = match.Portals.Single(p => p.Producing);
                var capture = new ManorInput { Yaw = 270, Pitch = 7.8f, Keys = ActionKey.Attack | ActionKey.ScreenAxes };
                for (int count = 1; count <= 10; count++)
                {
                    var target = match.Bugs.FirstOrDefault() ?? match.SpawnBug(hatch);
                    target.Root.transform.position = start + Vector3.right;
                    Frame();
                    Frame(capture);
                    Require(thrower.CapturedBugs == count % 10 && thrower.Bombs == count / 10 &&
                        peer.Selected.CapturedBugs == thrower.CapturedBugs && peer.Selected.Bombs == thrower.Bombs &&
                        !match.Bugs.Contains(target) && peer.Bugs.All(b => b.Id != target.Id),
                        $"guest virus capture {count} removes the bug and updates both inventories");
                    for (int i = 0; i < 4; i++) Frame();
                }
                var bomb = new ManorInput { Yaw = 270, Pitch = 4.4f, Keys = ActionKey.Bomb | ActionKey.ScreenAxes };
                match.Selected.Teleport(start);
                match.Actors[1].Teleport(start + Vector3.left * 1.5f);
                Frame(new ManorInput { Yaw = 270, Keys = ActionKey.ScreenAxes });
                Require(thrower.Bombs == 1 && peer.Selected.Bombs == 1 && Remote().Pending.Count == 0,
                    "screen axes alone neither throw nor queue a bomb");
                int scoreBeforeImpact = match.Grid.InfectionScore;
                Frame(bomb);
                Require(thrower.Bombs == 0 && peer.Selected.Bombs == 0 && match.Selected.Alive &&
                    Remote().Input.Keys == ActionKey.ScreenAxes,
                    "2D guest throw spends one bomb and only screen axes stay held after transmission");
                for (int i = 0; i < 10 && match.Selected.Alive; i++) Frame();
                Require(match.Spectating && !peer.Spectating && !peer.Actors[0].Alive &&
                    match.Selected.RespawnRemaining > 29.9f &&
                    match.Selected.RespawnRemaining == peer.Actors[0].RespawnRemaining &&
                    match.Actors.Skip(1).All(a => a.Alive) && peer.Actors.Skip(1).All(a => a.Alive),
                    "only the directly hit host spectates while the nearby fairy survives on both peers");
                Require(match.Grid.InfectionScore > scoreBeforeImpact && match.Grid.InfectionLevel[InfectionCell(start)] > 0 &&
                    peer.Grid.InfectionLevel.SequenceEqual(match.Grid.InfectionLevel),
                    "guest bomb spreads contamination on the host and both floors agree");
                host.ReturnToLobby();
                Wait(() => client.Stage == LanStage.Lobby, "return after guest throw");
                host.Prefer(4);
                client.Prefer(0);
                Wait(() => client.Players[0].Id == client.Me && host.Players.Last().Id == 0, "swap roles");
                host.StartGame();
                Wait(() => client.Stage == LanStage.Game, "rematch");
                var fairy = match.Actors[0];
                match.BotsEnabled = false;
                fairy.Teleport(start);
                match.Selected.Teleport(start + Vector3.right * 3);
                Frame();
                match.SetView2D(false, false);
                peer.SetView2D(true, false);
                Frame(new ManorInput { Yaw = 90, Keys = ActionKey.Skill });
                Frame();
                Require(match.FoamOnScreen && peer.Actors.Last().Hits == 1 && peer.Selected.SkillRemaining > 0,
                    "2D fairy shampoo hits 3D virus; cooldown, blindness and hit replicate");
                Require(peer.HitMarkerRemaining > 0 && !peer.HitMarkerSuppressed && match.HitMarkerRemaining == 0,
                    "ordinary Q hit is confirmed only to the attacking guest");
                var sources = match.GetComponentsInChildren<AudioSource>();
                Require(sources.Any(s => s.clip && s.clip.name == "Shampoo") &&
                    sources.Any(s => s.clip && s.clip.name == "Hurt"),
                    "host hears nearby guest shampoo cast and own impact");
                var patch = InfectionCell(start + Vector3.right * 3);
                match.Grid.Infect(Cell(InfectionCenter(patch)));
                var dir = Quaternion.LookRotation(InfectionCenter(patch) + Vector3.up * .07f -
                    (start + Vector3.up * .48f)).eulerAngles;
                ManorInput SprayWithEnter()
                {
                    SetDevices(Key.Enter);
                    // Batch tests exercise real device sampling. Editor menus can move
                    // focus away from Game View, so inject the same command in that case.
                    var input = Application.isBatchMode || Application.isFocused
                        ? peer.ReadLanInput(.05f)
                        : new ManorInput { Keys = ActionKey.ScreenAxes | ActionKey.Hold |
                            (keyboard.enterKey.wasPressedThisFrame ? ActionKey.Press : 0) };
                    input.Yaw = dir.y;
                    input.Pitch = dir.x;
                    return input;
                }
                for (int i=0; i<=20; i++)
                {
                    Frame(SprayWithEnter());
                    if (i == 2) Require(sources.Count(s => s.clip && s.clip.name == "Spray" && s.volume > 0) == 1,
                        "one nearby guest stream audible on host");
                }
                SetDevices();
                Require(sources.All(s => !s.clip || s.clip.name != "Spray" || s.volume == 0),
                    "remote spray is silent after pump runs out");
                Require(peer.Grid.InfectionLevel[patch] == 0 && match.CleanedCells > 0 && peer.CleanedCells == match.CleanedCells &&
                    Mathf.Abs(fairy.Energy - 75.75f) < .01f, "guest holding Enter cleans on the host and costs a single dose");
                int before = Remote().Sequence;
                client.Step(.05f, default);
                client.Step(.05f, new ManorInput { Yaw = dir.y, Pitch = dir.x, Keys = ActionKey.Press | ActionKey.Hold });
                Wait(() => Remote().Sequence == before + 2, "release and press before one host frame");
                host.Step(.05f, default);
                Require(!fairy.Pump.NeedsRelease && !fairy.Pump.Spraying && Remote().Applied == before + 1,
                    "rapid pump release is processed and acknowledged separately");
                host.Step(.05f, default);
                Require(fairy.Pump.Spraying && fairy.Energy < 75.75f && Remote().Applied == before + 2,
                    "rapid second press starts a new remote pump");
                Frame();
                var bug = match.Bugs.First();
                bug.Root.transform.position = start + Vector3.right * 2;
                before = Remote().Sequence;
                var stoppedAt = fairy.transform.position;
                client.Step(.05f, new ManorInput { Z = 1, Yaw = 90, Pitch = 6, Keys = ActionKey.Attack });
                client.Step(.05f, new ManorInput { Yaw = 270 });
                var predictedStop = peer.Selected.transform.position;
                Wait(() => Remote().Sequence == before + 2, "click followed by turn");
                host.Step(.05f, default);
                Require(match.RemovedBugs > 0, "turning after clicking preserves original aim");
                Require(MvpActor.Flat(fairy.transform.position - stoppedAt).magnitude < .005f,
                    "queued click cannot replay movement after a stop packet");
                Wait(() => peer.Elapsed == match.Elapsed, "snapshot before stop acknowledgement");
                Require(MvpActor.Flat(peer.Selected.transform.position - predictedStop).magnitude < .005f,
                    "a snapshot older than the direction change cannot pull the guest back");
                Frame();
                Require(match.RemovedBugs > 0 && peer.RemovedBugs == match.RemovedBugs &&
                    !peer.Bugs.Any(b => b.Id == bug.Id), $"guest click removes one specific bug on both worlds ({match.RemovedBugs}/{peer.RemovedBugs})");
                var turningAt = fairy.transform.position;
                before = Remote().Sequence;
                client.Step(.05f, new ManorInput { Z = 1, Yaw = 90, Keys = ActionKey.Press | ActionKey.Hold });
                client.Step(.05f, new ManorInput { Z = 1, Yaw = 270, Keys = ActionKey.Hold });
                Wait(() => Remote().Sequence == before + 2, "turn while still holding W");
                host.Step(.05f, default);
                Require((MvpActor.Flat(fairy.transform.position - turningAt) - Vector3.left * .4f).magnitude < .01f,
                    "new camera direction controls movement even when the prior spray is queued");
                Frame();
                for (int i = 0; i < 110 && fairy.SkillRemaining > 0; i++) Frame();
                Frame(new ManorInput { Yaw = 270, Keys = ActionKey.Skill });
                Require(fairy.SkillRemaining > 0 && match.Selected.Hits == 1 &&
                    peer.HitMarkerRemaining == 0 && match.HitMarkerRemaining == 0,
                    "previous marker fades and a missed Q spends cooldown without confirming a hit");

                // Interrupt a live predicted spray and try both holding and pressing again.
                fairy.Teleport(start);
                match.Selected.Teleport(start + Vector3.right * 3);
                Frame();
                Frame(SprayWithEnter());
                Require(fairy.Pump.Spraying && peer.Spraying, "guest is spraying before host virus hits");
                Frame(SprayWithEnter(), virusAttack);
                Require(!fairy.Pump.Spraying && !peer.Spraying && fairy.CleanseBlockedRemaining > 19.9f &&
                    fairy.CleanseBlockedRemaining == peer.Selected.CleanseBlockedRemaining,
                    "host virus stops the guest stream and its prediction on the hit snapshot");
                float blockedEnergy = fairy.Energy;
                match.Grid.Infect(Cell(InfectionCenter(patch)));
                Frame(SprayWithEnter());
                SetDevices();
                Frame();
                Frame(SprayWithEnter());
                SetDevices();
                Require(!fairy.Pump.Spraying && !peer.Spraying && fairy.Energy == blockedEnergy &&
                    peer.Selected.Energy == blockedEnergy && match.Grid.InfectionLevel[patch] == 2 &&
                    peer.Grid.InfectionLevel[patch] == 2,
                    "blocked guest Enter hold and re-press cannot spend energy or cleanse");
                var producing = match.Portals.Single(p => p.Producing);
                var remotePortal = peer.Portals[match.Portals.IndexOf(producing)];
                fairy.Teleport(producing.Position);
                foreach (var pickup in match.Pickups) pickup.Remaining = match.Settings.pickupRespawn;
                float energy = fairy.Energy;
                var survivors = match.Bugs.Select(b => b.Id).ToArray();
                float clock = producing.SpawnClock;
                var interact = new ManorInput { Keys = ActionKey.Open };
                Frame(interact);
                Require(producing.Active && !producing.Producing && !producing.Sealed && !fairy.Channeling &&
                    Mathf.Abs(producing.PauseRemaining - 19.95f) < .001f &&
                    remotePortal.PauseRemaining == producing.PauseRemaining &&
                    Mathf.Abs(fairy.Energy - (energy - 20)) < .001f && fairy.Energy == peer.Selected.Energy,
                    "guest shampoo E immediately pauses production for 20 seconds for one cost");
                Frame(interact);
                Require(Mathf.Abs(producing.PauseRemaining - 19.90f) < .001f &&
                    Mathf.Abs(fairy.Energy - (energy - 20)) < .001f && match.SpawnBug(producing) == null &&
                    match.PortalOrBase(match.Selected.Spawn) == match.Selected.Spawn,
                    "repeat E cannot extend the pause, charge again, spawn a bug or offer a respawn");
                for (int i = 0; i < 397; i++) Frame();
                Require(fairy.CleanseBlockedRemaining == 0 && peer.Selected.CleanseBlockedRemaining == 0,
                    "host and guest clear the cleanse block after 20 seconds");
                Require(!producing.Producing && producing.SpawnClock == clock && remotePortal.SpawnClock == clock &&
                    survivors.SequenceEqual(match.Bugs.Select(b => b.Id)) && survivors.SequenceEqual(peer.Bugs.Select(b => b.Id)),
                    "paused portal preserves its spawn clock and existing swarm on both peers");
                Frame();
                Frame();
                Require(producing.Producing && remotePortal.Producing &&
                    Mathf.Abs(producing.SpawnClock - clock - .05f) < .001f && match.Bugs.Count == survivors.Length,
                    "pause expires and resumes the original spawn clock without a burst");
                for (int i = 0; i < 82 && match.Bugs.Count == survivors.Length; i++) Frame();
                Require(match.Bugs.Count == survivors.Length + 1 && peer.Bugs.Count == match.Bugs.Count,
                    "exactly one next spawn is replicated after resuming");
                var rinse = match.Actors[1];
                var soap = match.Actors[2];
                var sealer = match.Actors[3];
                var dormant = match.Portals.Single(p => !p.Active);
                soap.Teleport(dormant.Position);
                Require(!match.BeginChannel(soap, dormant) && soap.Energy == 100, "soap cannot pause an inactive portal");
                rinse.Teleport(producing.Position);
                soap.Teleport(producing.Position);
                sealer.Teleport(producing.Position);
                Require(match.BeginChannel(rinse, producing) && !match.BeginChannel(soap, producing) &&
                    rinse.Energy == 80 && soap.Energy == 100, "rinse pauses and soap cannot stack on the same portal");
                dormant.Active = true;
                soap.Teleport(dormant.Position);
                Require(match.BeginChannel(soap, dormant) && soap.Energy == 80 && !dormant.Producing,
                    "soap can independently pause a second producing portal");
                Require(match.BeginChannel(sealer, producing), "bleach can start a seal while paused");
                for (int i = 0; i < 62; i++) Frame();
                Require(producing.Sealed && remotePortal.Sealed && producing.PauseRemaining == 0 &&
                    remotePortal.PauseRemaining == 0 && !remotePortal.Producing,
                    "permanent seal clears the temporary pause on both peers");
                for (int i=0; i<match.Grid.Walkable.Length && match.Grid.InfectionRatio < match.TargetRatio; i++) match.Grid.Infect(i);
                Frame();
                Wait(() => peer.RoundOver, "round result");
                Require(peer.VirusWon && match.RoundOver && match.VirusWon, "same victory on both screens");
                host.ReturnToLobby();
                Wait(() => client.Stage == LanStage.Lobby, "return after result");
                host.Configure(4, 4);
                client.Prefer(3);
                Wait(() => client.Portals == 4 && client.Players[3].Id == client.Me, "guest picks bleach");
                host.StartGame();
                Wait(() => client.Stage == LanStage.Game, "bleach match");
                match.BotsEnabled = false;
                var bleach = match.Actors[3];
                var victim = match.Selected;
                var replica = peer.Actors.Last();
                var originalBase = victim.Spawn;
                void CastBleach()
                {
                    bleach.Teleport(start);
                    victim.Teleport(start + Vector3.right * 3);
                    Frame();
                    Frame(new ManorInput { Yaw = 90, Keys = ActionKey.Skill });
                }
                void SuppressWithBleach()
                {
                    CastBleach();
                    Require(!victim.Alive && !replica.Alive &&
                        !victim.Invulnerable && !replica.Invulnerable &&
                        Mathf.Abs(victim.RespawnRemaining - match.Settings.respawnSeconds) < .1f &&
                        victim.RespawnRemaining == replica.RespawnRemaining && peer.HitMarkerRemaining > 0 &&
                        peer.HitMarkerSuppressed && match.HitMarkerRemaining == 0,
                        "one bleach Q suppresses the host and only the guest receives the finishing marker");
                }
                void AwaitReturn()
                {
                    int limit = Mathf.CeilToInt(match.Settings.respawnSeconds / .05f) + 2;
                    for (int i = 0; i < limit && !victim.Alive; i++) Frame();
                    Require(victim.Alive && replica.Alive && victim.Hits == 0 && replica.Hits == 0 &&
                        Vector3.Distance(victim.transform.position, replica.transform.position) < .01f,
                        "respawn pose and cleared hit count agree on host and guest");
                    Require(victim.Invulnerable && replica.Invulnerable &&
                        victim.InvulnerableRemaining == 10f && replica.InvulnerableRemaining == 10f,
                        "host and guest start ten seconds of virus protection at respawn");
                }
                Require(!victim.Invulnerable && !replica.Invulnerable, "initial spawn has no virus protection");
                SuppressWithBleach();
                // Change the pool during the countdown so a destination cached on hit cannot pass.
                var closed = match.Portals.Single(p => p.Active);
                closed.Active = false;
                closed.Sealed = true;
                for (int i = 0; i < 580; i++) Frame();
                Require(!victim.Alive && victim.RespawnRemaining > 0 && victim.RespawnRemaining <= 1,
                    "bleach suppression lasts through the first 29 seconds");
                var candidates = match.Portals.Where(p => !p.Sealed && p.Position != originalBase).Take(2).ToArray();
                foreach (var p in candidates) p.Active = true;
                AwaitReturn();
                Require(candidates.Any(p => Vector3.Distance(victim.transform.position, p.Position) < .01f) &&
                    victim.Spawn == originalBase, "bleach respawn uses a currently open portal and preserves the base");
                CastBleach();
                Require(bleach.SkillRemaining > 0 && peer.Selected.SkillRemaining > 0 &&
                    victim.Alive && replica.Alive && victim.Hits == 0 && replica.Hits == 0 &&
                    match.HitMarkerRemaining == 0 && peer.HitMarkerRemaining == 0,
                    "guest bleach Q against a protected virus gives no damage, suppression or hit marker");
                // CastBleach advanced two 50 ms frames. Stop at the final protected frame.
                for (int i = 2; i < 199; i++) Frame();
                Require(victim.Invulnerable && replica.Invulnerable &&
                    Mathf.Abs(victim.InvulnerableRemaining - .05f) < .001f &&
                    victim.InvulnerableRemaining == replica.InvulnerableRemaining,
                    "both peers still see protection at 9.95 seconds");
                Frame();
                Require(!victim.Invulnerable && !replica.Invulnerable &&
                    victim.InvulnerableRemaining == 0 && replica.InvulnerableRemaining == 0,
                    "virus protection expires on both peers at ten seconds");
                SuppressWithBleach();
                foreach (var p in candidates) { p.Active = false; p.Sealed = true; }
                AwaitReturn();
                Require(Vector3.Distance(victim.transform.position, originalBase) < .01f,
                    "bleach respawn falls back to base when only sealed or inactive portals remain");

                // Reverse the roles to check the guest's local prediction during spectating.
                victim.Bombs = 1;
                victim.Teleport(start + Vector3.right * 3);
                bleach.Teleport(start);
                Frame();
                var downAt = bleach.transform.position;
                Frame(local: bomb);
                for (int i = 0; i < 10 && bleach.Alive; i++) Frame();
                Require(!match.Spectating && peer.Spectating && peer.Selected == peer.Actors[3] &&
                    !bleach.Alive && bleach.RespawnRemaining == peer.Selected.RespawnRemaining,
                    "direct hit puts the guest into spectator mode without changing seats");
                Frame(new ManorInput { Z = 1, Yaw = 90, Keys = ActionKey.Skill | ActionKey.Jump });
                Require(victim.Alive && bleach.SkillRemaining == 0 && !bleach.Airborne && !peer.Selected.Airborne &&
                    Vector3.Distance(bleach.transform.position, downAt) < .01f &&
                    Vector3.Distance(peer.Selected.transform.position, downAt) < .01f,
                    $"spectator cannot move, jump or use bleach on either peer (alive={victim.Alive}, jump={bleach.Airborne}/{peer.Selected.Airborne}, from={downAt:F4}, now={bleach.transform.position:F4}/{peer.Selected.transform.position:F4})");
                for (int i = 0; i < 580; i++) Frame();
                Require(peer.Spectating && !bleach.Alive && bleach.RespawnRemaining <= 1f,
                    "the guest is still spectating after 29 seconds");
                for (int i = 0; i < 22 && !bleach.Alive; i++) Frame();
                Require(bleach.Alive && peer.Selected.Alive && !peer.Spectating &&
                    !bleach.Invulnerable && !peer.Selected.Invulnerable &&
                    Vector3.Distance(bleach.transform.position, downAt) < .01f &&
                    Vector3.Distance(peer.Selected.transform.position, downAt) < .01f,
                    "guest returns to the impact position on both peers after 30 seconds");
                host.ReturnToLobby();
                Wait(() => client.Stage == LanStage.Lobby, "return after bleach respawns");
                client.Prefer(4);
                Wait(() => host.Players.Count(s => s.Role == 4 && s.Id >= 0) == 2, "both request virus");
                Require(host.Players.Count == 6 && host.Players.Count(s => s.Id < 0 && s.Role < 4) == 4,
                    "two virus players get four fairy bots");
                host.Prefer(-1);
                client.Prefer(-1);
                host.Configure(3, 5);
                Wait(() => client.Players.Count == 5 && client.Players.All(s => s.Preference == -1) &&
                    client.Portals == 3, "return to automatic assignments");
                host.StartGame();
                Wait(() => client.Stage == LanStage.Game, "full LAN bot match");
                for (int step = 0; step < 3700 && !match.RoundOver; step++) Frame();
                Require(peer.RoundOver && match.RoundOver && peer.VirusWon == match.VirusWon &&
                    peer.RemovedBugs == match.RemovedBugs && peer.CleanedCells == match.CleanedCells &&
                    peer.Grid.InfectionLevel.SequenceEqual(match.Grid.InfectionLevel) &&
                    peer.Bugs.Select(b => b.Id).SequenceEqual(match.Bugs.Select(b => b.Id)),
                    $"complete two-player round with three active bots, {match.Elapsed:0.0}s, {match.RemovedBugs} removals");
                host.ReturnToLobby();
                Wait(() => client.Stage == LanStage.Lobby, "return after bot game");
                for (int n=3; n<=10; n++)
                {
                    var guest = n == 3 ? late : MakeClient();
                    guest.Lan.Join("참가자" + n, "127.0.0.1");
                    Wait(() => games.All(g => g.Lan.Humans == n), "add player " + n);
                    Require(host.Players.Count <= 10 && host.Players.Count(x => x.Id >= 0) == n &&
                        host.Players.Count(x => x.Role == 4) == (n >= 8 ? 2 : 1), "roster at " + n + " humans");
                }
                var extra = MakeClient();
                extra.Lan.Join("초과", "127.0.0.1");
                Wait(() => extra.Lan.Stage == LanStage.Home, "full room");
                Require(extra.Lan.Status.Contains("10") && host.Humans == 10, "eleventh connection refused at capacity");
                host.StartGame();
                Wait(() => games.Take(10).All(g => g.Lan.Stage == LanStage.Game), "ten clients start", 10);
                host.Step(.05f, default);
                Wait(() => games.Take(10).All(g => g.Elapsed > 0), "ten clients receive state");
                Require(games.Take(10).Select(g => g.Actors.IndexOf(g.Selected)).Distinct().Count() == 10 &&
                    games.Take(10).All(g => g.Actors.All(a => a.Human)), "10 distinct controlled seats, 8 vs 2, no bots");
                ManorInput Jump(int id) => new ManorInput { Yaw = 15 + 30 * id, Keys = ActionKey.Jump };
                foreach (var game in games.Skip(1).Take(9)) game.Lan.Step(.05f, Jump(game.Lan.Me));
                Wait(() => host.Players.All(p => p.Id == 0 || p.Sequence == 1), "all nine clients send inputs");
                host.Step(.05f, Jump(0));
                Wait(() => games.Take(10).All(g => g.Elapsed == match.Elapsed), "ten jump snapshots");
                Require(match.Actors.Select((a, i) => a.Airborne && Mathf.Abs(Mathf.DeltaAngle(
                    a.transform.eulerAngles.y, Jump(host.Players[i].Id).Yaw)) < .1f).All(ok => ok) &&
                    games.Take(10).All(g => g.Selected.Airborne), "all ten simultaneous jumps and their distinct directions");
                int slot = late.Actors.IndexOf(late.Selected);
                late.Lan.Leave();
                Wait(() => host.Humans == 9 && client.Humans == 9, "guest leaves");
                Require(!match.Actors[slot].Human && client.Players[slot].Id < 0 &&
                    host.Players.Count == 10, "disconnected seat replaced with bot without resetting game");
                host.Leave();
                Wait(() => games.All(g => g.Lan.Stage == LanStage.Home), "host quits");
                Require(client.Status.Length > 0, "host quit returns remaining guests home");
                for (var role = 0; role <= 4; role++)
                {
                    host.Solo(role);
                    Require(host.Stage == LanStage.Solo && match.Running && !match.MenuOpen &&
                        (match.Selected.IsVirus ? 4 : match.Selected.Role) == role, "solo starts in chosen role " + role);
                    host.Leave();
                }
                Results.AppendLine("MVP_LAN_OK");
            }
            finally
            {
                foreach (var g in games) g.Lan.Dispose();
            }
        }
    }
}
