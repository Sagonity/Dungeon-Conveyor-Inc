using System;
using System.Collections.Generic;
using Deepshaft.Equipment;
using Deepshaft.Minions;
using UnityEngine;

/// <summary>
/// Icons for the grey-box screen (SCRUM-12): the five classes, the three Miner traits and the three gear slots.
/// The art icons in <c>Resources/Art/Icons</c> (from the team, 2026-12-15) are used when they're there and drawn
/// as they are; otherwise a white shape drawn in code, tinted. Each code shape is a test "is this point inside?"
/// in a 0–1 square (y down), sampled 4×4 per pixel for smooth edges.
/// </summary>
public static class GreyboxIcons
{
    public enum Shape { Shield, Sword, Bow, Star, Plus, Coin, Ore, Bolt, Pickaxe }

    static readonly Dictionary<Shape, Texture2D> Cache = new Dictionary<Shape, Texture2D>();
    static readonly Dictionary<Shape, Texture2D> ArtCache = new Dictionary<Shape, Texture2D>();

    /// <summary>The art icon's Resources path for a shape (the Speed trait's icon is a winged boot).</summary>
    static string ArtPath(Shape shape)
    {
        switch (shape)
        {
            case Shape.Bolt: return "Art/Icons/icon_speed";
            default: return "Art/Icons/icon_" + shape.ToString().ToLowerInvariant();
        }
    }

    /// <summary>The art icon, or null if it isn't in the project (then use <see cref="Get"/>, tinted).</summary>
    public static Texture2D Art(Shape shape)
    {
        if (!ArtCache.TryGetValue(shape, out Texture2D t))
        {
            t = Resources.Load<Texture2D>(ArtPath(shape));
            ArtCache[shape] = t;
        }
        return t;
    }

    /// <summary>
    /// Draws the icon: the art as it is, or the code shape in <paramref name="tint"/>. Repaint only; respects GUI.enabled.
    /// </summary>
    public static void Draw(Rect r, Shape shape, Color tint)
    {
        if (Event.current.type != EventType.Repaint) return;
        Texture2D art = Art(shape);
        Color color = art != null ? Color.white : tint;
        Color old = GUI.color;
        GUI.color = GUI.enabled ? color : new Color(color.r, color.g, color.b, color.a * 0.5f);
        GUI.DrawTexture(r, art != null ? art : Get(shape));
        GUI.color = old;
    }

    /// <summary>Tank shield, Fighter sword, Archer bow, Mage star, Support plus; Miners: Gold coin, Ore gem, Speed bolt.</summary>
    public static Shape ForMinion(MinionDefinition d)
    {
        if (d.Kind == MinionKind.Miner)
        {
            switch (d.MinerTrait)
            {
                case MinerTrait.Gold: return Shape.Coin;
                case MinerTrait.Ore: return Shape.Ore;
                case MinerTrait.Speed: return Shape.Bolt;
                default: return Shape.Pickaxe;
            }
        }
        switch (d.Role)
        {
            case MinionRole.Tank: return Shape.Shield;
            case MinionRole.Archer: return Shape.Bow;
            case MinionRole.Mage: return Shape.Star;
            case MinionRole.Support: return Shape.Plus;
            default: return Shape.Sword;
        }
    }

    /// <summary>Weapon sword, Armor shield, Tool pickaxe.</summary>
    public static Shape ForSlot(EquipmentSlot slot) =>
        slot == EquipmentSlot.Armor ? Shape.Shield : slot == EquipmentSlot.Tool ? Shape.Pickaxe : Shape.Sword;

    public static Texture2D Get(Shape shape)
    {
        if (!Cache.TryGetValue(shape, out Texture2D t) || t == null)
        {
            t = Render(Inside(shape), 96);
            Cache[shape] = t;
        }
        return t;
    }

    static Func<float, float, bool> Inside(Shape shape)
    {
        switch (shape)
        {
            case Shape.Shield:
                return (x, y) => InPoly(x, y, .2f, .14f, .8f, .14f, .8f, .5f, .5f, .9f, .2f, .5f);
            case Shape.Sword:
                return (x, y) => InPoly(x, y, .43f, .17f, .57f, .17f, .57f, .6f, .43f, .6f) ||
                                 InPoly(x, y, .43f, .17f, .5f, .04f, .57f, .17f) ||
                                 InRect(x, y, .28f, .6f, .72f, .7f) || InRect(x, y, .45f, .7f, .55f, .86f) ||
                                 InCircle(x, y, .5f, .9f, .065f);
            case Shape.Bow:
                return (x, y) =>
                {
                    float r = Distance(x, y, .25f, .5f);
                    bool arc = x > .3f && r >= .36f && r <= .44f;
                    return arc || NearLine(x, y, .31f, .1f, .31f, .9f, .016f) ||
                           NearLine(x, y, .18f, .5f, .8f, .5f, .025f) || InPoly(x, y, .78f, .4f, .95f, .5f, .78f, .6f);
                };
            case Shape.Star:
                return (x, y) => InPoly(x, y, StarPoints(.5f, .53f, .46f, .19f));
            case Shape.Plus:
                return (x, y) => InRect(x, y, .39f, .14f, .61f, .86f) || InRect(x, y, .14f, .39f, .86f, .61f);
            case Shape.Coin:
                return (x, y) =>
                {
                    float r = Distance(x, y, .5f, .5f);
                    return (r <= .42f && r >= .32f) || r <= .2f;
                };
            case Shape.Ore:
                return (x, y) => InPoly(x, y, .5f, .1f, .86f, .36f, .74f, .86f, .26f, .86f, .14f, .36f);
            case Shape.Bolt:
                return (x, y) => InPoly(x, y, .58f, .04f, .2f, .56f, .46f, .56f, .36f, .96f, .82f, .42f, .56f, .42f, .68f, .04f);
            default: // Pickaxe
                return (x, y) => NearLine(x, y, .26f, .9f, .62f, .32f, .05f) ||
                                 InPoly(x, y, .2f, .34f, .5f, .14f, .82f, .2f, .95f, .44f, .76f, .31f, .5f, .26f, .3f, .38f);
        }
    }

    static Texture2D Render(Func<float, float, bool> inside, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < 4; sy++)
                {
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float u = (x + (sx + 0.5f) / 4f) / size;
                        float v = 1f - (y + (sy + 0.5f) / 4f) / size; // texture rows go up, the shapes go down
                        if (inside(u, v)) hits++;
                    }
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, hits / 16f));
            }
        }
        tex.Apply();
        return tex;
    }

    static float[] StarPoints(float cx, float cy, float outer, float inner)
    {
        var p = new float[20];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5;
            float r = i % 2 == 0 ? outer : inner;
            p[i * 2] = cx + r * (float)Math.Cos(a);
            p[i * 2 + 1] = cy + r * (float)Math.Sin(a);
        }
        return p;
    }

    static float Distance(float x, float y, float cx, float cy) => (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
    static bool InCircle(float x, float y, float cx, float cy, float r) => Distance(x, y, cx, cy) <= r;
    static bool InRect(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

    static bool NearLine(float x, float y, float x0, float y0, float x1, float y1, float halfWidth)
    {
        float dx = x1 - x0, dy = y1 - y0;
        float t = Math.Max(0f, Math.Min(1f, ((x - x0) * dx + (y - y0) * dy) / (dx * dx + dy * dy)));
        return Distance(x, y, x0 + t * dx, y0 + t * dy) <= halfWidth;
    }

    /// <summary>Even-odd point-in-polygon; points as x0, y0, x1, y1, …</summary>
    static bool InPoly(float x, float y, params float[] p)
    {
        bool inside = false;
        int n = p.Length / 2;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float xi = p[i * 2], yi = p[i * 2 + 1], xj = p[j * 2], yj = p[j * 2 + 1];
            if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
        }
        return inside;
    }
}
