using UnityEngine;

namespace SnakePuzzle.View
{
    public enum WallStyle { Hedge, Sandstone, Ice, Candy }

    /// <summary>Farben und Wandart eines Themas; die Deko dazu baut <see cref="Decor"/>.</summary>
    public sealed class Theme
    {
        public string Name;
        public WallStyle Walls;
        public Color Table, CellA, CellB, Wall, WallLight, Post, Number, Disc;
        public Grain Ground;

        public static readonly Theme[] All =
        {
            new Theme
            {
                Name = "Blumenwiese", Walls = WallStyle.Hedge, Ground = Grain.Grass,
                Table = Art.Hex(0x4f8f3a), CellA = Art.Hex(0x9fd45a), CellB = Art.Hex(0x8cc94e),
                Wall = Art.Hex(0x2f7a32), WallLight = Art.Hex(0x57ad3f), Post = Art.Hex(0x8a5a32),
                Number = Art.Hex(0x1d2b12), Disc = Art.Hex(0xfff6d8)
            },
            new Theme
            {
                Name = "Wüstentempel", Walls = WallStyle.Sandstone, Ground = Grain.Sand,
                Table = Art.Hex(0xc99a55), CellA = Art.Hex(0xf2d592), CellB = Art.Hex(0xe8c57e),
                Wall = Art.Hex(0xb5652f), WallLight = Art.Hex(0xd58a45), Post = Art.Hex(0x7a3f22),
                Number = Art.Hex(0x3a1c0c), Disc = Art.Hex(0xfff3d0)
            },
            new Theme
            {
                Name = "Eisgarten", Walls = WallStyle.Ice, Ground = Grain.Ice,
                Table = Art.Hex(0x9fb9d8), CellA = Art.Hex(0xcfe3f8), CellB = Art.Hex(0xbfd7f2),
                Wall = Art.Hex(0x2f80c8), WallLight = Art.Hex(0x86cbf0), Post = Art.Hex(0x2d5f94),
                Number = Art.Hex(0x10264a), Disc = Art.Hex(0xffffff)
            },
            new Theme
            {
                Name = "Zuckerland", Walls = WallStyle.Candy, Ground = Grain.Plain,
                Table = Art.Hex(0xb56ac0), CellA = Art.Hex(0xffd3e4), CellB = Art.Hex(0xfcc4da),
                Wall = Art.Hex(0xe8354f), WallLight = Art.Hex(0xfff4f0), Post = Art.Hex(0x6b3a22),
                Number = Art.Hex(0x4a1230), Disc = Art.Hex(0xfffbe8)
            }
        };

        /// <summary>Wandstück entlang x, Mitte im Ursprung, Fuß bei y = 0.</summary>
        public Mesh Wall3D(float length, float k, int variant)
        {
            var b = new MeshBuilder();
            var random = new System.Random(variant * 31 + (int)Walls);
            float R() => (float)random.NextDouble();
            float l = length - 0.22f * k;
            switch (Walls)
            {
                case WallStyle.Hedge:
                    b.Grain = Grain.Grass;
                    b.Box(new Vector3(0, 0.13f * k, 0), new Vector3(l, 0.26f * k, 0.15f * k), Wall);
                    int leaves = Mathf.Max(4, Mathf.RoundToInt(l / (0.13f * k)));
                    for (int i = 0; i < leaves; i++)
                    {
                        float x = -l / 2 + l * (i + 0.5f) / leaves;
                        b.Ball(new Vector3(x, (0.24f + 0.05f * R()) * k, (R() - 0.5f) * 0.07f * k),
                               new Vector3(0.11f, 0.09f, 0.115f) * k, Color.Lerp(Wall, WallLight, R()), 7);
                    }
                    if (variant > 0)
                        b.Ball(new Vector3((R() - 0.5f) * l * 0.7f, 0.35f * k, 0), 0.045f * k, variant == 1 ? Art.Hex(0xffe04a) : Art.Hex(0xff7fb0), 7);
                    break;
                case WallStyle.Sandstone:
                    b.Grain = Grain.Stone;
                    for (int row = 0; row < 2; row++)
                    {
                        int stones = row == 0 ? 3 : 2;
                        float x = -l / 2;
                        for (int i = 0; i < stones; i++)
                        {
                            float w = l / stones;
                            b.Box(new Vector3(x + w / 2, (0.085f + 0.165f * row) * k, (R() - 0.5f) * 0.02f),
                                  new Vector3(w - 0.025f, 0.155f * k, (0.2f - 0.03f * row) * k), Color.Lerp(Wall, WallLight, R()));
                            x += w;
                        }
                    }
                    b.Box(new Vector3((R() - 0.5f) * l * 0.4f, 0.355f * k, 0), new Vector3(l * 0.3f, 0.05f * k, 0.14f * k), WallLight);
                    break;
                case WallStyle.Ice:
                    b.Grain = Grain.Ice;
                    b.Box(new Vector3(0, 0.15f * k, 0), new Vector3(l, 0.3f * k, 0.15f * k), Wall);
                    b.Box(new Vector3(0, 0.31f * k, 0), new Vector3(l, 0.05f * k, 0.18f * k), WallLight);
                    for (int i = 0; i < 4; i++)
                        b.Ball(new Vector3((R() - 0.5f) * l * 0.85f, 0.33f * k, (R() - 0.5f) * 0.05f),
                               new Vector3(0.11f, 0.05f, 0.09f) * k, Color.white, 8);
                    break;
                default: // Zuckerstange
                    int stripes = Mathf.Max(4, Mathf.RoundToInt(l / (0.17f * k)));
                    for (int i = 0; i < stripes; i++)
                    {
                        float x0 = -l / 2 + l * i / stripes, x1 = -l / 2 + l * (i + 1) / stripes;
                        b.Tube(new Vector3(x0, 0.2f * k, 0), new Vector3(x1, 0.2f * k, 0), 0.11f * k, 0.11f * k, i % 2 == 0 ? Wall : WallLight, 12, i == 0 || i == stripes - 1);
                    }
                    b.Ball(new Vector3(-l / 2, 0.2f * k, 0), 0.11f * k, Wall, 10);
                    b.Ball(new Vector3(l / 2, 0.2f * k, 0), 0.11f * k, Wall, 10);
                    b.Box(new Vector3(0, 0.06f * k, 0), new Vector3(l * 0.6f, 0.12f * k, 0.07f * k), Post);
                    break;
            }
            return b.Build();
        }

        /// <summary>Pfosten an einer Ecke.</summary>
        public void Knob(MeshBuilder b, Vector3 at, float k)
        {
            switch (Walls)
            {
                case WallStyle.Hedge:
                    b.Tube(at, at + Vector3.up * 0.32f * k, 0.09f * k, 0.08f * k, Post, 10);
                    b.Ball(at + Vector3.up * 0.34f * k, new Vector3(0.1f, 0.06f, 0.1f) * k, Art.Hex(0xb98250), 10);
                    break;
                case WallStyle.Sandstone:
                    b.Box(at + Vector3.up * 0.18f * k, new Vector3(0.21f, 0.36f, 0.21f) * k, Post);
                    b.Ball(at + Vector3.up * 0.39f * k, 0.085f * k, Art.Hex(0xf0b648), 8);
                    break;
                case WallStyle.Ice:
                    b.Tube(at, at + Vector3.up * 0.42f * k, 0.12f * k, 0.02f * k, Post, 6);
                    b.Ball(at + Vector3.up * 0.06f * k, new Vector3(0.14f, 0.07f, 0.14f) * k, Color.white, 8);
                    break;
                default:
                    b.Tube(at, at + Vector3.up * 0.24f * k, 0.09f * k, 0.09f * k, Post, 10);
                    b.Ball(at + Vector3.up * 0.3f * k, 0.12f * k, Art.Hex(0xffc233), 10);
                    break;
            }
        }
    }
}
