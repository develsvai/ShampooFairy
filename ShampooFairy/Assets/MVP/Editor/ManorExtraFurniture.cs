using UnityEngine;

namespace ShampooFairy.Mvp.Editor
{
    public static partial class MvpBuilder
    {
        // Same origin and facing as FairyFurniture. The layout builder places the root
        // and adds one box for the whole model, including any decorative accessories.
        static GameObject ExtraFurniture(string type)
        {
            const string wood = "A46D51", honey = "CF9060", brass = "FFCB69";
            const string dark = "55455C", linen = "FFF4D6", glass = "9ACCCC";
            const string coral = "F58B79", mint = "58BFAF", glint = "F8FFFF";
            Transform model;
            switch (type)
            {
                case "standing_lamp": model = Group("StandingLamp", decor); Lamp(); break;
                case "tv_nightstand": model = Group("TvNightstand", decor); Television(); break;
                case "dresser": model = Group("Dresser", decor); Drawers(); break;
                case "makeup_vanity": model = Group("MakeupVanity", decor); Vanity(); break;
                case "clothes_rack": model = Group("ClothesRack", decor); Rack(); break;
                case "full_length_mirror": model = Group("FullLengthMirror", decor); Mirror(); break;
                default: return null;
            }
            return model.gameObject;

            Transform Part(string name, string color, float x, float y, float z,
                float w, float h, float d, PrimitiveType shape = PrimitiveType.Cube) =>
                Shape(name, model, new Vector3(x, y, z),
                    new Vector3(w, shape == PrimitiveType.Cylinder ? h / 2 : h, d), color, false, shape);

            void Knob(float x, float y, float z) =>
                Part("Brass knob", brass, x, y, z, .135f, .135f, .13f, PrimitiveType.Sphere);

            void Reflection(float x, float y, float z, float length) =>
                Part("Reflection", glint, x, y, z, .065f, length, .012f).localRotation =
                    Quaternion.Euler(0, 0, -32);

            void Lamp()
            {
                void Round(string name, string tint, float y, float w, float h) =>
                    Part(name, tint, 0, y, 0, w, h, w, PrimitiveType.Cylinder);
                Round("Foot", wood, .065f, .66f, .13f);
                Round("Brass step", brass, .16f, .4f, .06f);
                Round("Stem", dark, .92f, .075f, 1.5f);
                Round("Socket", brass, 1.59f, .19f, .14f);
                var shade = Part("Shade", "FFF8CE", 0, 1.94f, 0, .82f, .57f, .82f, PrimitiveType.Cylinder);
                shade.GetComponent<Renderer>().sharedMaterial = Mat("FFF8CE", "Warm opal");
                Round("Bottom piping", coral, 1.665f, .85f, .065f);
                Round("Top piping", coral, 2.22f, .85f, .06f);
                Part("Pull cord", wood, .23f, 1.48f, -.13f, .02f, .36f, .02f);
                Knob(.23f, 1.3f, -.13f);
            }

            void Television()
            {
                Part("Plinth", wood, 0, .08f, 0, 2.6f, .16f, .76f);
                Part("Console", dark, 0, .45f, 0, 2.94f, .58f, .77f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Door", honey, side * 1.01f, .45f, -.4f, .9f, .56f, .08f);
                    Part("Pull", brass, side * .71f, .45f, -.465f, .18f, .06f, .05f);
                }
                Part("Receiver", "95BACA", 0, .34f, -.4f, .89f, .17f, .08f);
                Part("Display", "8BE9EB", -.16f, .34f, -.45f, .33f, .055f, .025f);
                Part("Counter", honey, 0, .8f, 0, 3.1f, .12f, 1);
                Part("Stand", dark, 0, .97f, 0, .45f, .22f, .24f);
                Part("Bezel", dark, 0, 1.72f, 0, 2.46f, 1.36f, .23f);
                Part("Screen", "7078B2", 0, 1.745f, -.12f, 2.23f, 1.11f, .04f);
                Reflection(-.78f, 1.88f, -.144f, .7f);
                Reflection(-.55f, 1.94f, -.144f, .47f);
                Part("Power light", mint, 1.03f, 1.107f, -.12f, .07f, .03f, .025f);
            }

            void Drawers()
            {
                Part("Plinth", wood, 0, .1f, 0, 2.34f, .2f, .92f);
                Part("Chest", wood, 0, .95f, 0, 2.56f, 1.5f, .86f);
                Part("Counter", honey, 0, 1.775f, 0, 2.7f, .15f, 1.17f);
                for (int i = 0; i < 3; i++)
                {
                    float y = .48f + i * .47f;
                    Part("Drawer", i == 2 ? linen : mint, 0, y, -.46f, 2.36f, .413f, .08f);
                    Knob(-.76f, y, -.515f);
                    Knob(.76f, y, -.515f);
                }
            }

            void Vanity()
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * .92f;
                    Part("Pedestal", honey, x, .54f, 0, .55f, 1.08f, .94f);
                    Part("Panel", linen, x, .55f, -.48f, .44f, .82f, .07f);
                    Knob(x, .8f, -.53f);
                }
                Part("Counter", coral, 0, 1.15f, 0, 2.6f, .14f, 1.2f);
                Part("Mirror mount", wood, 0, 1.35f, .34f, .65f, .3f, .15f);
                void Disc(string tint, float d, float z) =>
                    Part("Round mirror", tint, 0, 1.96f, z, d, .1f, d, PrimitiveType.Cylinder)
                        .localRotation = Quaternion.Euler(90, 0, 0);
                Disc(brass, 1.28f, .34f);
                Disc(glass, 1.115f, .3f);
                Reflection(-.17f, 2.07f, .246f, .53f);
                Part("Perfume", mint, .86f, 1.37f, -.12f, .27f, .3f, .25f, PrimitiveType.Sphere);
                Part("Stopper", brass, .86f, 1.55f, -.12f, .11f, .1f, .11f, PrimitiveType.Cylinder);
            }

            void Rack()
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 1.34f;
                    Part("Foot", wood, x, .07f, 0, .22f, .14f, 1.1f);
                    Part("Post", honey, x, 1.47f, 0, .125f, 2.66f, .125f, PrimitiveType.Cylinder);
                }
                Part("Rail", brass, 0, 2.65f, 0, .095f, 2.9f, .095f, PrimitiveType.Cylinder)
                    .localRotation = Quaternion.Euler(0, 0, 90);
                for (int i = -1; i <= 1; i++)
                {
                    float x = i * .8f;
                    string color = i < 0 ? coral : i == 0 ? mint : "AB80D9";
                    Part("Hook", dark, x, 2.51f, 0, .044f, .29f, .044f);
                    Part("Coat", color, x, 1.58f, 0, .57f, 1.52f + .17f * i, .41f);
                    Part("Shoulders", color, x, 2.27f, 0, .79f, .33f, .52f, PrimitiveType.Sphere);
                    Part("Collar", linen, x, 2.31f, -.21f, .24f, .2f, .1f);
                    Part("Button strip", brass, x, 1.68f, -.21f, .039f, 1.11f, .026f);
                }
            }

            void Mirror()
            {
                Part("Foot", wood, 0, .072f, 0, 1.55f, .144f, .7f);
                Part("Frame", honey, 0, 1.55f, 0, 1.23f, 2.5f, .15f);
                Part("Gilt liner", brass, 0, 1.55f, -.07f, 1.11f, 2.38f, .06f);
                Part("Glass", glass, 0, 1.55f, -.1f, 1.03f, 2.3f, .032f);
                Reflection(-.092f, 2.047f, -.12f, 1.04f);
                Reflection(.078f, 2.077f, -.12f, .63f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part("Post", wood, side * .67f, .94f, 0, .13f, 1.61f, .17f);
                    Knob(side * .67f, 1.65f, -.105f);
                }
            }
        }
    }
}
