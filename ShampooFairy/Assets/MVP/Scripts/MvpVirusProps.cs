using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpHud
    {
        private static readonly Color OakOutline = new Color32(73, 36, 31, 255);
        private static readonly Color OakFace = new Color32(184, 97, 60, 255);
        private static readonly Color OakTop = new Color32(227, 151, 91, 255);
        private static readonly Color Glaze = new Color32(183, 235, 233, 255);
        private static readonly Color Linen = new Color32(255, 244, 214, 255);
        private static readonly Color Teal = new Color32(88, 191, 175, 255);

        private void DrawVirusProp(FlatProp prop)
        {
            var b = prop.Bounds;
            var r = VirusRect(b.min.x, b.min.z, b.size.x, b.size.z);
            if (!OnScreen(new Rect(r.x, r.y - virusZoom * 2.2f, r.width, r.height + virusZoom * 2.2f))) return;
            if (prop.Rug)
            {
                float radius = prop.Name.Contains("round") ? Mathf.Min(r.width, r.height) / 2 : 3;
                Fill(r, Color.Lerp(prop.Color, Ink, .24f), radius);
                r = Inset(r, virusZoom * .09f);
                Fill(r, prop.Color, radius);
                r = Inset(r, virusZoom * .13f);
                Fill(r, Color.Lerp(prop.Color, Color.white, .20f), radius);
                return;
            }
            Fill(r, new Color(.22f, .12f, .14f, .22f), 4);
            if (prop.Art != null)
            {
                var crop = VirusFurnitureCrop(prop.Art, prop.Direction);
                float h = Mathf.Min(Mathf.Max(r.height, r.width * crop.height / crop.width), r.height + virusZoom * 2.2f);
                DrawCrop(new Rect(r.x, r.yMax - h, r.width, h), VirusArt("furniture/" + prop.Art), crop);
                return;
            }
            // The web pack has no counterparts for these objects. Draw recognizable flat
            // symbols at the original model bounds instead of substituting unrelated furniture.
            float x = r.center.x, y = r.center.y, s = Mathf.Min(r.width, r.height);
            string n = prop.Name;
            if (n == "tablecoffee")
            {
                Fill(r, OakOutline, s * .18f);
                Fill(Inset(r, s * .045f), OakFace, s * .15f);
                var top = Inset(r, s * .045f);
                top.height -= s * .12f;
                Fill(top, OakTop, s * .14f);
                var cup = top.center + (prop.Direction == 2 ? Vector2.up : Vector2.right) * s * .24f;
                Disc(cup.x, cup.y, s * .19f, Glaze);
                Disc(cup.x + s * .1f, cup.y, s * .05f, Color.white);
                Disc(cup.x, cup.y, s * .12f, Color.white);
                Disc(cup.x, cup.y, s * .08f, OakOutline);
            }
            else if (n is "standinglamp" or "dresser" or "tvnightstand" or "makeupvanity" or "fulllengthmirror" or "clothesrack")
            {
                // Like the sprites, tall props rise from the near edge of the shared floor bounds.
                float lift = Mathf.Min(2.2f, b.size.y * .65f) * virusZoom;
                DrawTallProp(new Rect(r.x, r.y - lift, r.width, r.height + lift), n, prop.Direction);
            }
            else if (n == "pottedplant")
            {
                Disc(x, y + s * .13f, s * .36f, OakOutline);
                Disc(x, y + s * .13f, s * .32f, OakFace);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2 / 7;
                    float lx = x + Mathf.Cos(a) * s * .27f, ly = y + (Mathf.Sin(a) * .27f - .09f) * s;
                    Disc(lx, ly, s * .23f, new Color32(29, 94, 69, 255));
                    Disc(lx, ly - s * .015f, s * .20f,
                        i % 2 == 0 ? new Color32(90, 183, 121, 255) : new Color32(53, 147, 100, 255));
                }
                Disc(x, y - s * .09f, s * .16f, new Color32(143, 212, 127, 255));
            }
            else if (n == "toilet" || n == "toiletsquare")
            {
                Fill(r, new Color32(240, 247, 235, 255), s * .35f);
                Fill(new Rect(r.x + s * .16f, r.y + r.height * .32f, r.width - s * .32f, r.height * .52f),
                    new Color32(117, 193, 198, 255), s * .3f);
                Fill(new Rect(r.x, r.y, r.width, r.height * .25f), Color.white, 3);
            }
            else if (n.Contains("washer") || n == "dryer")
            {
                Fill(r, new Color32(211, 235, 237, 255), 4);
                Disc(x, y + s * .06f, s * .35f, Ink);
                Disc(x, y + s * .06f, s * .27f, n == "dryer" ? Gold : new Color32(107, 188, 211, 255));
                Fill(new Rect(r.x + 3, r.y + 3, r.width - 6, Mathf.Max(2, s * .12f)), Slate, 2);
            }
            else if (n == "kitchenstove" || n == "kitchensink")
            {
                float rear = prop.Direction == 1 ? r.yMax : r.yMin;
                float side = prop.Direction == 1 ? -1 : 1;
                Fill(r, Slate, 4);
                Fill(Inset(r, s * .035f), new Color32(223, 232, 220, 255), 3);
                if (n == "kitchenstove")
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float cx = r.x + r.width * (.27f + .46f * (i % 2));
                        float cy = rear + side * r.height * (.33f + .41f * (i / 2));
                        Disc(cx, cy, s * .17f, Ink);
                        Disc(cx, cy, s * .11f, Slate);
                        Disc(cx, cy, s * .045f, Ink);
                        Disc(r.x + r.width * (.2f + .2f * i), rear + side * s * .11f, s * .035f, i == 0 ? Peach : Slate);
                    }
                }
                else
                {
                    Fill(Inset(r, s * .16f), new Color32(99, 164, 182, 255), 5);
                    Fill(Inset(r, s * .23f), Glaze, 4);
                    Disc(x, rear + side * r.height * .65f, s * .055f, Slate);
                    VirusLine(new Vector2(x, rear + side * s * .08f),
                        new Vector2(x, rear + side * r.height * .42f), s * .10f, Color.white);
                }
            }
            else if (n == "books")
            {
                for (int i = 0; i < 3; i++)
                    Fill(new Rect(r.x + r.width * i / 3, r.y + (i % 2) * 3, r.width / 3 - 1, r.height), Accent(i), 2);
            }
            else if (n == "laptop" || n == "televisionmodern")
            {
                Fill(r, Ink, 3);
                Fill(Inset(r, Mathf.Max(2, s * .12f)), new Color32(106, 194, 213, 255), 2);
                Fill(new Rect(r.x, r.yMax - r.height * .22f, r.width, r.height * .22f), Slate, 2);
            }
            else if (n == "coatrackstanding")
            {
                Disc(x, y, s * .28f, Wood2D);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI / 2;
                    VirusLine(new Vector2(x, y), new Vector2(x + Mathf.Cos(a) * s * .48f, y + Mathf.Sin(a) * s * .48f), 3, Wood2D);
                }
            }
            else if (n == "bear")
            {
                Disc(x - s * .26f, y - s * .28f, s * .2f, Gold);
                Disc(x + s * .26f, y - s * .28f, s * .2f, Gold);
                Disc(x, y, s * .42f, Gold);
                Disc(x - s * .14f, y, s * .04f, Ink);
                Disc(x + s * .14f, y, s * .04f, Ink);
            }
            else if (n == "bath bubbles" || n == "lamproundtable")
            {
                Disc(x, y, s * .45f, n == "bath bubbles" ? Mint : Gold);
                Disc(x - s * .12f, y - s * .12f, s * .22f, Color.white);
            }
            else
            {
                Fill(r, prop.Color, 4);
                Fill(Inset(r, Mathf.Max(2, s * .1f)), Color.Lerp(prop.Color, Color.white, .25f), 3);
                Fill(new Rect(x - s * .1f, y, s * .2f, Mathf.Max(2, s * .06f)), Ink, 2);
            }
        }

        private static void DrawTallProp(Rect r, string name, int direction)
        {
            float edge = Mathf.Min(r.width, r.height) * .04f;
            Rect Part(float x, float y, float w, float h) =>
                new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height);

            if (name == "standinglamp")
            {
                Fill(Part(.12f, .83f, .76f, .17f), OakOutline, edge * 3);
                Fill(Part(.16f, .84f, .68f, .11f), OakFace, edge * 3);
                Fill(Part(.43f, .27f, .14f, .62f), OakOutline, edge);
                Fill(Part(.76f, .27f, .04f, .25f), OakOutline, edge);
                Disc(r.x + .78f * r.width, r.y + .52f * r.height, edge * 1.8f, Gold);
                Fill(Part(0, 0, 1, .38f), OakOutline, edge * 4);
                Fill(Inset(Part(0, 0, 1, .38f), edge), Peach, edge * 3);
                Fill(Part(.04f, .08f, .92f, .22f), Linen, edge * 2);
                return;
            }
            if (name == "clothesrack")
            {
                Fill(Part(.03f, .08f, .055f, .92f), OakOutline, edge);
                Fill(Part(.915f, .08f, .055f, .92f), OakOutline, edge);
                Fill(Part(0, .04f, 1, .09f), Gold, edge);
                for (int i = 0; i < 3; i++)
                {
                    float left = .10f + i * .27f;
                    Fill(Part(left + .12f, .09f, .025f, .19f), OakOutline, edge);
                    var coat = Part(left, .22f, .26f, .52f + .06f * i);
                    Fill(coat, OakOutline, edge * 2);
                    Fill(Inset(coat, edge * .6f), i == 0 ? Peach : i == 1 ? Teal : Lilac, edge * 1.5f);
                    Fill(Part(left + .09f, .24f, .08f, .07f), Linen, edge);
                }
                return;
            }

            bool side = direction >= 2, back = direction == 1;
            bool tv = name == "tvnightstand", mirror = name == "fulllengthmirror", vanity = name == "makeupvanity";
            float ledge = mirror ? .89f : tv ? .63f : vanity ? .52f : 0;
            var cabinet = Part(.03f, ledge, .94f, 1 - ledge);
            Fill(cabinet, OakOutline, edge);
            Fill(Inset(cabinet, edge), OakFace, edge);
            if (!mirror && !back)
            {
                int drawers = name == "dresser" ? 3 : 1;
                float height = (1 - ledge) * .80f / drawers;
                for (int i = 0; i < drawers; i++)
                {
                    var drawer = Part(direction == 2 ? .69f : .07f, ledge + .16f * (1 - ledge) + i * height,
                        side ? .24f : .86f, height);
                    Fill(drawer, OakOutline, edge);
                    Fill(Inset(drawer, edge * .58f), i == 0 ? Linen : Teal, edge);
                    Disc(drawer.center.x, drawer.center.y, edge, Gold);
                }
            }
            Fill(Part(0, ledge, 1, .12f * (1 - ledge)), vanity ? Peach : OakTop, edge);
            if (name == "dresser") return;

            // TV, vanity mirror or freestanding glass with the reflective face toward the room.
            var frame = Part(.06f, 0, .88f, ledge);
            float rounding = tv ? edge : frame.width * (vanity ? .5f : .16f);
            Fill(frame, tv ? Ink : vanity ? Gold : OakOutline, rounding);
            if (back)
            {
                Fill(Inset(frame, edge * 1.7f), tv ? Slate : OakFace, rounding * .8f);
                if (tv) for (int i = 0; i < 5; i++) Fill(Part(.32f + .08f * i, .31f, .04f, .12f), Ink, edge);
                return;
            }
            var glass = Inset(frame, edge * 1.6f);
            if (side)
            {
                glass.width *= .57f;
                if (direction == 2) glass.x = frame.xMax - edge * 1.6f - glass.width;
            }
            Fill(glass, tv ? new Color32(112, 120, 178, 255) : Glaze, rounding * .75f);
            VirusLine(glass.min + glass.size * new Vector2(.24f, .58f),
                glass.min + glass.size * new Vector2(.66f, .22f), edge * 1.3f, Color.white);
        }

        private static Rect Inset(Rect r, float amount) => new Rect(r.x + amount, r.y + amount,
            Mathf.Max(1, r.width - amount * 2), Mathf.Max(1, r.height - amount * 2));
    }
}
