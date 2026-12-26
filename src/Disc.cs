using UnityEngine;
using UnityEngine.UI;

namespace DeathLottery
{
    // Native 1024 px dial coordinates. Gold highlights move at 18 Hz.
    internal sealed class Disc : MaskableGraphic
    {
        internal Wheel Layout;
        int shimmer;
        internal void Animate()
        {
            int frame = (int)(Time.unscaledTime * 18);
            if (frame == shimmer || Layout.Weights[(int)Prize.ExquisiteCorpse] == 0) return;
            shimmer = frame;
            SetVerticesDirty();
        }
        int winner = -1;
        float dim, flash;
        /// <summary>Darkens every wedge but the winner. No winner restores the full dial.</summary>
        internal void Light(int index, float dark, float glow)
        {
            if (index == winner && dark == dim && glow == flash) return;
            winner = index;
            dim = dark;
            flash = glow;
            SetVerticesDirty();
        }
        static readonly int[] Colors = { 0x08B48A, 0xE69122, 0x498EE6, 0xB63465, 0xEB4837, 0x9852CC, 0x466078, 0xFFBB23 };
        static readonly float[] Ring = { 144, 181, 255, 339, 384, 386, 405, 420 };
        static readonly float[] Shade = { .28f, .60f, .94f, 1, .79f, .78f, .36f, .25f };
        internal static Color32 Ink(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
        internal static Vector2 Point(float angle, float radius, float offset = 0)
        {
            float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
            return new Vector2(s * radius + c * offset, c * radius - s * offset);
        }

        static void Quad(VertexHelper v, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Color32 ca, Color32 cb, Color32 cc, Color32 cd)
        {
            int i = v.currentVertCount;
            v.AddVert(a, ca, Vector2.zero); v.AddVert(b, cb, Vector2.zero);
            v.AddVert(c, cc, Vector2.zero); v.AddVert(d, cd, Vector2.zero);
            v.AddTriangle(i, i + 1, i + 2); v.AddTriangle(i, i + 2, i + 3);
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if (Layout == null) return;
            for (int i = 0; i < Layout.Length; i++)
            {
                float arc = (float)Layout.Width(i) * Mathf.Deg2Rad;
                float axis = (float)Layout.Axis(i) * Mathf.Deg2Rad, edge = axis - arc / 2;
                int steps = Mathf.Max(6, Mathf.CeilToInt((float)Layout.Width(i)));
                bool rare = Layout.Kinds[i] == (int)Prize.ExquisiteCorpse;
                Color baseColor = Ink(Colors[Layout.Kinds[i]]);
                float power = winner < 0 || i == winner ? 1 : 1 - dim;
                if (i == winner) baseColor = Color.Lerp(baseColor, Color.white, flash);
                Color32 Tint(int ring, int step)
                {
                    float d = Mathf.Min(step, steps - step) * arc / steps * Ring[ring];
                    float gain = power * Shade[ring] * (d < 4 ? Mathf.Lerp(.32f, .55f, d / 4) : Mathf.Lerp(.55f, 1, (d - 4) / 10));
                    if (rare)
                    {
                        float spark = .5f + .5f * Mathf.Cos(ring * 1.3f - shimmer * .24f + 2f * step / steps);
                        return Color.Lerp(baseColor * gain, new Color(1, .97f, .62f, gain), (.18f + .72f * spark * spark) * power)
                            + new Color(0, 0, 0, 1 - gain);
                    }
                    return new Color(baseColor.r * gain, baseColor.g * gain, baseColor.b * gain, 1);
                }
                for (int j = 0; j < steps; j++)
                {
                    float a = edge + arc * j / steps, b = edge + arc * (j + 1) / steps;
                    for (int k = 0; k < Ring.Length - 1; k++)
                    {
                        var gold = Ink(0xFFE099);
                        Quad(v, Point(a, Ring[k]), Point(a, Ring[k+1]), Point(b, Ring[k+1]), Point(b, Ring[k]),
                            k == 4 ? gold : Tint(k,j), k == 4 ? gold : Tint(k+1,j),
                            k == 4 ? gold : Tint(k+1,j+1), k == 4 ? gold : Tint(k,j+1));
                    }
                }
                if (arc > .15f)
                    Quad(v, Point(axis,172), Point(axis,207,-10), Point(axis,225), Point(axis,207,10),
                        Glint(0x99501F), Glint(0xFFCD70), Glint(0xFFFFDA), Glint(0xFFCD70));
                Color32 Glint(int hex)
                {
                    Color c = Ink(hex);
                    return new Color(c.r * power, c.g * power, c.b * power, 1);
                }
            }
            for (int i = 0; i < Layout.Length; i++)
            {
                float edge = (float)Layout.Edges[i] * Mathf.Deg2Rad;
                float scale = Mathf.Min(1, (float)System.Math.Min(Layout.Width(i),
                    Layout.Width((i + Layout.Length - 1) % Layout.Length)) / 5);
                void Line(float w, Color32 c) => Quad(v, Point(edge,144,-w), Point(edge,420,-w),
                    Point(edge,420,w), Point(edge,144,w), c,c,c,c);
                Line(3.6f * scale, Ink(0x6B3426));
                Line(2.1f * scale, Ink(0xFFCD70));
            }
            // Fade from the gold sliver across both dividers.
            for (int i = 0; i < Layout.Length; i++)
            {
                if (Layout.Kinds[i] != (int)Prize.ExquisiteCorpse) continue;
                for (int side = 0; side < 2; side++)
                {
                    float edge = (float)Layout.Edges[i + side] * Mathf.Deg2Rad;
                    float far = edge + (side == 0 ? -.066f : .066f);
                    var warm = new Color32(255, 195, 40, (byte)(75 + 24 * Mathf.Sin(shimmer * .21f)));
                    var clear = new Color32(255, 195, 40, 0);
                    Quad(v, Point(edge,165), Point(edge,409), Point(far,409), Point(far,165), warm,warm,clear,clear);
                }
            }
        }
    }
}
