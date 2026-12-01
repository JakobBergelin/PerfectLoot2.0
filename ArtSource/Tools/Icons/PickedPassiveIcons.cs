// Icons of the passives picked by one class, one resource or everyone (PassiveSkill.Class and Resource).
using System;
using System.Drawing;

public static class PickedPassiveIcons
{
    const string Dir = "SkillIcons";

    public static void Register()
    {
        IconRegistry.Reg(Dir, "Prowl", Prowl);
        IconRegistry.Reg(Dir, "Alacrity", Alacrity);
        IconRegistry.Reg(Dir, "Surplus", Surplus);
        IconRegistry.Reg(Dir, "GlassCannon", GlassCannon);
        IconRegistry.Reg(Dir, "DeepFreeze", DeepFreeze);
        IconRegistry.Reg(Dir, "Executioner", Executioner);
        IconRegistry.Reg(Dir, "Transfusion", Transfusion);
        IconRegistry.Reg(Dir, "Slipstream", Slipstream);
        IconRegistry.Reg(Dir, "FleetFoot", FleetFoot);
        IconRegistry.Reg(Dir, "ElementalWard", ElementalWard);
        IconRegistry.Reg(Dir, "Retaliation", Retaliation);
        IconRegistry.Reg(Dir, "LingeringGrace", LingeringGrace);
        IconRegistry.Reg(Dir, "Steadfast", Steadfast);
        IconRegistry.Reg(Dir, "SoulHarvest", SoulHarvest);
        IconRegistry.Reg(Dir, "Ricochet", Ricochet);
        IconRegistry.Reg(Dir, "GiantSlayer", GiantSlayer);
        IconRegistry.Reg(Dir, "Expanse", Expanse);
        IconRegistry.Reg(Dir, "InnerFire", InnerFire);
        IconRegistry.Reg(Dir, "LongReach", LongReach);
        IconRegistry.Reg(Dir, "FrostBreaker", FrostBreaker);
        IconRegistry.Reg(Dir, "Brawn", Brawn);
        IconRegistry.Reg(Dir, "SteadyPulse", SteadyPulse);
        IconRegistry.Reg(Dir, "Bloodletting", Bloodletting);
    }

    static readonly Pal Glass = new Pal("#FFFFFF", "#CFEAF6", "#7EA4CC");
    static readonly Pal Mana = new Pal("#B8D8FF", "#4C8CF0", "#2448A8");

    // A crescent moon over three soft footprints walking away
    static void Prowl(Ic c)
    {
        Tiles.Shadow(c);
        c.Glow(176, 70, 80, Pal.Hex("#C4D4FF"), 110);
        c.Add(G.Crescent(176, 70, 46, 0.42f, 200), Pal.Mirror).Then(() => c.Gloss(162, 50, 8, 14, 20, 150));
        c.Flush();
        var foot = new Pal("#8C80B0", "#5E5284", "#382E56");
        c.Add(G.Rot(G.Ell(60, 206, 17, 26), -20, 60, 206), foot);
        c.Add(G.Rot(G.Ell(104, 160, 15, 23), -20, 104, 160), foot);
        c.Add(G.Rot(G.Ell(66, 112, 13, 20), -20, 66, 112), foot);
        c.Flush();
        c.Add(G.Rope(8, 150, 150, 214, 150), Pal.Shadow).Thin();
        c.Add(G.Rope(8, 140, 180, 226, 180), Pal.Shadow).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
    }

    // An hourglass whose sand runs fast, with speed arcs around it
    static void Alacrity(Ic c)
    {
        Tiles.Sapphire(c);
        c.Glow(128, 128, 108, Pal.Hex("#5C88E0"), 110);
        c.Add(G.Arc(128, 128, 104, 12, 200, 70), Pal.Sapphire).Thin();
        c.Add(G.Arc(128, 128, 104, 12, 20, 70), Pal.Sapphire).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
        c.Add(G.Poly(80, 58, 176, 58, 134, 128, 176, 198, 80, 198, 122, 128), Glass).Then(() =>
        {
            c.Fill(G.Poly(98, 70, 158, 70, 128, 104), Pal.Hex("#FFC870"));
            c.Fill(G.Poly(92, 190, 164, 190, 128, 150), Pal.Hex("#FFC870"));
            c.Fill(G.RR(125, 104, 6, 48, 2), Pal.Hex("#FFC870"));
        });
        c.Add(G.RR(66, 40, 124, 20, 8), Pal.Gold);
        c.Add(G.RR(66, 196, 124, 20, 8), Pal.Gold);
        c.Flush();
    }

    // A glowing orb spilling over, with a plus spark: more than it should give
    static void Surplus(Ic c)
    {
        Tiles.Teal(c);
        c.Glow(118, 140, 110, Pal.Hex("#5CF0D8"), 140);
        c.Add(G.Soft(46, 150, 64, 214, 128, 236, 192, 214, 210, 150), Pal.Bronze);
        c.Flush();
        c.Add(G.Circle(118, 128, 56), Pal.Teal).Then(() => c.Gloss(96, 104, 16, 9, -35, 190));
        c.Add(G.Drop(56, 196, 12), Pal.Teal);
        c.Add(G.Drop(188, 204, 10), Pal.Teal);
        c.Flush();
        c.Add(G.RR(184, 30, 16, 60, 6), Pal.Candle);
        c.Add(G.RR(162, 52, 60, 16, 6), Pal.Candle);
        c.Flush();
    }

    // A cannon of cracked glass firing
    static void GlassCannon(Ic c)
    {
        Tiles.Physical(c);
        c.Glow(196, 70, 70, Pal.Hex("#FFB040"), 160);
        c.Add(G.Rot(G.Flame(196, 96, 56, 70), 45, 196, 70), Pal.Fire).Flat();
        c.Flush();
        c.Add(G.Rot(G.RR(44, 104, 150, 56, 22), -40, 120, 132), Glass).Then(() =>
        {
            c.Gloss(96, 150, 34, 7, -40, 200);
            c.Ink2(4, 120, 110, 110, 136, 128, 148, 116, 170);
            c.Ink2(3, 128, 148, 148, 150);
        });
        c.Flush();
        c.Add(G.Circle(86, 194, 34), Pal.Wood).Then(() => c.Fill(G.Circle(86, 194, 10), Pal.Hex("#5E3A24")));
        c.Flush();
    }

    // A snowflake locked in a clock's ring: the freeze holds longer
    static void DeepFreeze(Ic c)
    {
        Tiles.Frost(c);
        c.Glow(128, 128, 112, Pal.Hex("#7FE6FF"), 140);
        c.Add(G.Arc(128, 128, 100, 14, -90, 300), Pal.Frost);
        c.Add(G.Poly(128, 14, 148, 36, 108, 36), Pal.Frost);
        c.Flush();
        for (int i = 0; i < 6; i++)
        {
            c.Add(G.Rot(G.RR(120, 52, 16, 76, 6), i * 60, 128, 128), Pal.Frost);
            c.Add(G.Rot(G.Poly(128, 70, 150, 54, 150, 66, 128, 84, 106, 66, 106, 54), i * 60, 128, 128), Pal.Frost);
        }
        c.Add(G.Circle(128, 128, 20), Pal.Mirror);
        c.Flush();
    }

    // A headsman's axe over a cracked, nearly empty heart
    static void Executioner(Ic c)
    {
        Tiles.Ruby(c);
        c.Glow(160, 160, 100, Pal.Hex("#D92F45"), 110);
        c.Add(G.Heart(162, 172, 54), Pal.Shadow).Then(() =>
        {
            c.Fill(G.Poly(120, 196, 204, 196, 162, 236), Pal.Hex("#D92F45"));
            c.Ink2(5, 162, 132, 150, 158, 170, 178, 158, 200);
        });
        c.Flush();
        c.Add(G.RR(58, 14, 16, 226, 6), Pal.Wood);
        c.Add(G.Poly(74, 36, 132, 6, 148, 30, 156, 62, 148, 94, 132, 118, 74, 88), Pal.Steel).Then(() => c.Gloss(112, 30, 14, 5, -20, 170));
        c.Flush();
    }

    // A drop of mana pouring into a heart
    static void Transfusion(Ic c)
    {
        Tiles.Sapphire(c);
        c.Glow(158, 160, 96, Pal.Hex("#FF5A6A"), 110);
        c.Glow(76, 80, 70, Pal.Hex("#5C9CFF"), 130);
        c.Add(G.Rope(14, 92, 104, 118, 130, 138, 140), Mana).Thin();
        c.Outer = 5;
        c.Flush();
        c.Outer = 7;
        c.Add(G.Drop(76, 86, 34), Mana).Then(() => c.Gloss(64, 80, 8, 13, 15, 200));
        c.Add(G.Heart(162, 168, 56), Pal.Blood).Then(() => c.Gloss(140, 140, 14, 8, -35, 190));
        c.Flush();
    }

    // Three chevrons rushing forward, charged with energy
    static void Slipstream(Ic c)
    {
        Tiles.Lightning(c);
        c.Glow(150, 128, 104, Pal.Hex("#FFE85A"), 130);
        for (int i = 0; i < 3; i++)
            c.Add(G.Bar(22, 40 + i * 58, 64, 88 + i * 58, 128, 40 + i * 58, 192), i == 2 ? Pal.Lightning : Pal.Mirror);
        c.Flush();
        c.Add(G.Bolt(176, 40, 60, 90), Pal.Lightning).Thin();
        c.Outer = 5;
        c.Flush();
        c.Outer = 7;
    }

    // A winged boot
    static void FleetFoot(Ic c)
    {
        Tiles.Teal(c);
        c.Glow(128, 132, 110, Pal.Hex("#5CF0D8"), 110);
        c.Add(G.Soft(150, 112, 218, 88, 236, 104, 214, 132, 166, 148), Pal.Mirror);
        c.Add(G.Soft(150, 132, 222, 128, 234, 146, 206, 164, 160, 164), Pal.Mirror);
        c.Flush();
        c.Add(G.Round(14, 66, 34, 138, 34, 140, 140, 196, 156, 220, 176, 220, 206, 56, 206, 58, 120), Pal.Leather).Then(() =>
        {
            c.Gloss(90, 70, 9, 24, 0, 120);
            c.Stroke(Pal.Hex("#5E3A24"), 7, 64, 60, 140, 60);
        });
        c.Add(G.RR(50, 202, 176, 22, 8), Pal.DarkLeather);
        c.Flush();
        c.Add(G.Rope(8, 14, 200, 34, 200), Pal.Teal).Thin();
        c.Add(G.Rope(8, 10, 164, 34, 164), Pal.Teal).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
    }

    // A shield split into fire, frost, lightning and poison
    static void ElementalWard(Ic c)
    {
        Tiles.Shadow(c);
        c.Glow(128, 128, 110, Pal.Hex("#C9A2FF"), 100);
        var shield = G.Soft(48, 40, 208, 40, 208, 130, 128, 226, 48, 130);
        c.Add(shield, Pal.Steel).Then(() =>
        {
            c.Fill(G.Poly(56, 48, 124, 48, 124, 124, 56, 124), Pal.Hex("#FF8A2A"));
            c.Fill(G.Poly(132, 48, 200, 48, 200, 124, 132, 124), Pal.Hex("#BFF3FF"));
            c.Fill(G.Poly(56, 132, 124, 132, 124, 210, 60, 140), Pal.Hex("#FFE85A"));
            c.Fill(G.Poly(132, 132, 200, 132, 196, 140, 132, 210), Pal.Hex("#9CFF4A"));
            c.Fill(G.RR(122, 40, 12, 186, 2), Pal.Hex("#D5DAE2"));
            c.Fill(G.RR(48, 122, 160, 12, 2), Pal.Hex("#D5DAE2"));
            c.Gloss(84, 70, 18, 8, -30, 150);
        });
        c.Flush();
    }

    // A round shield catching a blow, red fury bursting off it
    static void Retaliation(Ic c)
    {
        Tiles.Ruby(c);
        c.Glow(128, 128, 116, Pal.Hex("#FF5A3A"), 150);
        c.Add(G.Star(128, 128, 120, 70, 10, 0), Pal.Fire).Flat();
        c.Flush();
        c.Add(G.Circle(128, 128, 74), Pal.Iron).Then(() =>
        {
            c.Fill(G.Ring(128, 128, 74, 60), Pal.Hex("#A8701E"));
            c.Gloss(100, 96, 20, 10, -35, 150);
        });
        c.Add(G.Circle(128, 128, 22), Pal.Gold);
        c.Flush();
        c.Spark(46, 50, 16, Pal.Hex("#FFE0A0"));
        c.Spark(210, 206, 13, Pal.Hex("#FFE0A0"));
    }

    // A white feather in a warm halo, drifting slowly
    static void LingeringGrace(Ic c)
    {
        Tiles.Rose(c);
        c.Glow(128, 120, 116, Pal.Hex("#FFC870"), 150);
        c.Add(G.Ring(128, 120, 98, 86), Pal.Candle).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
        c.Add(G.Rot(G.Soft(128, 22, 160, 60, 164, 130, 140, 196, 128, 214, 116, 196, 92, 130, 96, 60), 30, 128, 120), Pal.Mirror).Then(() =>
        {
            c.Stroke(Pal.Hex("#A6B4CC"), 5, 164, 54, 92, 196);
            c.Gloss(140, 80, 8, 26, 30, 170);
        });
        c.Flush();
        c.Spark(52, 62, 12, Pal.Hex("#FFEFC4"));
        c.Spark(204, 196, 10, Pal.Hex("#FFEFC4"));
    }

    // A planted shield with a broken shackle falling off it
    static void Steadfast(Ic c)
    {
        Tiles.Physical(c);
        c.Glow(128, 112, 106, Pal.Hex("#FFD24A"), 110);
        c.Add(G.Soft(60, 30, 196, 30, 196, 132, 128, 210, 60, 132), Pal.Steel).Then(() =>
        {
            c.Fill(G.RR(120, 38, 16, 150, 2), Pal.Hex("#EEBB4A"));
            c.Fill(G.RR(72, 84, 112, 16, 2), Pal.Hex("#EEBB4A"));
            c.Gloss(90, 56, 16, 8, -30, 150);
        });
        c.Flush();
        c.Add(G.Rot(G.EllRing(58, 214, 24, 16, 9), -25, 58, 214), Pal.Iron);
        c.Add(G.Rot(G.Arc(196, 214, 22, 9, 200, 230), 0, 196, 214), Pal.Iron);
        c.Add(G.Rot(G.EllRing(122, 226, 18, 12, 8), 15, 122, 226), Pal.Iron);
        c.Flush();
    }

    // A scythe drawing in glowing souls
    static void SoulHarvest(Ic c)
    {
        Tiles.Arcane(c);
        c.Glow(150, 110, 108, Pal.Hex("#B57BFF"), 130);
        c.Add(G.Rot(G.RR(122, 36, 14, 208, 6), 28, 128, 140), Pal.Wood);
        c.Add(G.Crescent(150, 74, 70, 0.3f, 250), Pal.Silver).Then(() => c.Gloss(130, 30, 22, 5, -10, 160));
        c.Flush();
        var soul = new Pal("#F2E4FF", "#C9A2FF", "#8050CC");
        c.Add(G.Rot(G.Drop(60, 176, 16), 120, 60, 176), soul);
        c.Add(G.Rot(G.Drop(194, 196, 13), -110, 194, 196), soul);
        c.Add(G.Rot(G.Drop(72, 96, 11), 140, 72, 96), soul);
        c.Flush();
    }

    // An arrow glancing off a wall and flying on
    static void Ricochet(Ic c)
    {
        Tiles.Candle(c);
        c.Glow(128, 128, 104, Pal.Hex("#FFC870"), 110);
        c.Add(G.RR(16, 30, 40, 196, 8), Pal.Stone).Then(() =>
        {
            c.Ink2(4, 18, 90, 54, 90);
            c.Ink2(4, 18, 160, 54, 160);
        });
        c.Flush();
        c.Add(G.Bar(12, 210, 40, 62, 128, 210, 216), Pal.Candle).Thin();
        c.Add(G.Poly(232, 236, 196, 226, 222, 198), Pal.Steel);
        c.Outer = 5;
        c.Flush();
        c.Outer = 7;
        c.Spark(62, 128, 22, Color.White);
    }

    // A small sword raised against a huge horned skull
    static void GiantSlayer(Ic c)
    {
        Tiles.Ruby(c);
        c.Glow(128, 110, 110, Pal.Hex("#FF5A6A"), 110);
        c.Add(G.Soft(30, 30, 64, 70, 82, 100, 58, 96, 32, 70), Pal.Bone);
        c.Add(G.Soft(226, 30, 192, 70, 174, 100, 198, 96, 224, 70), Pal.Bone);
        c.Add(G.Soft(70, 80, 186, 80, 196, 150, 166, 190, 90, 190, 60, 150), Pal.Bone).Then(() =>
        {
            c.Fill(G.Ell(102, 128, 17, 19), Ic.Ink);
            c.Fill(G.Ell(154, 128, 17, 19), Ic.Ink);
            c.Fill(G.Poly(128, 146, 138, 166, 118, 166), Ic.Ink);
        });
        c.Flush();
        c.Add(G.Rot(G.Poly(120, 70, 128, 44, 136, 70, 136, 200, 120, 200), -35, 128, 170), Pal.Steel);
        c.Add(G.Rot(G.RR(98, 196, 60, 14, 6), -35, 128, 170), Pal.Gold);
        c.Add(G.Rot(G.RR(121, 208, 14, 34, 6), -35, 128, 170), Pal.Leather);
        c.Flush();
    }

    // An arcane eye sending out wider and wider rings
    static void Expanse(Ic c)
    {
        Tiles.Arcane(c);
        c.Glow(128, 128, 116, Pal.Hex("#B57BFF"), 140);
        c.Add(G.Ring(128, 128, 116, 104), Pal.Arcane).Thin();
        c.Add(G.Ring(128, 128, 88, 76), Pal.Arcane).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
        c.Add(G.Ell(128, 128, 54, 34), Pal.Mirror).Then(() =>
        {
            c.Fill(G.Circle(128, 128, 22), Pal.Hex("#8050CC"));
            c.Fill(G.Circle(128, 128, 10), Ic.Ink);
            c.Gloss(118, 118, 5, 4, 0, 220);
        });
        c.Flush();
    }

    // A flame bursting out of a cracked ice block
    static void InnerFire(Ic c)
    {
        Tiles.Frost(c);
        c.Glow(128, 140, 110, Pal.Hex("#FF8A2A"), 160);
        c.Add(G.Poly(30, 120, 76, 96, 92, 220, 40, 214), Pal.Frost);
        c.Add(G.Poly(226, 120, 180, 96, 164, 220, 216, 214), Pal.Frost);
        c.Add(G.Poly(70, 40, 110, 30, 100, 70), Pal.Frost).Thin();
        c.Add(G.Poly(186, 36, 160, 60, 196, 70), Pal.Frost).Thin();
        c.Flush();
        c.Add(G.Flame(128, 226, 104, 180), Pal.Fire).Then(() => c.Fill(G.Flame(128, 222, 50, 90), Pal.Hex("#FFF2A0")));
        c.Flush();
    }

    // A long halberd reaching out past its own arc
    static void LongReach(Ic c)
    {
        Tiles.Physical(c);
        c.Glow(180, 76, 90, Pal.Hex("#FFD24A"), 100);
        c.Add(G.Rope(8, 196, 18, 236, 18), Pal.Candle).Thin();
        c.Add(G.Rope(8, 238, 22, 238, 60), Pal.Candle).Thin();
        c.Outer = 4;
        c.Flush();
        c.Outer = 7;
        c.Add(G.Rot(G.RR(122, 40, 12, 214, 5), 45, 128, 128), Pal.Wood);
        c.Flush();
        c.Add(G.Rot(G.Poly(128, 2, 140, 36, 116, 36), 45, 128, 128), Pal.Steel);
        c.Add(G.Rot(G.Soft(134, 40, 176, 34, 178, 74, 134, 70), 45, 128, 128), Pal.Steel).Then(() => c.Gloss(182, 60, 10, 4, 45, 160));
        c.Flush();
    }

    // A golden invulnerable bubble holding inside a cracking block of ice
    static void FrostBreaker(Ic c)
    {
        Tiles.Frost(c);
        c.Glow(128, 128, 110, Pal.Hex("#FFD24A"), 150);
        c.Add(G.RR(40, 40, 176, 176, 18), Glass).Then(() =>
        {
            c.Gloss(80, 70, 26, 8, -30, 200);
            c.Ink2(5, 40, 150, 76, 140, 96, 162);
            c.Ink2(5, 216, 92, 186, 104, 170, 86);
        });
        c.Flush();
        c.Add(G.Ring(128, 128, 64, 52), Pal.Gold);
        c.Add(G.Circle(128, 128, 30), Pal.Candle).Then(() => c.Gloss(118, 116, 8, 5, -30, 220));
        c.Flush();
    }

    // A flexed arm, the bicep bulging, beside a big heart
    static void Brawn(Ic c)
    {
        Tiles.Ruby(c);
        c.Glow(80, 80, 90, Pal.Hex("#FF8C94"), 120);
        c.Add(G.Heart(72, 84, 46), Pal.Blood).Then(() => c.Gloss(54, 60, 10, 6, -35, 190));
        c.Flush();
        c.Add(G.Rope(46, 30, 216, 110, 210, 178, 206), Pal.Flesh);
        c.Add(G.Rope(42, 190, 210, 204, 160, 196, 112), Pal.Flesh);
        c.Add(G.Ell(112, 184, 46, 30), Pal.Flesh).Then(() => c.Gloss(100, 168, 16, 7, -10, 170));
        c.Add(G.Circle(194, 92, 32), Pal.Flesh);
        c.Flush();
    }

    // A heart with a perfectly flat, steady pulse line through it
    static void SteadyPulse(Ic c)
    {
        Tiles.Teal(c);
        c.Glow(128, 128, 110, Pal.Hex("#FF9CB8"), 120);
        c.Add(G.Heart(128, 132, 82), Pal.Rose).Then(() => c.Gloss(96, 92, 18, 10, -35, 190));
        c.Flush();
        c.Add(G.Bar(12, 8, 140, 92, 140, 108, 112, 124, 164, 140, 140, 248, 140), Pal.Mirror).Thin();
        c.Outer = 5;
        c.Flush();
        c.Outer = 7;
    }

    // A dagger with blood running off its edge
    static void Bloodletting(Ic c)
    {
        Tiles.Ruby(c);
        c.Glow(128, 128, 104, Pal.Hex("#D92F45"), 120);
        c.Add(G.Rot(G.Poly(128, 18, 144, 46, 144, 160, 112, 160, 112, 46), 30, 128, 140), Pal.Steel).Then(() => c.Gloss(140, 70, 5, 30, 30, 160));
        c.Add(G.Rot(G.RR(92, 156, 72, 16, 6), 30, 128, 140), Pal.Gold);
        c.Add(G.Rot(G.RR(120, 170, 16, 50, 6), 30, 128, 140), Pal.Leather);
        c.Flush();
        c.Add(G.Drop(70, 186, 15), Pal.Blood).Then(() => c.Gloss(64, 182, 4, 6, 15, 200));
        c.Add(G.Drop(46, 226, 10), Pal.Blood);
        c.Add(G.Drop(196, 196, 12), Pal.Blood);
        c.Flush();
    }
}
