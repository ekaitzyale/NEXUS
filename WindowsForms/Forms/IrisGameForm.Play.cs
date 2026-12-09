namespace WindowsForms;

public sealed partial class IrisGameForm
{
    private Label? explorationHud;
    private string? explorationFeedback;
    private string EnemyName => combatEnemy?.Name ?? throw new InvalidOperationException();

    private void Speak(int room, string trigger)
    {
        var line = catalog.Line(Session.Phase, room, trigger);
        if (Session.SeenEvents.Contains(line.Id) || Session.PendingEvents.Contains(line.Id)) return;
        audio.QueueVoice(line.Id, interrupt: line.Blocking);
        if (line.Blocking)
        {
            using var dialog = Hologram("JARVIS", line.Text, "CONTINUAR", portrait: true);
            dialog.ShowDialog(this);
            audio.StopVoice();
            Session.SeenEvents.Add(line.Id);
        }
        else
        {
            Session.PendingEvents.Add(line.Id);
            refreshNarrative?.Invoke();
        }
    }

    private void AddNarrative(Control page, bool combatHistory = false)
    {
        var panel = new Panel { Dock = DockStyle.Right, Width = combatHistory ? 250 : 330, BackColor = Surface, BorderStyle = BorderStyle.FixedSingle };
        var art = Portrait();
        art.Height = 82;
        art.Dock = DockStyle.Top;
        var header = Caption("JARVIS", 17, Cyan);
        header.Dock = DockStyle.Top;
        header.Height = 35;
        var text = new TextBox
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Surface, ForeColor = Color.White,
            Multiline = true, ReadOnly = true, Margin = new Padding(10), TabStop = false
        };
        var padded = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8) };
        padded.Controls.Add(text);
        var next = Button("CONTINUAR", () =>
        {
            var id = Session.PendingEvents[0];
            audio.SkipVoice(id);
            Session.PendingEvents.RemoveAt(0);
            Session.SeenEvents.Add(id);
            refreshNarrative?.Invoke();
            board?.Focus();
        });
        next.Dock = DockStyle.Bottom;
        panel.Controls.Add(padded);
        panel.Controls.Add(next);
        if (combatHistory)
        {
            var context = Caption("HISTORIAL NARRATIVO", 9, Muted);
            context.Dock = DockStyle.Top;
            context.Height = 27;
            panel.Controls.Add(context);
        }
        panel.Controls.Add(header);
        panel.Controls.Add(art);
        page.Controls.Add(panel);
        panel.SendToBack();

        refreshNarrative = () =>
        {
            var lines = Session.PendingEvents.Select(catalog.FindLine).OfType<JarvisLine>().ToArray();
            panel.Visible = lines.Length > 0;
            text.Text = string.Join(Environment.NewLine + Environment.NewLine, lines.Select(line => line.Text));
            text.ScrollBars = ScrollBars.Vertical;
        };
        refreshNarrative();
    }

    private void Explore()
    {
        explorationFeedback = null;
        audio.SetMusic(MusicContext.Exploration);
        var definition = catalog.Room(Session.Room);
        var page = Page($"FASE {definition.Phase} · {PhaseNames[definition.Phase]}  /  SALA {definition.Number:00}", definition.Name);
        var footer = Bar(page);
        var labels = catalog.Labels("EXPLORACION");
        interactHint = Caption("", 10, Muted);
        interactHint.Size = new Size(310, 44);
        footer.Controls.Add(interactHint);
        faceEnemy = Button(labels[6], BeginEncounter, 145, Red);
        footer.Controls.Add(faceEnemy);
        footer.Controls.Add(InventoryButton());
        footer.Controls.Add(Button(labels[7], Pause, 135));
        footer.Controls.Add(Button("AYUDA (F1)", GameplayHelp, 110));

        explorationHud = Caption("", 11, Cyan);
        explorationHud.Dock = DockStyle.Top;
        explorationHud.Height = 97;
        page.Controls.Add(explorationHud);

        board = new ArtPanel { Dock = DockStyle.Fill, TabStop = true, AccessibleName = definition.Name };
        board.Paint += PaintRoom;
        page.Controls.Add(board);
        AddNarrative(page);
        board.BringToFront();
        footer.SendToBack();
        explorationHud.SendToBack();
        ObserveRoom();
        UpdateExploration();
        board.Focus();
    }

    private void ObserveRoom()
    {
        if (Session.Room == 1)
        {
            if (!Session.KitCollected && Session.InReach(GameSession.Kit)) Speak(1, "evento_kit");
            if (Session.KitCollected && Session.InReach(GameSession.Exit)) Speak(1, "evento_salida");
        }
        else if (Session.Room == 2 && Session.ActiveEnemies().Any()) Speak(2, "evento_enemigo");
        else if (Session.HasCircuit && !Session.CircuitRestored && Session.IsAdjacent(Session.CircuitPosition))
            Speak(Session.Room, "evento_circuito");
        else if (Session.Room == 4)
        {
            Speak(4, "evento_entrada");
            if (Session.IsAdjacent(GameSession.Terminal)) Speak(4, "evento_registro");
        }
        else if (Session.Room == 5) Speak(5, "evento_entrada");
        else if (Session.Room == 7 && !Session.ChipCollected && Session.InReach(GameSession.Chip))
            Speak(7, "evento_chip");
        else if (Session.Room == 8) Speak(8, "evento_acceso");
        else if (Session.Room == 9) Speak(9, "evento_suministros");
        else if (Session.Room == 11) Speak(11, "evento_alerta");
        else if (Session.Room == 12) Speak(12, "evento_archivos");
        else if (Session.HasGenerator && !Session.GeneratorDisabled) Speak(Session.Room, "evento_generador");
        else if (Session.Room == 17 && Session.ActiveEnemies().Any()) Speak(17, "evento_jefe");
        else if (Session.Room == 18 && Session.IsAdjacent(GameSession.Device)) Speak(18, "evento_nucleo");
    }

    private void UpdateExploration()
    {
        var labels = catalog.Labels("EXPLORACION");
        var pending = Session.PendingTasks().ToArray();
        string objective = pending.Length == 0 ? "Salida habilitada · Acércate a la puerta."
            : "Pendiente: " + string.Join(" · ", pending.GroupBy(task => task.Name)
                .Select(group => group.Count() == 1 ? group.Key : $"{group.Key} ×{group.Count()}"));
        string optional = Session.HasTerminal ? "Opcional: terminal · Documentos en el inventario (I)." : "";
        if (Session.HasKit && !Session.KitCollected && Session.Room is 14 or 16)
            optional += "  Botiquín opcional.";
        string status = Session.Room == 18 ? "Fin de misión en el núcleo." :
            Session.CanExit ? "Salida habilitada." : "Salida bloqueada.";
        explorationHud!.Text = $"{Session.Name}    ·    {labels[1]} {Session.Hp}/100    ·    {labels[2]} {CombatTurn.PlayerDamage}"
            + $"    ·    {labels[3]} {Session.Kits}/5    ·    JARVIS {Session.Charges}/6"
            + (Session.ChipCollected ? "    ·    CHIP DE INFORMACIÓN\n" : "\n")
            + $"{objective}   {status}\n{optional}\n{explorationFeedback}";
        interactHint!.Text = $"WASD / FLECHAS\n{ExplorationPrompt()}";
        faceEnemy!.Visible = Session.AdjacentEnemy() is not null;
        board?.Invalidate();
    }

    private string ExplorationPrompt()
    {
        if (Session.HasTerminal && Session.IsAdjacent(GameSession.Terminal)) return "E · Leer terminal (opcional)";
        if (Session.HasKit && !Session.KitCollected && Session.InReach(GameSession.Kit))
            return Session.Kits == GameSession.MaxKits ? "Inventario lleno · Máximo 5 botiquines" : "E · Recoger botiquín";
        if (Session.AdjacentEnemy() is not null) return "Selecciona ENFRENTAR para combatir";
        if (Session.NextTask is { } task)
        {
            if (task.OnTile ? Session.InReach(task.Position) : Session.IsAdjacent(task.Position))
                return $"E · {task.Action}";
            if (Session.InReach(GameSession.Exit) && Session.Room != 18) return "Salida bloqueada · Revisa los requisitos";
            return $"Acércate a: {task.Name}";
        }
        return Session.InReach(GameSession.Exit) ? "E · Abrir puerta" : "Acércate a la puerta señalada";
    }

    private void Interact()
    {
        if (Session.HasTerminal && Session.IsAdjacent(GameSession.Terminal))
        {
            foreach (var document in catalog.Documents(Session.Room))
            {
                OpenDocument(document);
                Session.ReadDocument(document.Id);
            }
        }
        else if (Session.HasKit && !Session.KitCollected && Session.InReach(GameSession.Kit))
        {
            Session.CollectKit();
            explorationFeedback = Session.KitCollected
                ? "Botiquín recogido · I para consultar · Recupera hasta 30 HP · Máximo 5."
                : "Inventario lleno. Si te falta salud, usa un botiquín desde el inventario (I).";
        }
        else if (Session.HasCircuit && !Session.CircuitRestored && Session.IsAdjacent(Session.CircuitPosition))
        {
            using var puzzle = new CircuitPuzzle(Session.Room);
            if (puzzle.ShowDialog(this) == DialogResult.OK && puzzle.Solved)
            {
                Session.RestoreCircuit();
                explorationFeedback = Session.CanExit
                    ? "Circuito restablecido · Salida habilitada."
                    : "Circuito restablecido · Aún quedan requisitos para salir.";
            }
        }
        else if (Session.Room == 7 && !Session.ChipCollected && Session.InReach(GameSession.Chip))
        {
            Session.CollectChip();
            explorationFeedback = "Chip recogido · Abre el acceso de Seguridad en la Fase 2.";
        }
        else if (Session.Room == 13 && !Session.InvestigationComplete && Session.Investigate())
        {
            Speak(13, "evento_revelacion");
        }
        else if (Session.HasGenerator && Session.DisableGenerator())
        {
            Speak(Session.Room, "evento_ok");
        }
        else if (Session.Room == 18 && Session.CompleteMission())
        {
            audio.SetMusic(MusicContext.Ending);
            Speak(18, "evento_final_registros");
            Speak(18, "evento_final_tripulacion");
            Speak(18, "evento_final_anomalia");
            Speak(18, "evento_final_traslado");
            Speak(18, "evento_final_senal");
            Speak(18, "evento_final");
            MissionCompleteScreen();
            return;
        }
        else if (Session.Room != 18 && Session.InReach(GameSession.Exit))
        {
            if (!Session.CanExit) explorationFeedback = "Salida bloqueada · Completa los requisitos indicados arriba.";
            else if (Session.Advance())
            {
                audio.StopVoice();
                Session.SeenEvents.UnionWith(Session.PendingEvents);
                Session.PendingEvents.Clear();
                if (Session.PhaseComplete)
                {
                    Speak(Session.Room, "evento_fin");
                    PhaseCompleteScreen();
                }
                else Explore();
                return;
            }
        }

        UpdateExploration();
        board?.Focus();
    }

    private void BeginEncounter()
    {
        if (Session.AdjacentEnemy() is not { } enemy) return;
        combatEnemy = enemy;
        SetCombatMusic();
        combat = new CombatTurn(Session.Hp, Session.Kits, Session.Charges, enemy.MaxHp, enemy.Damage,
            Session.RequiresTutorialCharge);
        if (Session.RequiresTutorialCharge)
        {
            Speak(2, "evento_pa");
        }
        CombatScreen();
    }

    private static string ActionText(CombatAction action) => action switch
    {
        CombatAction.Attack => "ATACAR",
        CombatAction.Defend => "DEFENDER",
        CombatAction.Reserve => "RESERVAR",
        CombatAction.UseKit => "USAR KIT",
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private void GameplayHelp()
    {
        using var dialog = Hologram("JARVIS · AYUDA TÁCTICA", """
            EXPLORACIÓN
            WASD o flechas para moverte. Acércate al objetivo marcado y usa E para interactuar. I abre el inventario. Los terminales son opcionales.

            PUNTOS DE ACCIÓN (PA)
            Empiezas con 3 PA básicos. Cada acción cuesta 1 PA. Asigna todos para finalizar. El máximo de 10 incluye las acciones programadas.

            ATACAR: 20 HP si el enemigo no bloquea.
            DEFENDER: puede bloquear un ataque enemigo.
            RESERVAR: +1 PA para el próximo turno.
            USAR KIT: cura hasta 30 HP antes del daño rival al resolver.
            DESHACER: devuelve el último PA asignado. Las cargas confirmadas no se devuelven.

            JARVIS
            Cada carga añade 1 PA al turno actual. Usa una en el entrenamiento y conserva las demás para la misión.

            SUPERVIVENCIA
            Puedes llevar 5 botiquines. En exploración, USAR cura sin gastar PA. En combate, usa la acción USAR KIT. Combina ataques y defensas para conservar salud.

            CIRCUITOS
            Gira piezas para unir ENTRADA y SALIDA. Dos extremos vecinos deben coincidir. Sigue las conexiones iluminadas.
            """, "CERRAR");
        dialog.ShowDialog(this);
    }

    private void CombatScreen()
    {
        SetCombatMusic();
        var labels = catalog.Labels("COMBATE");
        var page = Page("COMBATE", $"{EnemyName}  /  TURNO {Encounter.Number}");
        var layout = CombatGrid(1, Row(100), Row(66), Row(53), Row(122), new RowStyle(SizeType.Percent, 100), Row(65));
        layout.Name = "CombatLayout";
        page.Controls.Add(layout);
        AddNarrative(page, combatHistory: true);

        var cards = CombatGrid(2, new RowStyle(SizeType.Percent, 100));
        cards.Controls.Add(FighterCard("CADETE", Encounter.Hp, GameSession.MaxHp, CombatTurn.PlayerDamage, false), 0, 0);
        cards.Controls.Add(FighterCard(EnemyName, Encounter.EnemyHp, Encounter.EnemyMaxHp, Encounter.EnemyDamage,
            robot: true, guardian: combatEnemy?.Id == "guardian-01"), 1, 0);
        layout.Controls.Add(cards, 0, 0);

        int jarvisPa = Session.Charges - Encounter.Charges;
        int reservePa = Encounter.TotalPa - CombatTurn.BasePa - jarvisPa;
        var points = CombatGrid(1, Row(23), Row(21), Row(20));
        points.BackColor = Surface;
        points.Controls.Add(CombatLabel($"PA TOTALES {Encounter.TotalPa}   ·   PA DISPONIBLES {Encounter.RemainingPa}   ·   ASIGNADOS {Encounter.Actions.Count}/{Encounter.TotalPa}", Cyan));
        points.Controls.Add(CombatLabel($"{CombatTurn.BasePa} básicos   ·   {reservePa} de reserva   ·   {jarvisPa} de JARVIS   ·   MÁXIMO {CombatTurn.MaxPa} POR TURNO", Muted, 9));
        var segments = CombatGrid(CombatTurn.MaxPa, new RowStyle(SizeType.Percent, 100));
        segments.Padding = new Padding(8, 0, 8, 2);
        for (int i = 0; i < CombatTurn.MaxPa; i++)
        {
            bool assigned = i < Encounter.Actions.Count;
            bool available = i < Encounter.TotalPa;
            var segment = CombatLabel(available ? (assigned ? "✓" : "•") : "–",
                available && !assigned ? Background : Muted, 9);
            segment.BackColor = assigned ? Background : available ? Cyan : Color.FromArgb(25, 47, 65);
            segment.Margin = new Padding(2, 0, 2, 0);
            segments.Controls.Add(segment, i, 0);
        }
        points.Controls.Add(segments);
        layout.Controls.Add(points, 0, 1);

        bool firstAction = Encounter.NeedsTutorialCharge && Encounter.Actions.Count == 0;
        bool demonstrateJarvis = Encounter.NeedsTutorialCharge && !firstAction;
        string instruction = firstAction ? "PASO 1 — Selecciona una acción de combate"
            : demonstrateJarvis ? "PASO 2 — Activa la ventaja táctica de JARVIS"
            : Encounter.CanResolve ? (Session.RequiresTutorialCharge ? "PASO 4 — Finaliza el turno" : "PLAN LISTO — Finaliza el turno")
            : Session.RequiresTutorialCharge ? "PASO 3 — Asigna los PA restantes" : "PLANIFICA TU TURNO";
        string guidance = firstAction ? "Cada punto de acción (PA) permite programar una acción."
            : demonstrateJarvis ? "Confirma una sola carga. Añade 1 PA al turno actual."
            : Session.RequiresTutorialCharge && jarvisPa > 0 ? $"Carga aplicada. Conservas {Encounter.Charges} para la misión."
            : Encounter.CanResolve ? "Revisa tu plan antes de resolverlo."
            : "Puedes combinar ataque, defensa y reserva según tu objetivo.";
        var coach = CombatGrid(1, new RowStyle(SizeType.Percent, 53), new RowStyle(SizeType.Percent, 47));
        coach.Controls.Add(CombatLabel(instruction, Color.Gold));
        coach.Controls.Add(CombatLabel(guidance, Muted, 9));
        layout.Controls.Add(coach, 0, 2);

        var actions = CombatGrid(3, new RowStyle(SizeType.Percent, 50), new RowStyle(SizeType.Percent, 50));
        foreach (var action in Enum.GetValues<CombatAction>())
        {
            string effect = action switch
            {
                CombatAction.Attack => $"1 PA · {CombatTurn.PlayerDamage} HP sin bloqueo",
                CombatAction.Defend => "1 PA · Bloquea un ataque",
                CombatAction.Reserve => "1 PA · +1 PA próximo turno",
                _ => $"1 PA · Cura hasta {CombatTurn.KitHealing} HP"
            };
            var option = CombatButton(ActionText(action), effect, () =>
            {
                if (!Encounter.Choose(action)) return;
                if (Encounter.NeedsTutorialCharge) Speak(2, "evento_carga");
                CombatScreen();
            }, Encounter.RemainingPa > 0 && !demonstrateJarvis);
            option.Enabled = Encounter.RemainingPa > 0 && (action != CombatAction.UseKit || Encounter.CanUseKit);
            actions.Controls.Add(option);
        }
        var jarvis = CombatButton($"{labels[4]} ({Encounter.Charges})", "+1 PA actual por carga", SelectCharges, demonstrateJarvis);
        jarvis.Enabled = Encounter.SelectableCharges > 0 && !firstAction;
        actions.Controls.Add(jarvis);
        var undo = CombatButton("DESHACER ÚLTIMA ACCIÓN", "Retira la última acción", () => { Encounter.Undo(); CombatScreen(); },
            displayTitle: "DESHACER");
        undo.Enabled = Encounter.Actions.Count > 0;
        actions.Controls.Add(undo);
        layout.Controls.Add(actions, 0, 3);

        var plan = CombatGrid(1, Row(23), new RowStyle(SizeType.Percent, 100), Row(22));
        plan.BackColor = Surface;
        plan.Controls.Add(CombatLabel("ACCIONES PROGRAMADAS · ORDEN DE SELECCIÓN", Cyan, 9));
        if (Encounter.Actions.Count == 0)
            plan.Controls.Add(CombatLabel("Selecciona una acción para añadirla al plan.", Muted, 9));
        else
        {
            var queue = CombatGrid(5, new RowStyle(SizeType.Percent, 50), new RowStyle(SizeType.Percent, 50));
            for (int i = 0; i < Encounter.Actions.Count; i++)
            {
                var chip = CombatLabel($"{i + 1}. {ActionText(Encounter.Actions[i])}", Color.White, 8);
                chip.BackColor = Background;
                chip.Margin = new Padding(2, 0, 2, 1);
                queue.Controls.Add(chip, i % 5, i / 5);
            }
            plan.Controls.Add(queue);
        }
        int kits = Encounter.Actions.Count(action => action == CombatAction.UseKit);
        plan.Controls.Add(CombatLabel($"RESERVAS {Encounter.PlannedReserves} → {Encounter.PlannedNextPa} PA   ·   KITS {kits}/{Encounter.Kits} (+{Encounter.PlannedHealing} HP)   ·   CARGAS USADAS {jarvisPa}", Muted, 9));
        layout.Controls.Add(plan, 0, 4);

        var footer = CombatGrid(1, Row(22), new RowStyle(SizeType.Percent, 100));
        string requirement = Encounter.CanResolve ? "Todas las acciones están preparadas."
            : $"PA por asignar: {Encounter.RemainingPa}" + (Encounter.NeedsTutorialCharge ? " · Falta confirmar una carga de JARVIS" : "");
        footer.Controls.Add(CombatLabel(requirement, Encounter.CanResolve ? Cyan : Muted, 9));
        var commands = CombatGrid(4, new RowStyle(SizeType.Percent, 100));
        commands.ColumnStyles[0].Width = 29;
        commands.ColumnStyles[3].Width = 21;
        var finish = CombatButton(labels[7], "", ResolveCombat, Encounter.CanResolve);
        finish.Enabled = Encounter.CanResolve;
        commands.Controls.Add(finish);
        inventoryAvailable = true;
        commands.Controls.Add(CombatButton("INVENTARIO", "", OpenInventory));
        commands.Controls.Add(CombatButton(catalog.Labels("PAUSA")[0], "", Pause));
        commands.Controls.Add(CombatButton("AYUDA (F1)", "", GameplayHelp));
        footer.Controls.Add(commands);
        layout.Controls.Add(footer, 0, 5);

        layout.SizeChanged += (_, _) => SizeSections();
        SizeSections();

        void SizeSections()
        {
            float extra = Math.Max(0, layout.ClientSize.Height - 475);
            layout.RowStyles[0].Height = 100 + extra * .24f;
            layout.RowStyles[1].Height = 66 + extra * .11f;
            layout.RowStyles[2].Height = 53 + extra * .08f;
            layout.RowStyles[3].Height = 122 + extra * .25f;
        }
    }

    private static RowStyle Row(int height) => new(SizeType.Absolute, height);

    private static TableLayoutPanel CombatGrid(int columns, params RowStyle[] rows)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = columns, RowCount = rows.Length };
        for (int i = 0; i < columns; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
        foreach (var row in rows) grid.RowStyles.Add(row);
        return grid;
    }

    private static Label CombatLabel(string text, Color color, int size = 10)
    {
        var label = Caption(text, size, color);
        label.Dock = DockStyle.Fill;
        label.Margin = Padding.Empty;
        return label;
    }

    private static Button CombatButton(string title, string detail, Action? action = null, bool highlighted = false,
        string? displayTitle = null)
    {
        var button = new CombatActionButton(detail, highlighted, displayTitle)
        {
            Dock = DockStyle.Fill, Margin = new Padding(4), FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand, Text = title, AccessibleDescription = detail
        };
        if (action is not null) button.Click += (_, _) => action();
        return button;
    }

    private sealed class CombatActionButton(string detail, bool highlighted, string? displayTitle) : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var outline = !Enabled ? Color.FromArgb(90, 116, 135) : highlighted ? Color.Gold : Cyan;
            var fill = Enabled && highlighted ? Color.FromArgb(28, 57, 67) : Surface;
            e.Graphics.Clear(fill);
            using var pen = new Pen(outline, highlighted && Enabled ? 2f : 1f);
            e.Graphics.DrawRectangle(pen, 1, 1, Math.Max(0, Width - 3), Math.Max(0, Height - 3));
            using var titleFont = new Font("Segoe UI", 9, FontStyle.Bold);
            using var detailFont = new Font("Segoe UI", 9);
            var text = Rectangle.Inflate(ClientRectangle, -5, -2);
            var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            if (detail.Length > 0)
            {
                var description = new Rectangle(text.X, text.Y + text.Height / 2 - 1, text.Width, text.Height / 2 + 1);
                TextRenderer.DrawText(e.Graphics, detail, detailFont, description, Muted, flags);
                text.Height /= 2;
            }
            TextRenderer.DrawText(e.Graphics, displayTitle ?? Text, titleFont, text, Enabled ? Color.White : Muted, flags);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }


    private void SelectCharges()
    {
        int selectable = Encounter.SelectableCharges;
        if (selectable == 0) return;
        var labels = catalog.Labels("COMBATE");
        using var dialog = Dialog(labels[4], new Size(490, 292));
        var layout = CombatGrid(1, Row(34), Row(34), Row(31), new RowStyle(SizeType.Percent, 100));
        string guidance = Session.RequiresTutorialCharge ? "Selecciona una carga para el entrenamiento."
            : $"{Encounter.Charges} cargas en inventario · Elige cuántas usar.";
        layout.Controls.Add(CombatLabel(guidance, Muted));
        var count = CombatLabel("", Cyan, 12);
        layout.Controls.Add(count);
        layout.Controls.Add(CombatLabel($"MÁXIMO {CombatTurn.MaxPa} PA POR TURNO", Muted, 9));
        var options = CombatGrid(2, new RowStyle(SizeType.Percent, 50), new RowStyle(SizeType.Percent, 50));
        layout.Controls.Add(options, 0, 3);
        dialog.Controls.Add(layout);
        int amount = 0;
        var plus = CombatButton("+", "Añadir carga");
        var minus = CombatButton("−", "Quitar carga");
        var confirm = CombatButton(labels[5], "", () => dialog.DialogResult = DialogResult.OK, highlighted: true);
        var cancel = CombatButton(labels[6], "", () => dialog.DialogResult = DialogResult.Cancel);
        plus.Click += (_, _) => Adjust(1);
        minus.Click += (_, _) => Adjust(-1);
        options.Controls.Add(minus, 0, 0);
        options.Controls.Add(plus, 1, 0);
        options.Controls.Add(confirm, 0, 1);
        options.Controls.Add(cancel, 1, 1);
        dialog.CancelButton = cancel;
        Adjust(0);
        if (dialog.ShowDialog(this) == DialogResult.OK && Encounter.AllocateCharges(amount)) CombatScreen();

        void Adjust(int delta)
        {
            amount = Math.Clamp(amount + delta, 0, selectable);
            count.Text = $"+{amount} PA ahora · {amount}/{selectable} cargas seleccionadas";
            plus.Enabled = amount < selectable;
            minus.Enabled = confirm.Enabled = amount > 0;
        }
    }

    private void ResolveCombat()
    {
        if (!Encounter.CanResolve) return;
        CombatResultScreen(Encounter.Resolve(combatRandom));
    }

    private void CombatResultScreen(TurnResult result)
    {
        SetCombatMusic();
        var labels = catalog.Labels("RESULTADO");
        var page = Page(labels[0], $"TURNO {Encounter.Number}");
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        AddCard(Session.Name, string.Join("\n", result.Player.GroupBy(action => action).Select(g => $"{ActionText(g.Key)} × {g.Count()}")), Cyan, 0, 0);
        AddCard(EnemyName, string.Join("\n", result.Enemy.GroupBy(action => action).Select(g => $"{ActionText(g.Key)} × {g.Count()}")), Red, 1, 0);
        string opponent = Session.Room == 17 ? EnemyName : "Robot";
        string next = Encounter.Hp > 0 && Encounter.EnemyHp > 0
            ? $"Próximo turno: Cadete {result.NextPlayerPa} PA · {opponent} {result.NextEnemyPa} PA"
            : "Encuentro terminado.";
        AddCard(labels[3], $"Cadete {Encounter.Hp}/100 HP  ·  {opponent} {Encounter.EnemyHp}/{Encounter.EnemyMaxHp} HP\n"
            + $"Curación: +{result.Healing} HP · Botiquines usados: {result.Player.Count(action => action == CombatAction.UseKit)}\n"
            + $"Reservas: {result.Player.Count(action => action == CombatAction.Reserve)} · Cargas usadas este turno: {Session.Charges - Encounter.Charges}\n{next}", Cyan, 0, 1);
        AddCard("DAÑO Y BLOQUEOS", $"{labels[1]}: {result.DamageDealt} HP\n{labels[2]}: {result.DamageTaken} HP\n"
            + $"Defensas efectivas: {result.PlayerBlocks}\nAtaques bloqueados por el rival: {result.EnemyBlocks}", Red, 1, 1);
        var layout = CombatGrid(1, new RowStyle(SizeType.Percent, 100), Row(53));
        var bar = CombatGrid(4, new RowStyle(SizeType.Percent, 100));
        bar.Controls.Add(CombatButton(labels[4], "", ContinueCombat, highlighted: true));
        inventoryAvailable = true;
        bar.Controls.Add(CombatButton("INVENTARIO", "", OpenInventory));
        bar.Controls.Add(CombatButton(catalog.Labels("PAUSA")[0], "", Pause));
        bar.Controls.Add(CombatButton("AYUDA (F1)", "", GameplayHelp));
        layout.Controls.Add(body, 0, 0);
        layout.Controls.Add(bar, 0, 1);
        page.Controls.Add(layout);

        void AddCard(string title, string detail, Color color, int column, int row)
        {
            var card = Caption($"{title}\n\n{detail}", 11, color);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(7);
            card.BackColor = Surface;
            body.Controls.Add(card, column, row);
        }
    }

    private void ContinueCombat()
    {
        var enemy = combatEnemy ?? throw new InvalidOperationException();
        Session.Combat = null;
        Session.ApplyCombat(Encounter, enemy);
        if (Session.Hp == 0) Failure();
        else if (Session.IsEnemyDefeated(Session.Room, enemy.Id))
        {
            combat = null;
            combatEnemy = null;
            if (Session.RequiresTutorialCharge) Speak(2, "evento_victoria");
            if (Session.Room == 17) Speak(17, "evento_ok");
            Explore();
        }
        else
        {
            Encounter.Next();
            CombatScreen();
        }
    }

    private void Failure()
    {
        audio.SilenceDialogue();
        audio.SetMusic(MusicContext.None);
        combat = null;
        combatEnemy = null;
        var labels = catalog.Labels("GAME_OVER");
        var page = Page(labels[0], "EL CADETE HA SIDO ELIMINADO", Red);
        var art = Portrait();
        art.Dock = DockStyle.Fill;
        var bar = Bar(page);
        bar.Controls.Add(Button(labels[1], () => { session = Session.RetryPhase(); StartPhase(); }));
        bar.Controls.Add(Button(labels[2], MainMenu));
        page.Controls.Add(art);
        bar.SendToBack();
    }

    private void SetCombatMusic() =>
        audio.SetMusic(combatEnemy?.Id == "guardian-01" ? MusicContext.Guardian : MusicContext.Combat);

    private static Form Dialog(string title, Size size) => new()
    {
        Text = title, ClientSize = size, StartPosition = FormStartPosition.CenterParent,
        FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
        ShowInTaskbar = false, BackColor = Surface, ForeColor = Color.White, Padding = new Padding(14),
        AutoScaleMode = AutoScaleMode.Dpi
    };

    private static Form Hologram(string title, string text, string close, string? metadata = null, bool portrait = false,
        Action? onAccept = null)
    {
        var dialog = Dialog(title, new Size(portrait ? 735 : 650, 375));
        var frame = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Background, Padding = new Padding(12) };
        var header = Caption(title, 19, Cyan);
        header.Dock = DockStyle.Top;
        header.Height = 56;
        var content = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, BorderStyle = BorderStyle.None,
            BackColor = Background, ForeColor = Color.White, Font = new Font("Segoe UI", 13), Text = text, TabStop = false
        };
        var bar = Bar(frame);
        var button = Button(close, () =>
        {
            onAccept?.Invoke();
            dialog.DialogResult = DialogResult.OK;
        }, 170);
        bar.Controls.Add(button);
        dialog.AcceptButton = button;
        var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 8, 12, 8) };
        main.Controls.Add(content);
        if (metadata is not null)
        {
            var sub = Caption(metadata, 11, Muted);
            sub.Dock = DockStyle.Top;
            sub.Height = 38;
            main.Controls.Add(sub);
        }

        frame.Controls.Add(main);
        frame.Controls.Add(header);
        if (portrait)
        {
            var art = Portrait();
            art.Dock = DockStyle.Left;
            art.Width = 230;
            frame.Controls.Add(art);
        }
        bar.SendToBack();
        dialog.Controls.Add(frame);
        return dialog;
    }

    private void Notice(string title, string text)
    {
        using var dialog = Hologram(title, text, "CERRAR");
        dialog.ShowDialog(this);
    }

    private bool Confirm(string title, string text, string action)
    {
        using var dialog = Hologram(title, text, action, onAccept: () => audio.PlayEffect("button_click"));
        var frame = dialog.Controls[0];
        var bar = frame.Controls.OfType<FlowLayoutPanel>().Single();
        var cancel = MenuButton("CANCELAR", () => dialog.DialogResult = DialogResult.Cancel, 160);
        bar.Controls.Add(cancel);
        dialog.CancelButton = cancel;
        dialog.ActiveControl = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK;
    }
}
