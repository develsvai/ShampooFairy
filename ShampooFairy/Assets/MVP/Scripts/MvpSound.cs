using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        internal ManorSound Sound { get; private set; }

        // Compare the same gameplay state after a solo tick, host tick or LAN update.
        // Do not play an action again when the next snapshot repeats it.
        private struct ActorAudio
        {
            public bool Airborne, Alive;
            public int Hits, Seconds, Captures;
            public float Attack, Skill, Boost, CleanseBlock;
            public Portal Channel;
        }

        private enum PortalAudio : byte { Closed, Open, Paused, Sealed }
        private static readonly Cue[] Casts = { Cue.Shampoo, Cue.Rinse, Cue.Soap, Cue.Bleach };
        private readonly ActorAudio[] previousActors = new ActorAudio[10];
        private readonly PortalAudio[] previousPortals = new PortalAudio[60];
        private bool[] pickupUnavailable;
        private MvpActor listener;
        private Vector3 lastPosition;
        private int latestBug, lastSecond, step;
        private float stride;
        private bool listening, resultPlayed, mapOpen, menu;

        private void ResetRoundSound()
        {
            Sound.StopRound();
            listening = resultPlayed = false;
            listener = null;
            step = latestBug = 0;
            stride = 0;
            System.Array.Clear(previousPortals, 0, previousPortals.Length);
        }

        private float Nearby(Vector3 position, float range, out float pan)
        {
            var viewer = Viewer ?? Selected;
            var offset = MvpActor.Flat(position - viewer.transform.position);
            pan = Mathf.Clamp((FlatView ? offset.x : Vector3.Dot(offset, viewer.transform.right)) / 6f, -.78f, .78f);
            return Mathf.Clamp01(1 - offset.sqrMagnitude / (range * range));
        }

        private void LateUpdate() => UpdateSound(Time.unscaledDeltaTime);

        internal void UpdateSound(float dt)
        {
            bool game = Running && Selected != null && (Lan == null || Multiplayer || Lan.Stage == LanStage.Solo);
            if (!game)
            {
                if (listening) ResetRoundSound();
                Sound.Mix(false, false, dt);
                return;
            }
            bool start = !listening;
            bool changed = listener != Selected;
            if (start)
            {
                listening = true;
                pickupUnavailable = new bool[Pickups.Count];
                Sound.Play(Cue.Start, .33f);
            }
            else if (changed || Overview != mapOpen || menu != MenuOpen)
                Sound.Play(Cue.Switch, .27f);
            mapOpen = Overview;
            menu = MenuOpen;
            listener = Selected;

            bool paused = (MenuOpen && !Multiplayer) || RoundOver;
            bool pump = !paused && !MenuOpen && !Overview && Spraying;
            Sound.Mix(pump, MenuOpen || RoundOver, dt);
            if (RoundOver && !resultPlayed)
            {
                resultPlayed = true;
                Sound.Play(Selected.IsVirus == VirusWon ? Cue.Win : Cue.Lose, .49f);
            }
            if (paused) { Sound.NearbySpray(0, 0); return; }

            int seconds = Mathf.CeilToInt(TimeLeft);
            if (!Practice && !start && seconds < lastSecond && seconds <= 5)
                Sound.Play(Cue.Tick, .31f, 1.1f + (5 - seconds) * .09f);
            lastSecond = seconds;
            Footsteps(changed);
            float water = 0, side = 0;
            for (int i = 0; i < Actors.Count; i++)
            {
                ActorSound(i, start);
                var actor = Actors[i];
                if (actor == Selected || !actor.Pump.Spraying) continue;
                float gain = Nearby(actor.transform.position, 9, out float pan);
                if (gain > water) { water = gain; side = pan; }
            }
            Sound.NearbySpray(.15f * water, side);
            WorldSound(start);
        }

        private void Footsteps(bool changed)
        {
            var here = Selected.transform.position;
            float distance = MvpActor.Flat(here - lastPosition).magnitude;
            lastPosition = here;
            if (changed || distance > 2 || Selected.Airborne || !Selected.Alive || Selected.Channeling || Overview)
            {
                stride = 0;
                return;
            }
            stride += distance;
            float interval = Selected.IsVirus ? 2.45f : 1.85f;
            if (stride < interval) return;
            stride -= interval;
            bool left = ++step % 2 == 0;
            Sound.Play(left ? Cue.StepA : Cue.StepB, .116f, Selected.IsVirus ? .84f : 1.12f, left ? -.09f : .09f);
        }

        private void ActorSound(int i, bool start)
        {
            var actor = Actors[i];
            bool local = actor == Selected;
            bool airborne = !local && Multiplayer && !Lan.IsHost ? actorStates[i].Airborne : actor.Airborne;
            int seconds = actor.Channeling ?
                Mathf.CeilToInt((actor.IsVirus ? Settings.portalChannelSeconds : Settings.sealSeconds) - actor.ChannelElapsed) : 0;
            var old = previousActors[i];
            previousActors[i] = new ActorAudio
            {
                Airborne = airborne, Alive = actor.Alive, Hits = actor.Hits, Skill = actor.SkillRemaining,
                CleanseBlock = actor.CleanseBlockedRemaining,
                Captures = actor.CapturedBugs, Attack = actor.AttackRemaining, Boost = actor.BoostRemaining, Channel = actor.Channel, Seconds = seconds
            };
            if (start) return;
            float pan = 0;
            float gain = local ? 1 : .38f * Nearby(actor.transform.position, 12, out pan);
            if (gain < .01f) return;
            if (actor.Alive != old.Alive)
            {
                if (local || actor.Alive) Sound.Play(actor.Alive ? Cue.Return : Cue.Down, gain * .55f, pan: pan);
                return;
            }
            if (!actor.Alive) return;
            if (local && (actor.Hits > old.Hits || actor.CleanseBlockedRemaining > old.CleanseBlock)) Sound.Play(Cue.Hurt, .53f);
            if (local && actor.BoostRemaining > old.Boost && actor.SkillRemaining <= old.Skill)
                Sound.Play(Cue.Boost, .26f);
            if (airborne != old.Airborne)
                Sound.Play(airborne ? Cue.Jump : Cue.Land, gain * (airborne ? .34f : .28f), pan: pan);
            if (actor.IsVirus && actor.CapturedBugs != old.Captures)
                Sound.Play(actor.CapturedBugs == 0 ? Cue.Pickup : Cue.Pop, gain * .54f, pan: pan);
            if (!actor.IsVirus && actor.AttackRemaining > old.Attack)
                Sound.Play(Cue.Pop, gain * .54f, pan: pan);
            if (!actor.IsVirus && actor.SkillRemaining > old.Skill)
                Sound.Play(Casts[actor.Role], gain * .49f, pan: pan);
            if (actor.Channel != null && old.Channel != actor.Channel)
                Sound.Play(actor.IsVirus && actor.SkillRemaining > old.Skill ? Cue.Create : Cue.Channel,
                    gain * .42f, pan: pan);
            else if (local && seconds > 0 && seconds < old.Seconds)
                Sound.Play(Cue.Tick, .23f, 1.32f - .05f * seconds);
        }

        private void WorldSound(bool start)
        {
            for (int i = 0; i < Portals.Count; i++)
            {
                var p = Portals[i];
                var state = p.Sealed ? PortalAudio.Sealed : p.PauseRemaining > 0 ? PortalAudio.Paused :
                    p.Active ? PortalAudio.Open : PortalAudio.Closed;
                var old = previousPortals[i];
                previousPortals[i] = state;
                if (start || old == state || state == PortalAudio.Closed) continue;
                var cue = p.Sealed ? Cue.Seal : p.Producing ? Cue.Open : Cue.Pause;
                float gain = Nearby(p.Position, 19, out float pan);
                Sound.Play(cue, .53f * gain, old == PortalAudio.Paused && p.Producing ? 1.24f : 1, pan);
            }
            for (int i = 0; i < Pickups.Count; i++)
            {
                var item = Pickups[i];
                bool used = item.Remaining > 0;
                bool collected = used && !pickupUnavailable[i];
                pickupUnavailable[i] = used;
                if (start || !collected || MvpActor.Flat(item.Position - Selected.transform.position).sqrMagnitude > 2.56f) continue;
                Sound.Play(item.Virus == Selected.IsVirus ? Cue.Pickup : Cue.Steal, .4f);
            }
            foreach (var bug in Bugs)
            {
                bool spawn = bug.Id > latestBug;
                bool spread = bug.InfectClock < bug.LastSoundClock;
                latestBug = Mathf.Max(latestBug, bug.Id);
                bug.LastSoundClock = bug.InfectClock;
                if (start || (!spawn && !spread)) continue;
                float gain = Nearby(bug.Position, spawn ? 10 : 5, out float pan);
                Sound.Play(spawn ? Cue.Spawn : Cue.Infect, gain * (spawn ? .26f : .115f),
                    .93f + (bug.Id % 5) * .04f, pan, .48f);
            }
        }
    }
}
