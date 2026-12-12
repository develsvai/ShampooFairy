using UnityEngine;

namespace ShampooFairy.Mvp
{
    public sealed partial class MvpHud
    {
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
            if (n == "pottedplant")
            {
                Disc(x, y + s * .15f, s * .32f, new Color32(173, 101, 68, 255));
                for (int i = 0; i < 7; i++)
                {
                    float a = i * Mathf.PI * 2 / 7;
                    Disc(x + Mathf.Cos(a) * s * .26f, y + Mathf.Sin(a) * s * .26f, s * .23f,
                        i % 2 == 0 ? new Color32(70, 183, 131, 255) : new Color32(38, 126, 95, 255));
                }
                Disc(x, y, s * .13f, Mint);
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
                Fill(r, new Color32(211, 227, 222, 255), 3);
                if (n == "kitchenstove")
                    for (int i = 0; i < 4; i++) Disc(r.x + r.width * (.28f + .44f * (i % 2)),
                        r.y + r.height * (.28f + .44f * (i / 2)), s * .16f, Ink);
                else
                {
                    Fill(Inset(r, s * .16f), new Color32(99, 164, 182, 255), 5);
                    Fill(new Rect(x - s * .05f, r.y, s * .10f, r.height * .4f), Color.white, 3);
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

        private static Rect Inset(Rect r, float amount) => new Rect(r.x + amount, r.y + amount,
            Mathf.Max(1, r.width - amount * 2), Mathf.Max(1, r.height - amount * 2));
    }
}
