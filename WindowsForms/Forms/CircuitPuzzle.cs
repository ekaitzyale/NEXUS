using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsForms;

/// <summary>Rotating circuit puzzle. Connect the power source at left to the receiver at right.</summary>
public sealed class CircuitPuzzle : Form
{
    private const int North = 1, East = 2, South = 4, West = 8;
    private readonly int[,] pieces = new int[5, 5];
    private readonly Button[,] tiles = new Button[5, 5];
    private readonly Label feedback = new();
    public bool Solved { get; private set; }

    internal int Room { get; }

    public CircuitPuzzle() : this(3) { }

    internal CircuitPuzzle(int room)
    {
        Room = room;
        Text = "NEXUS · PANEL DE ENERGÍA";
        ClientSize = new Size(610, 720);
        MinimumSize = new Size(610, 720);
        MaximumSize = new Size(610, 720);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(7, 15, 29);
        ForeColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        var heading = new Label { Text = "RESTABLECER CIRCUITO", Font = new Font("Segoe UI", 21, FontStyle.Bold),
            ForeColor = Color.FromArgb(83, 220, 246), TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top, Height = 70 };
        Controls.Add(heading);
        var help = new Label { Text = "Haz clic para girar las conexiones. Une ENTRADA con SALIDA.",
            ForeColor = Color.LightSteelBlue, TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Top, Height = 45 };
        Controls.Add(help);
        var grid = new TableLayoutPanel { ColumnCount = 5, RowCount = 5, Size = new Size(475, 405),
            Location = new Point(67, 160), CellBorderStyle = TableLayoutPanelCellBorderStyle.Single };
        for (int i = 0; i < 5; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 20));
        }
        Controls.Add(grid);
        var source = new Label { Text = "ENTRADA  →", ForeColor = Color.LimeGreen, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
        source.SetBounds(67, 127, 200, 28); Controls.Add(source);
        var target = new Label { Text = "→  SALIDA", ForeColor = Color.Gold, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
        target.SetBounds(342, 127, 200, 28); Controls.Add(target);
        var entryArrow = new Label { Text = "➜", ForeColor = Color.LimeGreen, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 22, FontStyle.Bold) };
        int arrowTop = grid.Top + (grid.Height - 40) / 2;
        entryArrow.SetBounds(20, arrowTop, 46, 40); Controls.Add(entryArrow);
        var exitArrow = new Label { Text = "➜", ForeColor = Color.Orange, TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 22, FontStyle.Bold) };
        exitArrow.SetBounds(542, arrowTop, 46, 40); Controls.Add(exitArrow);
        var tip = new Label { Text = room == 3
                ? "Empieza en la flecha de ENTRADA. Alinea dos extremos vecinos.\nSigue las piezas iluminadas hasta la flecha de SALIDA."
                : "Sigue las piezas iluminadas. Si un ramal termina sin salida,\nrevisa las conexiones desde el otro extremo.",
            ForeColor = Color.LightSteelBlue, TextAlign = ContentAlignment.MiddleCenter };
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom, Height = 87, ColumnCount = 1, RowCount = 2,
            Padding = new Padding(16, 0, 16, 4), Margin = Padding.Empty
        };
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        footer.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        tip.Dock = DockStyle.Fill;
        footer.Controls.Add(tip, 0, 0);
        var initial = InitialLayout(room);
        for (int row = 0; row < 5; row++)
        for (int col = 0; col < 5; col++)
        {
            pieces[row, col] = initial[row, col];
            int r = row, c = col;
            var button = new Button { Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
                Margin = new Padding(2), BackColor = Color.FromArgb(18, 39, 60),
                ForeColor = Color.FromArgb(83, 220, 246), Font = new Font("Consolas", 28, FontStyle.Bold) };
            button.FlatAppearance.BorderColor = Color.FromArgb(52, 103, 135);
            button.Click += (_, _) => { pieces[r, c] = Rotate(pieces[r, c]); DrawTiles(); };
            tiles[row, col] = button;
            grid.Controls.Add(button, col, row);
        }
        feedback.Text = "ENERGÍA: DESCONECTADA";
        feedback.ForeColor = Color.Orange;
        feedback.TextAlign = ContentAlignment.MiddleCenter;
        feedback.Dock = DockStyle.Fill;
        footer.Controls.Add(feedback, 0, 1);
        Controls.Add(footer);
        DrawTiles();
    }

    internal static int[,] InitialLayout(int room)
    {
        // Rows encode the four connector bits N/E/S/W as hexadecimal digits.
        string[] rows = room switch
        {
            3  => ["55A55", "A555A", "5AA5A", "A555A", "55A55"],
            6  => ["9BE3E", "5C56B", "5CE6A", "696CE", "E9BA9"],
            10 => ["5ACCE", "39EED", "3DEB5", "675AD", "DCDEB"],
            14 => ["D977E", "ABE97", "6DFCA", "A7E65", "ADED3"],
            _ => throw new ArgumentOutOfRangeException(nameof(room))
        };
        var layout = new int[5, 5];
        for (int row = 0; row < 5; row++)
        for (int col = 0; col < 5; col++)
            layout[row, col] = Convert.ToInt32(rows[row][col].ToString(), 16);
        return layout;
    }

    private static int Rotate(int value) => ((value << 1) & 15) | ((value >> 3) & 1);
    private static string Symbol(int mask) => mask switch
    {
        5 => "│", 10 => "─", 3 => "└", 6 => "┌", 12 => "┐", 9 => "┘",
        7 => "├", 11 => "┴", 13 => "┤", 14 => "┬", 15 => "┼", _ => "·"
    };
    private void DrawTiles()
    {
        var powered = PoweredTiles();
        for (int row = 0; row < 5; row++)
        for (int col = 0; col < 5; col++)
        {
            tiles[row, col].Text = Symbol(pieces[row, col]);
            bool lit = powered[row, col];
            tiles[row, col].BackColor = lit ? Color.FromArgb(12, 105, 111) : Color.FromArgb(18, 39, 60);
            tiles[row, col].ForeColor = lit ? Color.White : Color.FromArgb(83, 220, 246);
        }
        if (!Connected()) return;
        Solved = true;
        feedback.Text = "CIRCUITO RESTABLECIDO";
        feedback.ForeColor = Color.LimeGreen;
        DialogResult = DialogResult.OK;
        Close();
    }
    private bool[,] PoweredTiles()
    {
        var seen = new bool[5, 5];
        if ((pieces[2, 0] & West) == 0) return seen;
        var queue = new Queue<(int r, int c)>();
        queue.Enqueue((2, 0)); seen[2, 0] = true;
        (int dr, int dc, int bit, int opposite)[] dirs =
        { (-1, 0, North, South), (0, 1, East, West), (1, 0, South, North), (0, -1, West, East) };
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            foreach (var (dr, dc, bit, opposite) in dirs)
            {
                int nr = r + dr, nc = c + dc;
                if (nr < 0 || nr >= 5 || nc < 0 || nc >= 5 || seen[nr, nc]) continue;
                if ((pieces[r, c] & bit) == 0 || (pieces[nr, nc] & opposite) == 0) continue;
                seen[nr, nc] = true; queue.Enqueue((nr, nc));
            }
        }
        return seen;
    }

    private bool Connected()
    {
        if ((pieces[2, 0] & West) == 0 || (pieces[2, 4] & East) == 0) return false;
        var seen = new bool[5, 5];
        var queue = new Queue<(int r, int c)>();
        queue.Enqueue((2, 0));
        seen[2, 0] = true;
        (int dr, int dc, int bit, int opposite)[] directions =
        {
            (-1, 0, North, South), (0, 1, East, West), (1, 0, South, North), (0, -1, West, East)
        };
        while (queue.Count > 0)
        {
            var (r, c) = queue.Dequeue();
            if (r == 2 && c == 4) return true;
            foreach (var (dr, dc, bit, opposite) in directions)
            {
                int nr = r + dr, nc = c + dc;
                if (nr < 0 || nr >= 5 || nc < 0 || nc >= 5 || seen[nr, nc]) continue;
                if ((pieces[r, c] & bit) == 0 || (pieces[nr, nc] & opposite) == 0) continue;
                seen[nr, nc] = true;
                queue.Enqueue((nr, nc));
            }
        }
        return false;
    }
}
