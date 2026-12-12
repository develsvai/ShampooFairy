using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpMatch
    {
        internal int BubbleEffectCount => bubbles.Count;
        internal MvpBubbleFx BubbleEffect(int index) => bubbles[index].Fx;
    }

    public sealed partial class MvpHud
    {
        private static void VirusLine(Vector2 from, Vector2 to, float width, Color color)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < .01f) return;
            var matrix = GUI.matrix;
            // Compose in HUD coordinates so lines stay aligned under the HUD's resolution scale.
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(from.x, from.y, 0),
                Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
            Fill(new Rect(0, -width / 2, delta.magnitude, width), color, width / 2);
            GUI.matrix = matrix;
        }

        private static void VirusArc(Vector2 center, float radius, float fraction, Color color, float width = 2)
        {
            int segments = Mathf.CeilToInt(40 * Mathf.Clamp01(fraction));
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / 40 - Mathf.PI / 2;
                float b = Mathf.Min(i + 1, fraction * 40) * Mathf.PI * 2 / 40 - Mathf.PI / 2;
                VirusLine(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius,
                    center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, width, color);
            }
        }

        private static void DrawPropSprite(Sprite sprite, Vector2 anchor, float height, float angle, float opacity = 1)
        {
            float scale = height / sprite.rect.height;
            var rect = new Rect(-sprite.pivot.x * scale, (sprite.pivot.y - sprite.rect.height) * scale,
                sprite.rect.width * scale, height);
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = matrix * Matrix4x4.TRS(anchor, Quaternion.Euler(0, 0, angle), Vector3.one);
            GUI.color = new Color(1, 1, 1, opacity);
            GUI.DrawTexture(rect, sprite.texture);
            GUI.color = color;
            GUI.matrix = matrix;
        }

        private void DrawVirusGesture(MvpActor actor)
        {
            var action = actor.VirusAction;
            var art = match.Art.VirusProps;
            if (action.HoldingBat && !FlatOverview)
            {
                var pos = actor.transform.position;
                var hand = VirusPoint(pos) + new Vector2(.47f, -.41f - pos.y) * virusZoom;
                action.Swing(out float windup, out float sweep);
                // Body rows start at north, while the prop sheet starts facing the viewer.
                int side = (12 - FlatAnimation(actor).Direction) % 8;
                var aim = VirusPoint(action.Target) - hand;
                float angle = Mathf.LerpAngle(19 + 55 * windup,
                    Mathf.Atan2(aim.x, -aim.y) * Mathf.Rad2Deg, sweep);
                DrawPropSprite(art.Bat[side], hand, virusZoom * .93f, angle);
            }
            if (action.Flying)
            {
                var p = action.BallPosition;
                var spot = VirusPoint(p);
                Disc(spot.x, spot.y, .16f * virusZoom, new Color(.12f, .05f, .2f, .38f));
                spot.y -= p.y * virusZoom;
                DrawPropSprite(action.FlyingSprite, spot, .86f * virusZoom, 360 * action.FlightProgress);
            }
            if (action.Splashing)
            {
                float t = action.SplashProgress;
                float scale = (1 - Mathf.Pow(1 - t, 8)) * (action.Thrown ? 1.85f : .86f);
                DrawPropSprite(action.Thrown ? art.Pop : art.Mud, VirusPoint(action.Target),
                    scale * virusZoom, 0, 1 - t * t);
            }
        }

        private void DrawVirusEffects()
        {
            // These are the already-simulated 3D objects, including effects received over LAN.
            // Reading them preserves wall clipping, lifetime, interruptions and pump contacts.
            foreach (var actor in match.Actors)
            {
                if (actor.IsVirus && !match.RoundOver) DrawVirusGesture(actor);
                var water = match.EffectWater(actor);
                if (!actor.Alive || water == null || !water.Visible) continue;
                var source = VirusPoint(water.Origin);
                for (int i = 0; i < water.Contacts.Length; i++)
                {
                    var end = VirusPoint(water.Contacts[i]);
                    VirusLine(source, end, Mathf.Max(1, virusZoom * .06f), new Color(.46f, .87f, 1, .24f));
                    for (int j = 0; j < 3; j++)
                    {
                        float t = Mathf.Repeat(match.Elapsed * 2.4f + i * .137f + j / 3f, 1);
                        var p = Vector2.Lerp(source, end, t);
                        Disc(p.x, p.y, Mathf.Max(1, virusZoom * .035f), new Color(.9f, 1, 1, .8f));
                    }
                    if (i % 3 == 0) Disc(end.x, end.y, virusZoom * .10f, new Color(.8f, .96f, 1, .65f));
                }
            }
            for (int i = 0; i < match.BubbleEffectCount; i++)
            {
                var bubble = match.BubbleEffect(i);
                var pos = bubble.Position;
                var p = VirusPoint(pos);
                if (bubble.WaveSize > 0)
                {
                    VirusArc(p, bubble.WaveSize * virusZoom, 1, Lilac, 3);
                    continue;
                }
                float r = Mathf.Max(4, virusZoom * .22f);
                Disc(p.x, p.y, r, new Color(.14f, .08f, .19f, .35f));
                p.y -= pos.y * virusZoom;
                Disc(p.x, p.y, r + 2, Lilac);
                Disc(p.x, p.y, r, MvpVisuals.Violet);
                Disc(p.x - r * .32f, p.y - r * .32f, r * .32f, Color.white);
            }
            var burst = match.EffectShampoo;
            if (burst != null && burst.Visible)
                foreach (var drop in burst.Drops)
                {
                    var p = VirusPoint(drop.position);
                    float radius = drop.lossyScale.x * virusZoom * .7f;
                    if (radius < .4f) continue;
                    Disc(p.x, p.y, radius, new Color(.55f, .92f, .87f, .85f));
                    Disc(p.x - radius * .2f, p.y - radius * .2f, radius * .65f, new Color(.96f, 1, 1, .9f));
                }
            var beam = match.EffectBeam;
            if (beam && beam.enabled)
            {
                var from = VirusPoint(beam.GetPosition(0));
                var to = VirusPoint(beam.GetPosition(1));
                VirusLine(from, to, Mathf.Max(4, virusZoom * .20f), new Color(.63f, .92f, 1, .3f));
                VirusLine(from, to, Mathf.Max(2, virusZoom * .055f), Color.white);
            }
            foreach (var pulse in match.EffectPulses)
            {
                if (!pulse.root) continue;
                var line = pulse.root.GetComponent<LineRenderer>();
                if (!line || line.positionCount == 0) continue;
                var color = line.sharedMaterial.color;
                color.a *= Mathf.Clamp01((pulse.end - match.Elapsed) / .15f);
                float radius = line.GetPosition(0).magnitude * pulse.root.lossyScale.x * virusZoom;
                VirusArc(VirusPoint(pulse.root.position), radius, 1, color, Mathf.Max(2, virusZoom * .07f));
            }
        }

        private void DrawVirusPortalEffect(MvpMatch.Portal portal, Vector2 p, float size)
        {
            if (portal.Producing)
            {
                VirusArc(p, size * (.35f + .03f * Mathf.Sin(match.Elapsed * 4)), 1, new Color(.76f, .5f, 1, .7f));
                for (int i = 0; i < 6; i++)
                {
                    float a = match.Elapsed * 1.5f + i * Mathf.PI / 3;
                    Disc(p.x + Mathf.Cos(a) * size * .4f, p.y + Mathf.Sin(a) * size * .22f,
                        Mathf.Max(1, size * .025f), Lilac);
                }
            }
            var owner = portal.ReservedBy;
            if (owner != null)
            {
                float duration = owner.IsVirus ? match.Settings.portalChannelSeconds : match.Settings.sealSeconds;
                VirusArc(p, size * .5f, owner.ChannelElapsed / Mathf.Max(.01f, duration), owner.IsVirus ? Lilac : Mint, 4);
            }
            if (portal.Sealed)
            {
                VirusLine(p + new Vector2(-size * .2f, -size * .35f), p + new Vector2(size * .2f, 0), 4, Mint);
                VirusLine(p + new Vector2(size * .2f, -size * .35f), p + new Vector2(-size * .2f, 0), 4, Mint);
            }
            else if (portal.PauseRemaining > 0 && !FlatOverview)
                Center(p.x - 40, p.y + 4, 80, 22, $"{portal.PauseRemaining:0.0}초", 12, Gold);
        }

        private void DrawVirusActorStatus(MvpActor actor, Vector2 p)
        {
            if (!actor.Alive)
            {
                VirusArc(p, virusZoom * .55f, 1, new Color(.8f, .65f, .93f, .45f));
                if (!FlatOverview) Center(p.x - 50, p.y - 34, 100, 24, $"복귀 {actor.RespawnRemaining:0.0}초", 13, Lilac);
                return;
            }
            if (actor.SlowRemaining > 0) VirusArc(p, virusZoom * .56f, 1, new Color(.43f, .8f, 1, .85f), 3);
            if (actor.BoostRemaining > 0)
                for (int i = 0; i < 3; i++)
                {
                    float phase = Mathf.Repeat(match.Elapsed * 1.7f + i / 3f, 1);
                    VirusArc(p, virusZoom * (.3f + .5f * phase), 1, new Color(.5f, 1, .76f, 1 - phase));
                }
            if (actor.BlindRemaining > 0)
                for (int i = 0; i < 5; i++)
                {
                    float a = match.Elapsed * 2 + i * Mathf.PI * .4f;
                    Disc(p.x + Mathf.Cos(a) * virusZoom * .45f, p.y - virusZoom * .7f + Mathf.Sin(a) * virusZoom * .16f,
                        virusZoom * .09f, Color.white);
                }
            if (actor.IsVirus && actor.Hits > 0 && !FlatOverview)
                for (int i = 0; i < match.Settings.virusHitsToSuppress; i++)
                    Disc(p.x + (i - (match.Settings.virusHitsToSuppress - 1) / 2f) * 9, p.y + 12, 3,
                        i < actor.Hits ? Peach : Slate);
        }
    }
}
