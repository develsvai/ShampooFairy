using UnityEngine;

namespace ShampooFairy.Mvp
{
    // Keep the pivots at the grip, the centre of the ball and the base of each splash.
    internal sealed class VirusArtwork
    {
        internal readonly Sprite[] Bat = new Sprite[8], Bomb = new Sprite[8];
        internal readonly Sprite Mud = Load("Mud", .08f), Pop = Load("Pop", .18f);

        internal VirusArtwork()
        {
            for (int i = 0; i < 8; i++)
            {
                Bat[i] = Load("Bat" + i, .185f);
                Bomb[i] = Load("Bomb" + i, .335f);
            }
        }

        private static Sprite Load(string key, float pivot)
        {
            var image = Resources.Load<Texture2D>("VirusFX/" + key);
            var sprite = Sprite.Create(image, new Rect(0, 0, image.width, image.height),
                new Vector2(.5f, pivot), image.height, 0, SpriteMeshType.FullRect);
            sprite.name = key;
            return sprite;
        }

        internal void Dispose()
        {
            foreach (var s in Bat) Object.Destroy(s);
            foreach (var s in Bomb) Object.Destroy(s);
            Object.Destroy(Mud);
            Object.Destroy(Pop);
        }
    }

    // One reusable set per virus. Only the host chooses the point of contact.
    internal sealed class MvpVirusAction
    {
        private const float Strike = .19f, Release = .14f, SplashLife = .53f;
        private readonly MvpActor actor;
        private readonly VirusArtwork art;
        private readonly SpriteRenderer bat, ball, splash;
        private readonly Transform debris;
        private readonly Transform[] drops = new Transform[22];
        private readonly Renderer[] surfaces = new Renderer[22];
        private readonly Material mud, grape, pink;
        private Vector3 origin;
        private float age, contact, rise;

        internal Vector3 Origin => origin;
        internal Vector3 Target { get; private set; }
        internal bool Thrown { get; private set; }
        internal bool Busy { get; private set; }
        internal bool HoldingBat => actor.Alive && !actor.Channeling && !(Busy && Thrown && age < Release + .16f);
        internal bool Flying => Busy && Thrown && age < contact;
        internal bool Splashing => Busy && age >= contact;
        internal float SplashProgress => (age - contact) / SplashLife;
        internal float FlightProgress => Mathf.InverseLerp(Release, contact, age);
        internal Sprite FlyingSprite => art.Bomb[Mathf.RoundToInt(FlightProgress * 8) % 8];
        internal Vector3 BallPosition => age < Release
            ? Vector3.Lerp(actor.transform.TransformPoint(.215f, .39f, .345f), origin, age / Release)
            : Flight(FlightProgress);

        // The flat and first-person views read the same animation clock, even across a Tab switch.
        internal void Swing(out float windup, out float sweep)
        {
            windup = sweep = 0;
            if (!Busy || Thrown) return;
            float recover = 1 - Mathf.SmoothStep(0, 1, (age - Strike - .04f) / .27f);
            sweep = Mathf.SmoothStep(0, 1, (age - .09f) / .14f) * recover;
            windup = Mathf.SmoothStep(0, 1, age / .09f) * (1 - sweep) * recover;
        }

        internal MvpVirusAction(MvpActor owner, Transform root, MvpVisuals visuals)
        {
            actor = owner;
            art = visuals.VirusProps;
            bat = MakeSprite(root, "Virus bat");
            ball = MakeSprite(root, "Flying slime");
            splash = MakeSprite(root, "Virus splash");
            debris = new GameObject("Slime droplets").transform;
            debris.SetParent(root, false);
            debris.gameObject.SetActive(false);
            mud = visuals.Mat(new Color(.58f,.22f,.12f));
            grape = visuals.Mat(new Color(.48f,.045f,.64f));
            pink = visuals.Mat(new Color(1f,.19f,.75f));
            for (int i = 0; i < drops.Length; i++)
            {
                drops[i] = visuals.Bubble(debris, 0);
                surfaces[i] = drops[i].GetComponent<Renderer>();
            }
        }

        private static SpriteRenderer MakeSprite(Transform parent, string name)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.enabled = false;
            return renderer;
        }

        internal void Play(bool thrown, Vector3 start, Vector3 target)
        {
            Busy = true;
            Thrown = thrown;
            age = 0;
            Target = target;
            origin = start;
            float distance = Vector3.Distance(Target, origin);
            contact = thrown ? Release + .23f + distance * .105f : Strike;
            rise = Mathf.Min(.88f, .17f + .14f * distance);
            for (int i = 0; i < drops.Length; i++)
                surfaces[i].sharedMaterial = thrown ? (i % 2 == 0 ? grape : pink) : mud;
        }

        // Return true exactly once, even if the frame spans the instant of impact.
        internal bool Tick(float dt)
        {
            if (!Busy) return false;
            bool flying = age < contact;
            age += dt;
            if (age >= contact + SplashLife) Busy = false;
            return flying && age >= contact;
        }

        internal void Draw(Camera camera, bool local, bool visible, float clock)
        {
            var view = camera.transform;
            bat.enabled = visible && HoldingBat;
            ball.enabled = visible && Flying;
            splash.enabled = visible && Splashing;
            bool trail = ball.enabled && age > Release;
            if (debris.gameObject.activeSelf != (splash.enabled || trail))
                debris.gameObject.SetActive(splash.enabled || trail);
            if (!visible) return;
            if (bat.enabled) DrawBat(camera, local, clock);
            if (ball.enabled)
            {
                float t = FlightProgress;
                var p = BallPosition;
                ball.sprite = FlyingSprite;
                ball.transform.SetPositionAndRotation(p, view.rotation * Quaternion.Euler(0, 0, -t * 360));
                ball.transform.localScale = Vector3.one * .30f;
                if (trail)
                {
                    // Beads lag behind the spinning prop along its world-space arc.
                    for (int i = 0; i < drops.Length; i++)
                    {
                        float lag = (i + 1f) / drops.Length;
                        float u = t - .24f * lag;
                        var offset = new Vector3(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f), 0);
                        drops[i].position = Flight(Mathf.Max(0, u)) + offset * (.085f * lag);
                        // Don't draw foreground beads over the cat's eyes when looking along the arc.
                        Vector3 toBall = p - view.position;
                        float separation = Vector3.Cross((drops[i].position - view.position).normalized, toBall).magnitude;
                        float clear = Mathf.SmoothStep(0, 1, (separation - .09f) / .06f);
                        drops[i].localScale = Vector3.one * (.045f * (1 - lag) * clear * Mathf.SmoothStep(0, 1, u * 8));
                    }
                }
            }
            if (splash.enabled) DrawSplash(view, SplashProgress);
        }

        private Vector3 Flight(float t) =>
            Vector3.Lerp(origin, Target, t) + Vector3.up * (4 * rise * t * (1 - t));

        private void DrawBat(Camera camera, bool local, float clock)
        {
            var view = camera.transform;
            Swing(out float windup, out float sweep);
            float bob = Mathf.Sin(clock * 5.2f);
            Vector3 grip;
            float length, angle;
            int side;
            if (local)
            {
                // A camera-relative grip avoids walls and leaves the reticle free at rest.
                length = .046f;
                grip = camera.ViewportToWorldPoint(new Vector3(.82f + .035f * windup - .40f * sweep,
                    .16f + .008f * bob + .14f * windup + .045f * sweep, .082f));
                angle = 19 - 55 * windup + 65 * sweep;
                side = 4 + Mathf.RoundToInt(2 * (sweep - windup));
            }
            else
            {
                var hand = actor.transform;
                float yaw = Vector3.SignedAngle(hand.forward, MvpActor.Flat(view.position - hand.position), Vector3.up);
                side = Mathf.RoundToInt(yaw / 45f);
                grip = hand.TransformPoint(.235f - sweep * .16f, .29f + .009f * bob + windup * .1f, .16f + sweep * .16f);
                // Project the grip-to-tip axis so the side view follows the downswing too.
                var axis = hand.TransformDirection(.33f - .88f * sweep, 1 - 1.27f * sweep,
                    .48f - 1.15f * windup + .38f * sweep).normalized;
                var screen = view.InverseTransformDirection(axis);
                angle = -Mathf.Atan2(screen.x, screen.y) * Mathf.Rad2Deg;
                length = .38f * Mathf.Sqrt(1 - .6f * screen.z * screen.z);
            }
            bat.sprite = art.Bat[(side + 8) % 8];
            bat.transform.SetPositionAndRotation(grip, view.rotation * Quaternion.Euler(0, 0, angle + 2 * bob));
            bat.transform.localScale = Vector3.one * length;
        }

        private void DrawSplash(Transform view, float t)
        {
            // A quick crown followed by a wider, sinking splash and independently falling drops.
            float distance = Vector3.Distance(view.position, Target);
            float size = Mathf.Min(Thrown ? 1.86f : .79f, .62f * distance);
            float spread = 1 - Mathf.Pow(1 - t, 8);
            float collapse = Mathf.SmoothStep(0, 1, (t - .26f) / .74f);
            float height = Thrown ? 1 + .15f * collapse : 1 - .89f * collapse;
            splash.sprite = Thrown ? art.Pop : art.Mud;
            splash.color = new Color(1, 1, 1, 1 - collapse * collapse);
            var position = Target + Vector3.up * (Thrown ? .14f * size * t : 0);
            splash.transform.SetPositionAndRotation(position, view.rotation);
            splash.transform.localScale = new Vector3(1 + .16f * collapse, height, 1) * (size * (.22f + .78f * spread));

            // Ballistic trajectories in world space. The little blobs settle at floor height.
            float radius = size * (Thrown ? .78f : 1.22f);
            for (int i = 0; i < drops.Length; i++)
            {
                float u = Mathf.Clamp01(t * (1 + (i % 5) * .16f));
                float angle = i * 2.4f;
                float arc = 4 * u * (1 - u);
                var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float reach = radius * (.45f + .55f * ((i * 17) % 29) / 29);
                float lift = size * (.2f + .68f * ((i * 7) % 19) / 19);
                var droplet = drops[i];
                droplet.position = Target + radial * (reach * u) + Vector3.up * (arc * lift);
                droplet.rotation = Quaternion.LookRotation(radial * reach + Vector3.up * (4 * lift * (1 - 2 * u)));
                float width = size * (.025f + .012f * (i % 4)) * Mathf.Sqrt(arc);
                droplet.localScale = new Vector3(1, 1, 1.6f) * width;
            }
        }
    }
}
