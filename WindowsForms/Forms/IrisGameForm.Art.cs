using System.Drawing.Drawing2D;

namespace WindowsForms;

public sealed partial class IrisGameForm
{
    private static ArtPanel Portrait()
    {
        var art = new ArtPanel { BackColor = Background };
        art.Paint += (_, e) =>
        {
            var bounds = art.ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int scale = Math.Min(bounds.Width, bounds.Height) * 3 / 4;
            DrawCadet(g, bounds.Width * 0.41f, bounds.Height * 0.59f, scale);
            DrawOrb(g, bounds.Width * 0.68f, bounds.Height * 0.35f, scale * 0.5f);
        };
        return art;
    }

    private static Control FighterCard(string name, int hp, int maximum, int damage, bool robot, bool guardian = false)
    {
        var panel = new ArtPanel { Dock = DockStyle.Fill, BackColor = Surface, Margin = new Padding(5) };
        var color = robot ? Red : Cyan;
        var stats = Caption($"{name}\n{hp}/{maximum} HP   ·   DAÑO {damage}", 10, color);
        stats.Dock = DockStyle.Bottom;
        stats.Height = 51;
        panel.Controls.Add(stats);
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = panel.Width / 2f;
            float y = (panel.Height - stats.Height) / 2f;
            float size = Math.Min(guardian ? 150 : 85, Math.Min(panel.Width - 8, (panel.Height - stats.Height - 4) * 1.45f));
            if (size > 0)
            {
                if (guardian) DrawGuardian(g, x, y, size);
                else if (robot) DrawRobot(g, x, y, size);
                else DrawCadet(g, x, y, size);
            }
            using var border = new Pen(color);
            g.DrawRectangle(border, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        return panel;
    }

    private void PaintRoom(object? sender, PaintEventArgs e)
    {
        if (sender is not Panel map) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int tile = Math.Min((map.Width - 16) / 9, (map.Height - 16) / 7);
        if (tile < 8) return;
        int left = (map.Width - tile * 9) / 2;
        int top = (map.Height - tile * 7) / 2;

        using var wall = new SolidBrush(Color.FromArgb(42, 65, 85));
        using var wallInset = new SolidBrush(Color.FromArgb(18, 36, 54));
        using var floor = new SolidBrush(Color.FromArgb(21, 41, 59));
        using var alternateFloor = new SolidBrush(Color.FromArgb(24, 45, 66));
        using var grid = new Pen(Color.FromArgb(46, 75, 101));
        using var rail = new Pen(Color.FromArgb(34, 181, 214), Math.Max(1, tile / 18));
        Color fixtureAccent = Session.Room switch
        {
            4 or 6 => Color.Goldenrod,
            5 => Color.PaleTurquoise,
            _ => Cyan
        };
        using var fixtureLight = new Pen(fixtureAccent, Math.Max(1, tile / 22));

        for (int row = 0; row < 7; row++)
        {
            for (int column = 0; column < 9; column++)
            {
                var rect = new Rectangle(left + column * tile, top + row * tile, tile, tile);
                if (GameSession.IsWall(new Point(column, row)))
                {
                    g.FillRectangle(wall, rect);
                    rect.Inflate(-tile / 7, -tile / 7);
                    g.FillRectangle(wallInset, rect);
                    if ((row is 0 or 6) && column % 2 != 0)
                        g.DrawLine(rail, rect.Left, rect.Top, rect.Right, rect.Top);
                }
                else
                {
                    g.FillRectangle((row + column) % 2 == 0 ? floor : alternateFloor, rect);
                    g.DrawRectangle(grid, rect);
                    if (Session.IsFixture(new Point(column, row)))
                    {
                        rect.Inflate(-tile / 8, -tile / 8);
                        g.FillRectangle(wallInset, rect);
                        g.DrawRectangle(fixtureLight, rect);
                        if (Session.Room == 5)
                            g.DrawLine(fixtureLight, rect.Left, rect.Top + rect.Height / 3, rect.Right, rect.Top + rect.Height / 3);
                        else
                            g.DrawLine(fixtureLight, rect.Left, rect.Bottom, rect.Right, rect.Top);
                    }
                }
            }
        }

        PointF Center(Point point) => new(left + point.X * tile + tile / 2f, top + point.Y * tile + tile / 2f);
        void Symbol(Point point, string symbol, Color color)
        {
            var p = Center(point);
            int side = tile * 2 / 3;
            var rect = new Rectangle((int)p.X - side / 2, (int)p.Y - side / 2, side, side);
            using var border = new Pen(color, 2);
            using var font = new Font("Segoe UI", Math.Max(8, tile / 4), FontStyle.Bold);
            g.FillRectangle(wallInset, rect);
            g.DrawRectangle(border, rect);
            TextRenderer.DrawText(g, symbol, font, rect, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        Point target = Session.NextTask?.Position ?? GameSession.Exit;
        if (Session.Room != 18 || Session.NextTask is not null)
        {
            var center = Center(target);
            using var marker = new Pen(Color.Gold, 2) { DashStyle = DashStyle.Dash };
            float inset = tile * 0.44f;
            g.DrawRectangle(marker, center.X - inset, center.Y - inset, inset * 2, inset * 2);
        }
        if (Session.Room != 18) Symbol(GameSession.Exit, "»", Session.CanExit ? Cyan : Color.Orange);
        if (Session.HasTerminal)
            Symbol(GameSession.Terminal, "≡", Cyan);
        if (Session.HasKit && !Session.KitCollected)
            Symbol(GameSession.Kit, "+", Color.SpringGreen);
        foreach (var enemy in Session.ActiveEnemies())
        {
            var robot = Center(enemy.Position);
            if (enemy.Id == "guardian-01") DrawGuardian(g, robot.X, robot.Y, tile);
            else DrawRobot(g, robot.X, robot.Y, tile);
        }
        if (Session.HasCircuit)
            Symbol(Session.CircuitPosition, "⌁", Session.CircuitRestored ? Color.SpringGreen : Cyan);
        if (Session.Room == 7 && !Session.ChipCollected)
            Symbol(GameSession.Chip, "▣", Color.SpringGreen);
        if (Session.Room == 13)
            Symbol(GameSession.Device, "⌁", Session.InvestigationComplete ? Color.SpringGreen : Cyan);
        if (Session.HasGenerator)
            Symbol(GameSession.Generator, "ϟ", Session.GeneratorDisabled ? Color.SpringGreen : Color.Orange);
        if (Session.Room == 18)
            Symbol(GameSession.Device, "◇", Color.Orange);

        var player = Center(Session.Position);
        DrawOrb(g, player.X - tile * 0.36f, player.Y - tile * 0.29f, tile * 0.46f);
        DrawCadet(g, player.X, player.Y, tile);
    }

    private static void DrawCadet(Graphics g, float x, float y, float size)
    {
        using var shadow = new SolidBrush(Color.FromArgb(160, 5, 13, 23));
        using var armor = new SolidBrush(Color.FromArgb(228, 235, 242));
        using var plates = new SolidBrush(Color.FromArgb(115, 142, 162));
        using var visor = new SolidBrush(Cyan);
        using var rim = new Pen(Color.FromArgb(30, 52, 72), Math.Max(1, size / 35));
        g.FillEllipse(shadow, x - size * 0.33f, y + size * 0.11f, size * 0.66f, size * 0.22f);
        var body = new RectangleF(x - size * 0.29f, y - size * 0.03f, size * 0.58f, size * 0.31f);
        g.FillEllipse(plates, body);
        g.DrawEllipse(rim, body);
        g.FillRectangle(armor, x - size * 0.12f, y + size * 0.05f, size * 0.24f, size * 0.23f);
        var helmet = new RectangleF(x - size * 0.18f, y - size * 0.31f, size * 0.36f, size * 0.38f);
        g.FillEllipse(armor, helmet);
        g.DrawEllipse(rim, helmet);
        g.FillEllipse(shadow, x - size * 0.16f, y - size * 0.20f, size * 0.32f, size * 0.15f);
        g.FillEllipse(visor, x - size * 0.12f, y - size * 0.18f, size * 0.24f, size * 0.08f);
    }

    private static void DrawOrb(Graphics g, float x, float y, float size)
    {
        using var halo = new SolidBrush(Color.FromArgb(54, Cyan));
        using var outer = new SolidBrush(Color.FromArgb(29, 67, 94));
        using var core = new SolidBrush(Cyan);
        using var highlight = new SolidBrush(Color.Azure);
        g.FillEllipse(halo, x - size / 2, y - size / 2, size, size);
        g.FillEllipse(outer, x - size * 0.32f, y - size * 0.32f, size * 0.64f, size * 0.64f);
        g.FillEllipse(core, x - size * 0.21f, y - size * 0.21f, size * 0.42f, size * 0.42f);
        g.FillEllipse(highlight, x - size * 0.13f, y - size * 0.12f, size * 0.15f, size * 0.15f);
    }

    private static void DrawRobot(Graphics g, float x, float y, float size)
    {
        using var legs = new Pen(Color.FromArgb(167, 44, 60), Math.Max(2, size / 13));
        using var shell = new SolidBrush(Color.FromArgb(127, 26, 42));
        using var core = new SolidBrush(Red);
        foreach (int side in new[] { -1, 1 })
        {
            for (int leg = -1; leg <= 1; leg++)
            {
                PointF[] points =
                [
                    new(x + side * size * 0.12f, y + leg * size * 0.11f),
                    new(x + side * size * 0.29f, y + leg * size * 0.18f - size * 0.03f),
                    new(x + side * size * 0.38f, y + leg * size * 0.23f + size * 0.04f)
                ];
                g.DrawLines(legs, points);
            }
        }
        g.FillEllipse(shell, x - size * 0.23f, y - size * 0.26f, size * 0.46f, size * 0.52f);
        g.FillEllipse(core, x - size * 0.105f, y - size * 0.105f, size * 0.21f, size * 0.21f);
    }

    private static void DrawGuardian(Graphics g, float x, float y, float size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size, size);
        using var armor = new SolidBrush(Color.FromArgb(79, 106, 128));
        using var dark = new SolidBrush(Color.FromArgb(23, 35, 49));
        using var recess = new SolidBrush(Color.FromArgb(10, 19, 29));
        using var edge = new Pen(Color.FromArgb(125, 156, 178), .013f);
        using var glow = new SolidBrush(Color.FromArgb(95, 228, 32, 48));
        using var red = new SolidBrush(Color.FromArgb(255, 53, 69));
        using var highlight = new SolidBrush(Color.FromArgb(255, 194, 173));

        g.FillEllipse(recess, -.44f, .27f, .88f, .18f);
        foreach (int side in new[] { -1, 1 })
        {
            Plate(dark, side, [new(.10f, .12f), new(.28f, .12f), new(.33f, .33f),
                new(.29f, .43f), new(.10f, .43f), new(.08f, .33f)]);
            Plate(armor, side, [new(.30f, -.14f), new(.42f, -.14f), new(.48f, -.06f),
                new(.46f, .24f), new(.39f, .30f), new(.28f, .24f)]);
            Plate(armor, side, [new(.20f, -.32f), new(.37f, -.32f), new(.48f, -.23f),
                new(.45f, -.13f), new(.25f, -.10f), new(.19f, -.18f)]);
            for (int i = 0; i < 3; i++)
                g.DrawLine(edge, side * .35f, .02f + i * .045f, side * .43f, .02f + i * .045f);
        }

        Plate(dark, 1, [new(-.28f, -.19f), new(.28f, -.19f), new(.34f, -.05f),
            new(.24f, .22f), new(.13f, .31f), new(-.13f, .31f), new(-.24f, .22f), new(-.34f, -.05f)]);
        Plate(armor, 1, [new(-.15f, -.41f), new(.15f, -.41f), new(.22f, -.33f),
            new(.17f, -.21f), new(-.17f, -.21f), new(-.22f, -.33f)]);
        g.FillRectangle(recess, -.16f, -.34f, .32f, .065f);
        g.FillRectangle(red, -.13f, -.32f, .26f, .025f);
        g.FillEllipse(glow, -.19f, -.13f, .38f, .38f);
        g.FillEllipse(recess, -.144f, -.084f, .288f, .288f);
        g.DrawEllipse(edge, -.144f, -.084f, .288f, .288f);
        g.FillEllipse(red, -.104f, -.044f, .208f, .208f);
        g.FillEllipse(highlight, -.049f, .011f, .098f, .098f);
        g.Restore(state);

        void Plate(Brush brush, int side, PointF[] vertices)
        {
            for (int i = 0; i < vertices.Length; i++) vertices[i].X *= side;
            g.FillPolygon(brush, vertices);
            g.DrawPolygon(edge, vertices);
        }
    }

    private static void PaintShip(object? sender, PaintEventArgs e)
    {
        if (sender is not Control panel || panel.Width < 1 || panel.Height < 1) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = panel.ClientRectangle;
        using var space = new LinearGradientBrush(rect, Background, Color.FromArgb(10, 48, 71), 60);
        g.FillRectangle(space, rect);
        using var stars = new SolidBrush(Color.FromArgb(125, 189, 222));
        for (int i = 1; i < 74; i++)
            g.FillEllipse(stars, rect.Width * (i * 43 % 101) / 101f, rect.Height * (i * 67 % 103) / 103f, 2, 2);

        var state = g.Save();
        float scale = Math.Min(rect.Width * .94f / 1000, rect.Height * .88f / 480);
        g.TranslateTransform(rect.Width / 2f, rect.Height / 2f);
        g.ScaleTransform(scale, scale);
        g.TranslateTransform(-962, -604);

        using var deck = new SolidBrush(Color.FromArgb(17, 51, 72));
        using var flank = new SolidBrush(Color.FromArgb(10, 34, 52));
        using var recess = new SolidBrush(Color.FromArgb(7, 23, 38));
        using var rim = new SolidBrush(Color.FromArgb(24, 66, 89));
        using var light = new SolidBrush(Color.FromArgb(40, 216, 240));
        using var glass = new SolidBrush(Color.FromArgb(24, 175, 205));
        using var reflection = new SolidBrush(Color.FromArgb(112, 231, 247));
        using var edge = new Pen(Cyan, 2.7f) { LineJoin = LineJoin.Round };
        using var seam = new Pen(Color.FromArgb(52, 139, 166), 1.5f);

        Plate(flank, [new(640, 639), new(681, 595), new(873, 528), new(873, 500),
            new(993, 485), new(1047, 458), new(1047, 408), new(1194, 386), new(1211, 436),
            new(1110, 544), new(737, 690)]);
        Plate(deck, [new(874, 500), new(884, 489), new(953, 465), new(993, 485), new(924, 511)]);
        Plate(deck, [new(1047, 408), new(1057, 398), new(1153, 365), new(1194, 386), new(1099, 421)]);
        Plate(recess, [new(1102, 386), new(1137, 373), new(1154, 380), new(1117, 394)], seam);
        DrawOrb(g, 939, 474, 55);

        Plate(flank, [new(462, 792), new(501, 807), new(1347, 483), new(1406, 521),
            new(1394, 574), new(1272, 660), new(768, 824), new(752, 820), new(662, 840),
            new(595, 818), new(502, 844), new(462, 824)]);
        Plate(deck, [new(462, 792), new(592, 660), new(1154, 453), new(1268, 406),
            new(1416, 412), new(1459, 438), new(1439, 480), new(1352, 517),
            new(555, 782), new(501, 811)]);
        g.DrawLine(edge, 501, 811, 502, 844);
        Plate(recess, [new(530, 747), new(616, 660), new(771, 605), new(842, 639),
            new(736, 676), new(692, 728), new(565, 767)], edge);
        Plate(glass, [new(538, 741), new(621, 663), new(660, 679), new(712, 679),
            new(679, 721), new(572, 756)]);
        g.FillPolygon(reflection, [new(545, 735), new(621, 667), new(655, 681), new(625, 698), new(573, 749)]);
        Plate(deck, [new(898, 587), new(911, 575), new(1062, 522), new(1098, 522),
            new(1130, 538), new(1132, 550), new(1118, 564), new(966, 618), new(924, 619), new(897, 605)], seam);

        g.FillEllipse(flank, 1177, 379, 282, 209);
        g.DrawArc(edge, 1177, 379, 282, 209, 0, 180);
        Plate(light, [new(1382, 511), new(1422, 493), new(1455, 469), new(1451, 490),
            new(1424, 513), new(1382, 532)], seam);
        g.FillEllipse(rim, 1177, 371, 267, 109);
        g.DrawEllipse(edge, 1177, 371, 267, 109);
        g.FillEllipse(flank, 1205, 380, 205, 83);
        g.FillEllipse(deck, 1218, 374, 177, 67);
        g.DrawEllipse(edge, 1218, 374, 177, 67);
        g.FillEllipse(light, 1259, 374, 94, 46);
        g.FillEllipse(reflection, 1275, 379, 24, 10);

        Plate(flank, [new(1191, 611), new(1250, 625), new(1402, 577), new(1402, 643),
            new(1250, 700), new(1191, 673)]);
        Plate(deck, [new(1191, 611), new(1201, 600), new(1340, 550), new(1391, 573),
            new(1402, 587), new(1250, 627)]);
        g.DrawLine(edge, 1250, 627, 1250, 700);
        Plate(recess, [new(1285, 574), new(1310, 565), new(1329, 574), new(1303, 584)], seam);
        Plate(light, [new(1273, 645), new(1377, 605), new(1377, 625), new(1273, 665)], seam);

        Plate(deck, [new(900, 769), new(1080, 705), new(1096, 712), new(1111, 730),
            new(1113, 749), new(1106, 766), new(921, 838)]);
        g.DrawLine(seam, 918, 796, 1105, 727);
        g.FillEllipse(flank, 880, 768, 57, 74);
        g.DrawEllipse(edge, 880, 768, 57, 74);
        g.FillEllipse(light, 891, 787, 29, 39);
        g.FillEllipse(reflection, 897, 794, 11, 16);
        Viewports(663, 787);
        Viewports(985, 689);
        g.Restore(state);

        void Plate(Brush fill, PointF[] points, Pen? outline = null)
        {
            g.FillPolygon(fill, points);
            g.DrawPolygon(outline ?? edge, points);
        }

        void Viewports(float x, float y)
        {
            for (int i = 0; i < 3; i++, x += 42, y -= 14)
                Plate(light, [new(x, y), new(x + 34, y - 11), new(x + 34, y + 2), new(x, y + 13)], seam);
        }
    }

    private static void PaintHolographicFrame(object? sender, PaintEventArgs e)
    {
        if (sender is not Control panel || panel.Width < 50 || panel.Height < 50) return;
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        int right = panel.Width - 7;
        int bottom = panel.Height - 7;
        Point[] outline = [new(6, 24), new(24, 6), new(right - 18, 6), new(right, 24),
            new(right, bottom - 18), new(right - 18, bottom), new(24, bottom), new(6, bottom - 18)];
        using var halo = new Pen(Color.FromArgb(58, Cyan), 8);
        using var edge = new Pen(Cyan, 2);
        graphics.DrawPolygon(halo, outline);
        graphics.DrawPolygon(edge, outline);
    }
}
