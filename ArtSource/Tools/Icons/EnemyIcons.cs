// Enemy portraits for the hover panel and boss bar (EnemyDefinition.Icon): a bust of each enemy in its model's colours.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

public static class EnemyIcons
{
    const string Dir = "EnemyIcons";

    // Model colours (EnemySetup materials) and trait glows (art guide)
    static readonly Pal SlimeP = new Pal("#BDEBCB", "#5FA882", "#2E6A50");
    static readonly Pal SlimeBelly = new Pal("#EEFAEE", "#A6DDB0", "#6AA878");
    static readonly Pal ZombieSkin = new Pal("#B4CC9C", "#7E9A68", "#4A6040");
    static readonly Pal Chitin = new Pal("#B8907E", "#8E6A5A", "#4E3830");
    static readonly Pal Burlap = new Pal("#E0C896", "#B89A6A", "#7A6240");
    static readonly Pal Straw = new Pal("#F4E2A2", "#D8C07A", "#9C8448");
    static readonly Pal PuffCap = new Pal("#DCC0E4", "#B48ABE", "#6E4E7C");
    static readonly Pal Stem = new Pal("#FFF8E8", "#E6DCC0", "#A89C7C");
    static readonly Pal SpitCap = new Pal("#F08A6E", "#C0503A", "#7A2A1E");
    static readonly Pal Frog = new Pal("#A8C0DE", "#6A88AE", "#3A5274");
    static readonly Pal FrogBelly = new Pal("#F2F8FC", "#C8D8E4", "#8CA0B4");
    static readonly Pal FrogEye = new Pal("#FFF0A8", "#F0D060", "#A88A28");
    static readonly Pal Toad = new Pal("#C4B87A", "#8E8A4E", "#545230");
    static readonly Pal Robe = new Pal("#B05A6E", "#7A2A40", "#441424");
    static readonly Pal Spectre = new Pal("#7C8CC8", "#3E4C8A", "#1E2650");
    static readonly Pal TurtleShell = new Pal("#D5DAE2", "#A8AEBA", "#646A78");
    static readonly Pal TurtlePlate = new Pal("#A8AEBC", "#7E8494", "#4A4E5C");
    static readonly Pal TurtleSkin = new Pal("#9AD8CC", "#4E9C8E", "#2A5E56");
    static readonly Pal TurtleBeak = new Pal("#FFF4D4", "#E8D2A0", "#A8925E");
    static readonly Pal WormBody = new Pal("#F8B4C2", "#D87A8C", "#8E4254");
    static readonly Pal WormBelly = new Pal("#FFF0E4", "#F2C8B0", "#B88C74");
    static readonly Pal WormMaw = new Pal("#A04460", "#5A1E2E", "#2E0E18");
    static readonly Pal Sand = new Pal("#FFF0C8", "#E8CC90", "#A88A58");
    static readonly Color AcidGlow = Pal.Hex("#8CFF3A");
    static readonly Color EmberGlow = Pal.Hex("#FF7A1A");
    static readonly Color FrostGlow = Pal.Hex("#7FE6FF");
    static readonly Color VioletGlow = Pal.Hex("#B57BFF");
    static readonly Color SpiderGlow = Pal.Hex("#FF5FA8");

    public static void Register()
    {
        IconRegistry.Reg(Dir, "Slime", Slime);
        IconRegistry.Reg(Dir, "SmallSlime", SmallSlime);
        IconRegistry.Reg(Dir, "HeroSlime", HeroSlime);
        IconRegistry.Reg(Dir, "Skeleton", Skeleton);
        IconRegistry.Reg(Dir, "SkeletonArcher", SkeletonArcher);
        IconRegistry.Reg(Dir, "WhiteWalker", WhiteWalker);
        IconRegistry.Reg(Dir, "BoneColossus", BoneColossus);
        IconRegistry.Reg(Dir, "Zombie", Zombie);
        IconRegistry.Reg(Dir, "Spider", Spider);
        IconRegistry.Reg(Dir, "Dummy", Dummy);
        IconRegistry.Reg(Dir, "Puffshroom", Puffshroom);
        IconRegistry.Reg(Dir, "Spitcap", Spitcap);
        IconRegistry.Reg(Dir, "Rimecroaker", Rimecroaker);
        IconRegistry.Reg(Dir, "SuicideToad", SuicideToad);
        IconRegistry.Reg(Dir, "TankTurtle", TankTurtle);
        IconRegistry.Reg(Dir, "SandWorm", SandWorm);
        IconRegistry.Reg(Dir, "Revenant", Revenant);
        IconRegistry.Reg(Dir, "RevenantElite", RevenantElite);
        IconRegistry.Reg(Dir, "BellRinger", BellRinger);
        IconRegistry.Reg(Dir, "Wraith", Wraith);
    }

    // ---------- Tiles ----------

    // One dark, slightly warm tile for every enemy, so they read as a set
    static void Tile(Ic c) { c.Tile("#241A20", "#56404A"); }

    // Bosses: the same tile inside a gold rim
    static void BossTile(Ic c)
    {
        Tile(c);
        var rim = G.RR(5, 5, 246, 246, 46);
        using (var pen = new Pen(Ic.Ink, 22f)) c.G2.DrawPath(pen, rim);
        using (var pen = new Pen(Pal.Hex("#EEBB4A"), 13f)) c.G2.DrawPath(pen, rim);
        using (var pen = new Pen(Pal.Hex("#FFEBA0"), 4f)) c.G2.DrawPath(pen, G.RR(9, 8, 238, 238, 42));
        using (var pen = new Pen(Color.FromArgb(200, Ic.Ink), 3f)) c.G2.DrawPath(pen, G.RR(17, 17, 222, 222, 36));
    }

    // ---------- Details ----------

    // A round eye: white, ink pupil looking a little toward the viewer's left, and a catch light
    static void Eye(Ic c, float x, float y, float r)
    {
        c.Fill(G.Circle(x, y, r + 4), Ic.Ink);
        c.Fill(G.Circle(x, y, r), Pal.Hex("#F2F4EA"));
        c.Fill(G.Circle(x - r * .18f, y + r * .12f, r * .55f), Ic.Ink);
        c.Fill(G.Circle(x - r * .38f, y - r * .12f, r * .2f), Color.White);
    }

    // A dark socket with a glowing ember inside
    static void Socket(Ic c, float x, float y, float rx, float ry, Color glow)
    {
        c.Fill(G.Ell(x, y, rx, ry), Ic.Ink);
        c.Fill(G.Circle(x, y + ry * .1f, rx * .42f), Color.FromArgb(120, glow));
        c.Fill(G.Circle(x, y + ry * .1f, rx * .22f), Color.FromArgb(255, Color.White));
    }

    // A skull bust: cranium, cheeks and a jaw with teeth
    static void Skull(Ic c, Pal bone, Color eyes, float cx, float cy, float s)
    {
        c.Add(G.Soft(cx - 30 * s, cy + 30 * s, cx + 30 * s, cy + 30 * s, cx + 34 * s, cy + 62 * s, cx - 34 * s, cy + 62 * s), bone).Then(() =>
        {
            for (int i = -2; i <= 2; i++) c.Ink2(4f, cx + i * 12 * s, cy + 40 * s, cx + i * 12 * s, cy + 58 * s);
        });
        c.Add(G.Blob(cx - 64 * s, cy - 4 * s, cx - 54 * s, cy - 56 * s, cx, cy - 74 * s, cx + 54 * s, cy - 56 * s, cx + 64 * s, cy - 4 * s,
            cx + 40 * s, cy + 38 * s, cx, cy + 44 * s, cx - 40 * s, cy + 38 * s), bone).Then(() =>
        {
            Socket(c, cx - 26 * s, cy - 6 * s, 18 * s, 20 * s, eyes);
            Socket(c, cx + 26 * s, cy - 6 * s, 18 * s, 20 * s, eyes);
            c.Fill(G.Poly(cx, cy + 14 * s, cx - 8 * s, cy + 28 * s, cx + 8 * s, cy + 28 * s), Ic.Ink);
            c.Ink2(4f, cx + 24 * s, cy - 58 * s, cx + 34 * s, cy - 44 * s, cx + 30 * s, cy - 34 * s);
        });
    }

    // A slime blob with a pale belly, two eyes and acid speckles
    static void SlimeBody(Ic c, float cx, float cy, float s)
    {
        c.Add(G.Blob(cx - 84 * s, cy + 46 * s, cx - 80 * s, cy - 10 * s, cx - 40 * s, cy - 62 * s, cx + 10 * s, cy - 72 * s, cx + 56 * s, cy - 50 * s,
            cx + 84 * s, cy - 2 * s, cx + 86 * s, cy + 46 * s, cx, cy + 58 * s), SlimeP).Then(() =>
        {
            c.Fill(G.Ell(cx + 4 * s, cy + 40 * s, 62 * s, 30 * s), SlimeBelly.M);
            Eye(c, cx - 24 * s, cy - 8 * s, 14 * s);
            Eye(c, cx + 28 * s, cy - 10 * s, 14 * s);
            c.Ink2(5f * s, cx - 6 * s, cy + 20 * s, cx + 4 * s, cy + 26 * s, cx + 14 * s, cy + 20 * s);
            c.Fill(G.Circle(cx + 54 * s, cy - 24 * s, 6 * s), AcidGlow);
            c.Fill(G.Circle(cx - 56 * s, cy + 12 * s, 5 * s), AcidGlow);
            c.Fill(G.Circle(cx + 62 * s, cy + 18 * s, 4 * s), AcidGlow);
            c.Gloss(cx - 46 * s, cy - 36 * s, 16 * s, 8 * s, -40, 200);
        });
    }

    // ---------- Slimes ----------

    static void Slime(Ic c)
    {
        Tile(c);
        c.Glow(128, 150, 100, AcidGlow, 50);
        SlimeBody(c, 128, 140, 1.15f);
    }

    static void SmallSlime(Ic c)
    {
        Tile(c);
        c.Glow(128, 160, 80, AcidGlow, 40);
        SlimeBody(c, 122, 158, .72f);
        c.Flush();
        // Droplets it split from
        c.Add(G.Drop(198, 92, 13), SlimeP);
        c.Add(G.Drop(62, 82, 9), SlimeP);
    }

    static void HeroSlime(Ic c)
    {
        BossTile(c);
        c.Glow(128, 150, 100, AcidGlow, 50);
        // A sword held up behind it
        c.Add(G.Rot(G.Poly(186, 150, 202, 150, 202, 40, 194, 22, 186, 40), 22, 194, 160), Pal.Steel).Then(() =>
            c.Stroke(Pal.Steel.L, 3f, 196, 44, 196, 146));
        c.Add(G.Rot(G.RR(166, 148, 56, 14, 6), 22, 194, 160), Pal.Gold);
        c.Add(G.Rot(G.RR(188, 160, 12, 30, 4), 22, 194, 160), Pal.Leather);
        c.Flush();
        SlimeBody(c, 116, 164, 1.0f);
        c.Flush();
        // A dented steel helmet with a red plume
        c.Add(G.Soft(112, 66, 116, 34, 140, 20, 166, 24, 150, 38, 134, 66), Pal.Ruby);
        c.Add(G.Dome(116, 104, 58, 40), Pal.Steel).Then(() =>
        {
            c.Fill(G.RR(52, 96, 130, 10, 4), Pal.Steel.D);
            c.Ink2(4f, 116, 66, 116, 102);
            c.Gloss(90, 80, 14, 6, -30, 180);
        });
    }

    // ---------- Undead ----------

    static void Skeleton(Ic c)
    {
        Tile(c);
        c.Glow(128, 128, 90, Pal.Hex("#FFE6B0"), 40);
        Skull(c, Pal.Bone, Pal.Hex("#FFC870"), 128, 132, 1.2f);
    }

    static void SkeletonArcher(Ic c)
    {
        Tile(c);
        // Bow behind the shoulder
        c.Add(G.Arc(128, 128, 104, 12, 200, 140), Pal.Wood);
        c.Flush();
        c.Ink2(3f, 30, 92, 226, 92);
        Skull(c, Pal.Bone, Pal.Hex("#FFC870"), 128, 146, 1.0f);
        c.Flush();
        // A ragged hood over the cranium
        c.Add(G.Soft(52, 140, 58, 60, 100, 36, 156, 36, 198, 60, 204, 140, 176, 98, 128, 84, 80, 98), Pal.DarkLeather);
        c.Flush();
        // A quiver of red-fletched arrows over the shoulder
        c.Add(G.Rot(G.Poly(196, 150, 204, 128, 212, 150), 24, 204, 200), Pal.Ruby);
        c.Add(G.Rot(G.Poly(212, 154, 220, 132, 228, 154), 24, 204, 200), Pal.Ruby);
        c.Add(G.Rot(G.RR(190, 154, 44, 90, 10), 24, 204, 200), Pal.Leather);
    }

    static void WhiteWalker(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 110, FrostGlow, 90);
        // Ice crown
        c.Add(G.Poly(70, 74, 84, 22, 100, 66), Pal.Frost);
        c.Add(G.Poly(108, 56, 128, 6, 148, 56), Pal.Frost);
        c.Add(G.Poly(156, 66, 172, 22, 186, 74), Pal.Frost);
        c.Flush();
        Skull(c, Pal.Frost, FrostGlow, 128, 138, 1.15f);
    }

    static void BoneColossus(Ic c)
    {
        BossTile(c);
        c.Glow(128, 130, 110, Pal.Hex("#FF4A3A"), 70);
        // Great curled horns
        c.Add(G.Rope(26, 70, 110, 40, 80, 40, 40, 66, 30), Pal.Bone);
        c.Add(G.Rope(26, 186, 110, 216, 80, 216, 40, 190, 30), Pal.Bone);
        c.Flush();
        Skull(c, new Pal("#FFF4D8", "#D8C8A0", "#8E7C58"), Pal.Hex("#FF4A3A"), 128, 136, 1.3f);
        c.Flush();
        c.Ink2(5f, 104, 72, 112, 92, 104, 110);
        c.Ink2(5f, 160, 120, 168, 134);
    }

    static void Zombie(Ic c)
    {
        Tile(c);
        c.Glow(128, 130, 100, Pal.Hex("#C8E890"), 40);
        // Rags at the shoulders
        c.Add(G.Soft(40, 250, 46, 200, 86, 178, 170, 178, 210, 200, 216, 250), new Pal("#B4A688", "#8A7A62", "#544838"));
        c.Flush();
        c.Add(G.Blob(64, 120, 72, 64, 128, 40, 186, 62, 194, 120, 178, 182, 128, 200, 80, 182), ZombieSkin).Then(() =>
        {
            Eye(c, 102, 112, 20);
            c.Fill(G.Circle(160, 116, 12), Ic.Ink);
            c.Fill(G.Circle(158, 118, 5), Pal.Hex("#E8F0C0"));
            // Gaping mouth with a few teeth
            c.Fill(G.Soft(104, 150, 154, 146, 150, 176, 108, 178), Pal.Hex("#3A1E26"));
            c.Fill(G.RR(114, 148, 10, 12, 2), Pal.Bone.M);
            c.Fill(G.RR(134, 147, 10, 10, 2), Pal.Bone.M);
            // Stitches across the scalp and a bare patch of flesh
            c.Fill(G.Ell(158, 70, 18, 12), Pal.Hex("#5A3A44"));
            c.Ink2(4f, 82, 74, 120, 58);
            for (int i = 0; i < 4; i++) c.Ink2(3f, 88 + i * 10, 64 - i * 3, 92 + i * 10, 78 - i * 4);
        });
    }

    // ---------- Beasts and plants ----------

    static void Spider(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 90, SpiderGlow, 50);
        // Legs: four a side, bent at the knee
        for (int i = 0; i < 4; i++)
        {
            float y = 112 + i * 22;
            c.Add(G.Bar(13, 104, y, 52 - i * 4, y - 46 + i * 8, 22 + i * 6, y + 28), Chitin);
            c.Add(G.Bar(13, 152, y, 204 + i * 4, y - 46 + i * 8, 234 - i * 6, y + 28), Chitin);
        }
        c.Flush();
        c.Add(G.Ell(128, 98, 58, 52), Chitin).Then(() =>
        {
            c.Fill(G.Soft(128, 60, 148, 92, 128, 128, 108, 92), Pal.Hex("#C8447E"));
            c.Fill(G.Soft(128, 72, 140, 92, 128, 114, 116, 92), SpiderGlow);
        });
        c.Add(G.Ell(128, 168, 40, 32), Chitin).Then(() =>
        {
            Eye(c, 112, 162, 9);
            Eye(c, 144, 162, 9);
            c.Fill(G.Circle(100, 180, 5), Ic.Ink);
            c.Fill(G.Circle(156, 180, 5), Ic.Ink);
        });
        c.Flush();
        // Fangs
        c.Add(G.Poly(114, 192, 124, 194, 118, 214), Pal.Bone);
        c.Add(G.Poly(132, 194, 142, 192, 138, 214), Pal.Bone);
    }

    static void Dummy(Ic c)
    {
        Tile(c);
        // Crossbar and post
        c.Add(G.RR(116, 150, 24, 110, 6), Pal.Wood);
        c.Add(G.RR(28, 176, 200, 26, 8), Pal.Wood);
        c.Flush();
        // Straw tufts
        c.Add(G.Poly(30, 168, 12, 160, 18, 186, 10, 206, 32, 200), Straw);
        c.Add(G.Poly(226, 168, 244, 160, 238, 186, 246, 206, 224, 200), Straw);
        c.Add(G.Poly(104, 54, 96, 24, 116, 44, 128, 16, 138, 44, 160, 24, 152, 54), Straw);
        c.Flush();
        // A burlap sack head, tied at the neck
        c.Add(G.Soft(70, 154, 66, 70, 128, 44, 190, 70, 186, 154, 128, 168), Burlap).Then(() =>
        {
            c.Ink2(6f, 92, 92, 112, 112); c.Ink2(6f, 112, 92, 92, 112);
            c.Ink2(6f, 144, 92, 164, 112); c.Ink2(6f, 164, 92, 144, 112);
            c.Ink2(4f, 100, 138, 116, 132, 128, 140, 140, 132, 156, 138);
            c.Stroke(Burlap.D, 2f, 80, 76, 84, 150);
            c.Stroke(Burlap.D, 2f, 176, 76, 172, 150);
        });
        c.Add(G.RR(98, 158, 60, 16, 6), Pal.Leather);
    }

    static void Puffshroom(Ic c)
    {
        Tile(c);
        c.Glow(128, 100, 110, AcidGlow, 50);
        // Stem with a sleepy face
        c.Add(G.Soft(88, 228, 92, 130, 164, 130, 168, 228), Stem).Then(() =>
        {
            c.Ink2(5f, 104, 168, 112, 174, 120, 168);
            c.Ink2(5f, 136, 168, 144, 174, 152, 168);
            c.Fill(G.Ell(128, 196, 10, 8), Ic.Ink);
        });
        c.Add(G.Dome(128, 138, 102, 92), PuffCap).Then(() =>
        {
            c.Fill(G.Circle(86, 92, 14), AcidGlow);
            c.Fill(G.Circle(146, 70, 11), AcidGlow);
            c.Fill(G.Circle(180, 110, 12), AcidGlow);
            c.Fill(G.Circle(112, 118, 8), AcidGlow);
            c.Gloss(80, 70, 18, 8, -35, 160);
        });
        c.Flush();
        // Spore puffs
        c.Add(G.Circle(36, 50, 12), Pal.Poison).Flat();
        c.Add(G.Circle(216, 42, 9), Pal.Poison).Flat();
        c.Add(G.Circle(222, 76, 6), Pal.Poison).Flat();
    }

    static void Spitcap(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 110, EmberGlow, 70);
        c.Add(G.Soft(92, 232, 96, 140, 160, 140, 164, 232), Stem).Then(() =>
        {
            // An angry mouth, ember glowing inside
            c.Fill(G.Ell(128, 186, 20, 16), Ic.Ink);
            c.Fill(G.Ell(128, 190, 11, 8), EmberGlow);
            c.Ink2(5f, 104, 160, 120, 166);
            c.Ink2(5f, 152, 160, 136, 166);
        });
        // A pointed, spiky cap
        c.Add(G.Soft(26, 150, 70, 92, 112, 30, 128, 18, 144, 30, 186, 92, 230, 150, 128, 160), SpitCap).Then(() =>
        {
            c.Fill(G.Circle(94, 112, 9), Pal.Hex("#F2C0A0"));
            c.Fill(G.Circle(152, 92, 8), Pal.Hex("#F2C0A0"));
            c.Fill(G.Circle(184, 128, 7), Pal.Hex("#F2C0A0"));
            c.Fill(G.Circle(124, 60, 6), Pal.Hex("#F2C0A0"));
            c.Gloss(92, 78, 16, 7, -40, 150);
        });
        c.Flush();
        // A spat ember
        c.Add(G.Flame(218, 210, 22, 34), Pal.Fire).NoLine();
    }

    static void Rimecroaker(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 110, FrostGlow, 80);
        // Frost crystals on its back
        c.Add(G.Poly(54, 110, 40, 56, 80, 98), Pal.Frost);
        c.Add(G.Poly(202, 110, 216, 56, 176, 98), Pal.Frost);
        c.Add(G.Poly(112, 70, 128, 24, 144, 70), Pal.Frost);
        c.Flush();
        c.Add(G.Blob(36, 160, 52, 104, 128, 82, 204, 104, 220, 160, 180, 210, 128, 218, 76, 210), Frog).Then(() =>
        {
            c.Fill(G.Ell(128, 194, 64, 26), FrogBelly.M);
            // A wide frog mouth
            c.Ink2(6f, 66, 162, 128, 176, 190, 162);
            c.Fill(G.Circle(84, 132, 5), Frog.D);
            c.Fill(G.Circle(172, 132, 5), Frog.D);
        });
        // Big golden eyes on top of the head
        c.Add(G.Circle(88, 96, 30), Frog).Then(() => { c.Fill(G.Circle(88, 96, 20), FrogEye.M); c.Fill(G.Ell(88, 98, 6, 15), Ic.Ink); c.Gloss(80, 86, 6, 4, 0, 220); });
        c.Add(G.Circle(168, 96, 30), Frog).Then(() => { c.Fill(G.Circle(168, 96, 20), FrogEye.M); c.Fill(G.Ell(168, 98, 6, 15), Ic.Ink); c.Gloss(160, 86, 6, 4, 0, 220); });
    }

    static void SuicideToad(Ic c)
    {
        Tile(c);
        c.Glow(128, 150, 110, EmberGlow, 90);
        // A bloated, warty toad about to burst
        c.Add(G.Blob(30, 170, 44, 96, 128, 62, 212, 96, 226, 170, 180, 226, 128, 234, 76, 226), Toad).Then(() =>
        {
            c.Fill(G.Ell(128, 196, 70, 34), Pal.Hex("#FFB050"));
            c.Fill(G.Ell(128, 200, 52, 22), Pal.Hex("#FFE08A"));
            c.Fill(G.Circle(62, 132, 7), Toad.D);
            c.Fill(G.Circle(196, 140, 8), Toad.D);
            c.Fill(G.Circle(150, 92, 6), Toad.D);
            c.Ink2(5f, 82, 156, 128, 166, 174, 156);
            // Cracks with fire showing through
            c.Stroke(EmberGlow, 5f, 58, 186, 76, 172, 70, 156);
            c.Stroke(EmberGlow, 5f, 198, 184, 182, 170, 190, 154);
        });
        c.Add(G.Circle(96, 98, 22), Toad).Then(() => Eye(c, 96, 98, 13));
        c.Add(G.Circle(160, 98, 22), Toad).Then(() => Eye(c, 160, 98, 13));
        c.Flush();
        // A lit fuse on its head
        c.Add(G.Rope(8, 128, 70, 136, 46, 152, 34), Pal.Leather);
        c.Flush();
        c.Spark(160, 28, 20, Pal.Hex("#FFE08A"));
    }

    // ---------- Tidewrack Dunes ----------

    static GraphicsPath Hexagon(float x, float y, float r)
    {
        var xy = new float[12];
        for (int i = 0; i < 6; i++)
        {
            double a = Math.PI / 3 * i + Math.PI / 6;
            xy[i * 2] = x + r * (float)Math.Cos(a);
            xy[i * 2 + 1] = y + r * (float)Math.Sin(a) * .8f;
        }
        return G.Poly(xy);
    }

    static void TankTurtle(Ic c)
    {
        Tile(c);
        // Flippers out to the sides
        c.Add(G.Rot(G.Ell(46, 204, 36, 16), -25, 46, 204), TurtleSkin);
        c.Add(G.Rot(G.Ell(210, 204, 36, 16), 25, 210, 204), TurtleSkin);
        c.Flush();
        // A high armored dome of hex plates
        c.Add(G.Dome(128, 184, 108, 126), TurtleShell).Then(() =>
        {
            c.Fill(Hexagon(128, 104, 30), TurtlePlate.M);
            c.Fill(Hexagon(72, 140, 24), TurtlePlate.M);
            c.Fill(Hexagon(184, 140, 24), TurtlePlate.M);
            c.Fill(Hexagon(86, 86, 18), TurtlePlate.M);
            c.Fill(Hexagon(170, 86, 18), TurtlePlate.M);
            c.Fill(Hexagon(128, 156, 22), TurtlePlate.M);
            c.Fill(G.RR(16, 172, 224, 22, 8), TurtlePlate.D);
            c.Gloss(84, 76, 22, 9, -35, 170);
        });
        c.Flush();
        // The head poking out in front, with a pale beak
        c.Add(G.Blob(92, 214, 90, 176, 128, 160, 166, 176, 164, 214, 128, 228), TurtleSkin).Then(() =>
        {
            Eye(c, 110, 184, 9);
            Eye(c, 146, 184, 9);
        });
        c.Add(G.Soft(110, 204, 146, 204, 128, 232), TurtleBeak).Then(() => c.Ink2(4f, 114, 210, 128, 214, 142, 210));
    }

    static void SandWorm(Ic c)
    {
        Tile(c);
        // Ringed body rising out of the sand, curling toward the viewer
        float[,] rings = { { 110, 206, 42 }, { 116, 180, 40 }, { 126, 154, 38 }, { 136, 130, 36 } };
        for (int i = 0; i < rings.GetLength(0); i++)
        {
            float x = rings[i, 0], y = rings[i, 1], r = rings[i, 2];
            c.Add(G.Ell(x, y, r, r * .6f), WormBody).Then(() => c.Fill(G.Ell(x + r * .2f, y + r * .25f, r * .55f, r * .25f), WormBelly.M));
            c.Flush();
        }
        // The head: a round maw ringed with bone teeth
        c.Add(G.Ell(150, 88, 50, 44), WormBody).Then(() =>
        {
            c.Fill(G.Ell(154, 94, 34, 28), Ic.Ink);
            c.Fill(G.Ell(156, 98, 24, 18), WormMaw.M);
            for (int i = 0; i < 9; i++)
            {
                double a = Math.PI * 2 / 9 * i;
                float tx = 154 + 30 * (float)Math.Cos(a), ty = 94 + 24 * (float)Math.Sin(a);
                float ix = 154 + 16 * (float)Math.Cos(a), iy = 94 + 12 * (float)Math.Sin(a);
                float px = -(float)Math.Sin(a) * 6, py = (float)Math.Cos(a) * 5;
                c.Fill(G.Poly(tx + px, ty + py, tx - px, ty - py, ix, iy), Pal.Bone.L);
            }
            c.Gloss(124, 62, 14, 7, -35, 170);
        });
        c.Flush();
        // The sand it bursts from, with flying grains
        c.Add(G.Dome(116, 246, 118, 42), Sand).Then(() => c.Ink2(4f, 40, 232, 70, 222, 96, 226));
        c.Flush();
        c.Add(G.Circle(40, 176, 9), Sand).Flat();
        c.Add(G.Circle(206, 190, 8), Sand).Flat();
        c.Add(G.Circle(62, 148, 6), Sand).Flat();
        c.Add(G.Circle(214, 160, 5), Sand).Flat();
    }

    // ---------- Cathedral ----------

    // A closed great helm with a visor slit, a spike on top and a gorget
    static void Helm(Ic c, Pal steel, Pal trim, Color eyes)
    {
        c.Add(G.Soft(40, 250, 48, 204, 96, 186, 160, 186, 208, 204, 216, 250), steel).Then(() =>
            c.Fill(G.RR(40, 214, 176, 10, 4), trim.M));
        c.Add(G.Poly(116, 54, 128, 8, 140, 54), trim);
        c.Flush();
        c.Add(G.Round(22, 64, 66, 128, 40, 192, 66, 196, 184, 128, 206, 60, 184), steel).Then(() =>
        {
            c.Fill(G.RR(76, 110, 104, 18, 6), Ic.Ink);
            c.Fill(G.Ell(104, 119, 12, 5), eyes);
            c.Fill(G.Ell(152, 119, 12, 5), eyes);
            c.Fill(G.RR(122, 128, 12, 64, 4), Ic.Ink);
            for (int i = 0; i < 3; i++) { c.Fill(G.Circle(92 + i * 12, 158 + i * 6, 3), Ic.Ink); c.Fill(G.Circle(164 - i * 12, 158 + i * 6, 3), Ic.Ink); }
            c.Fill(G.RR(124, 44, 8, 66, 3), trim.M);
            c.Gloss(90, 74, 16, 8, -35, 150);
        });
    }

    static void Revenant(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 90, Pal.Hex("#DDE6FF"), 50);
        Helm(c, Pal.Iron, Pal.Steel, Pal.Hex("#E8F0FF"));
    }

    static void RevenantElite(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 110, EmberGlow, 90);
        Helm(c, Pal.Iron, Pal.Gold, Pal.Hex("#FFB050"));
        c.Flush();
        // Elite horns
        c.Add(G.Poly(64, 96, 22, 40, 74, 72), Pal.Gold);
        c.Add(G.Poly(192, 96, 234, 40, 182, 72), Pal.Gold);
    }

    static void BellRinger(Ic c)
    {
        Tile(c);
        c.Glow(128, 110, 100, Pal.Hex("#FFD24A"), 50);
        // Hooded figure, face in shadow
        c.Add(G.Soft(30, 250, 40, 160, 70, 60, 128, 26, 186, 60, 216, 160, 226, 250), Robe).Then(() =>
        {
            c.Fill(G.Soft(84, 160, 92, 82, 128, 62, 164, 82, 172, 160, 128, 176), Pal.Hex("#1A0E14"));
            c.Fill(G.Ell(110, 116, 8, 6), Pal.Hex("#FFD24A"));
            c.Fill(G.Ell(146, 116, 8, 6), Pal.Hex("#FFD24A"));
        });
        c.Flush();
        // The bronze bell held up in front
        c.Add(G.RR(122, 156, 12, 18, 4), Pal.Bronze);
        c.Add(G.Soft(88, 236, 96, 198, 104, 168, 128, 160, 152, 168, 160, 198, 168, 236), Pal.Bronze).Then(() =>
        {
            c.Fill(G.RR(88, 216, 80, 8, 3), Pal.Bronze.D);
            c.Gloss(108, 186, 6, 16, 10, 170);
        });
        c.Add(G.Circle(128, 238, 10), Pal.Bronze);
    }

    static void Wraith(Ic c)
    {
        Tile(c);
        c.Glow(128, 120, 110, VioletGlow, 90);
        // Back half of the orbiting ring
        c.Add(G.Arc(128, 150, 96, 12, 180, 180), Pal.Arcane).Flat();
        c.Flush();
        // A tattered hooded spectre
        c.Add(G.Poly(56, 230, 64, 140, 84, 64, 128, 26, 172, 64, 192, 140, 200, 230, 176, 206, 154, 234, 128, 208, 102, 234, 80, 206), Spectre).Then(() =>
        {
            c.Fill(G.Soft(92, 150, 98, 84, 128, 66, 158, 84, 164, 150, 128, 164), Pal.Hex("#0C0A18"));
            c.Fill(G.Ell(112, 112, 9, 6), VioletGlow);
            c.Fill(G.Ell(144, 112, 9, 6), VioletGlow);
            c.Fill(G.Ell(112, 112, 4, 3), Color.White);
            c.Fill(G.Ell(144, 112, 4, 3), Color.White);
        });
        c.Flush();
        // Front half of the ring
        c.Add(G.Arc(128, 150, 96, 12, 0, 180), Pal.Arcane).Flat();
        c.Flush();
        c.Spark(36, 150, 10, Pal.Hex("#EAD9FF"));
        c.Spark(220, 150, 10, Pal.Hex("#EAD9FF"));
    }
}
