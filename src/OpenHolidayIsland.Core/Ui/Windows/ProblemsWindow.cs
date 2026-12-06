using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// "Was läuft schief?" (not in the original): the player's problems from <see cref="GameState.Problems"/>; a click
/// jumps to the place and shows the colour layer that belongs to it.
/// </summary>
public sealed class ProblemsWindow : UiWindow
{
    private const int MaxRows = 8;
    private const int RowHeight = 36;
    private const int ListTop = 44;

    private int _first;

    public ProblemsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 460;

    public override int Height => ListTop + (Rows * RowHeight) + 34;

    // As many rows as fit between the dock and the figures, at least three.
    private int Rows => Math.Clamp((MainWindow.FreeArea(Ui).Height - ListTop - 34 - 16) / RowHeight, 3, MaxRows);

    public override void Wheel(int x, int y, int delta) => _first = Math.Max(0, _first - delta);

    /// <summary>The colour layer that shows a kind of problem on the map.</summary>
    public static MapLayer LayerFor(ProblemKind kind) => kind switch
    {
        ProblemKind.NoRoad => MapLayer.Connection,
        ProblemKind.PoorCondition => MapLayer.Condition,
        ProblemKind.FewGuests or ProblemKind.Loss => MapLayer.Utilisation,
        _ => MapLayer.None,
    };

    /// <summary>Headline and detail of a problem.</summary>
    public static (string Title, string Detail) Describe(GameUi ui, Problem problem)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(problem);
        var name = problem.Building?.Name ?? string.Empty;
        var (offer, plural) = OfferName(ui, problem.Category);
        return problem.Kind switch
        {
            ProblemKind.Transport => (
                problem.Have == 0 ? "Kein Flughafen und kein Hafen" : "Zu wenig Flug- und Schiffsplätze",
                $"{GameUi.Number(problem.Need)} Gäste wollen kommen, {GameUi.Number(problem.Have)} Plätze: {problem.Penalty} % bleiben weg"),
            ProblemKind.Supply => (
                $"{offer} {(problem.Have, plural) switch { (0, true) => "fehlen", (0, false) => "fehlt", (_, true) => "reichen nicht", _ => "reicht nicht" }}",
                $"Kapazität {GameUi.Number(problem.Have)}, gut wären {GameUi.Number(problem.Need)}: Inselqualität −{problem.Penalty} %"),
            ProblemKind.NoRoad => (
                problem.Have == 0 ? $"{name}: keine Straße" : $"{name}: Straße zu weit weg",
                $"Anschluss {problem.Have} %: −{problem.Penalty} % Sterne"),
            ProblemKind.PoorCondition => ($"{name}: verfallen", $"Zustand {problem.Have} %: −{problem.Penalty} % Sterne, Renovieren hilft"),
            ProblemKind.Loss => ($"{name}: Verlust", $"{ui.Money(problem.Have)} im letzten Monat"),
            _ => ($"{name}: kaum Gäste", $"Auslastung {problem.Have} %"),
        };
    }

    private static (string Name, bool Plural) OfferName(GameUi ui, int category) => category switch
    {
        3 => ("Sportanlagen", true),
        4 => ("Attraktionen", true),
        5 => ("Naturangebote", true),
        _ => (ui.State?.Rules.Get(GameState.UtilityType(category))?.Name ?? "Versorgung", false),
    };

    /// <summary>From this many building problems of one kind on, the list shows them as one line to unfold.</summary>
    public const int GroupFrom = 3;

    private readonly HashSet<ProblemKind> _open = [];
    private IReadOnlyList<ProblemLine> _lines = [];

    /// <summary>
    /// The lines of the list: island problems one by one, building problems of a kind together when there are
    /// <see cref="GroupFrom"/> or more, followed by their members if that kind is unfolded.
    /// </summary>
    public static IReadOnlyList<ProblemLine> Lines(IReadOnlyList<Problem> problems, IReadOnlySet<ProblemKind> open)
    {
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentNullException.ThrowIfNull(open);
        var lines = new List<ProblemLine>();
        foreach (var group in problems.GroupBy(p => p.Building is null ? (ProblemKind?)null : p.Kind))
        {
            var members = group.ToList();
            if (group.Key is not { } kind || members.Count < GroupFrom)
            {
                lines.AddRange(members.Select(p => new ProblemLine(p.Kind, [p], Child: false)));
                continue;
            }

            lines.Add(new ProblemLine(kind, members, Child: false));
            if (open.Contains(kind))
            {
                lines.AddRange(members.Select(p => new ProblemLine(p.Kind, [p], Child: true)));
            }
        }

        return lines;
    }

    /// <summary>Headline and detail of a line that stands for several buildings.</summary>
    public static (string Title, string Detail) DescribeGroup(GameUi ui, ProblemKind kind, IReadOnlyList<Problem> members)
    {
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(members);
        var count = members.Count;
        var worst = members.Max(p => p.Penalty);
        return kind switch
        {
            ProblemKind.NoRoad => ($"{count} Gebäude ohne nahe Straße", $"bis −{worst} % Sterne"),
            ProblemKind.PoorCondition => ($"{count} Gebäude verfallen", $"bis −{worst} % Sterne"),
            ProblemKind.Loss => ($"{count} Gebäude mit Verlust", $"zusammen {ui.Money(members.Sum(p => p.Have))} im letzten Monat"),
            _ => ($"{count} Gebäude mit wenig Gästen", $"Auslastung ab {members.Min(p => p.Have)} %"),
        };
    }

    protected override void OnPaint(UiCanvas canvas)
    {
        ModernFrame(canvas, "Was läuft schief?");
        if (Ui.State is not { } state)
        {
            return;
        }

        var problems = Ui.Main?.CurrentProblems ?? state.Problems();
        var lines = _lines = Lines(problems, _open);
        _first = Math.Clamp(_first, 0, Math.Max(0, lines.Count - Rows));
        for (var i = 0; i < Rows && _first + i < lines.Count; i++)
        {
            var line = lines[_first + i];
            var indent = line.Child ? 18 : 0;
            var row = new UiRect(10 + indent, ListTop + (i * RowHeight), Width - 20 - indent, RowHeight - 2);
            var single = line.Members.Count == 1 ? line.Members[0] : null;
            if (single is not null)
            {
                ModernButton(canvas, row, string.Empty, () => Show(single), flat: true, help: "Hinspringen");
            }
            else
            {
                var kind = line.Kind;
                var open = _open.Contains(kind);
                ModernButton(canvas, row, string.Empty, () => Toggle(kind), open, flat: !open, help: open ? "Zuklappen" : "Alle zeigen");
            }

            var serious = line.Members.Any(p => p.Kind is ProblemKind.Transport or ProblemKind.Loss || p.Penalty >= 20);
            canvas.Round(new UiRect(row.X + 6, row.Y + 8, 3, row.Height - 16), 1, serious ? Theme.Bad : Theme.Warn);
            var (title, detail) = single is not null ? Describe(Ui, single) : DescribeGroup(Ui, line.Kind, line.Members);
            var textWidth = row.Width - 30;
            if (single is null && line.Kind == ProblemKind.PoorCondition)
            {
                textWidth -= RenovateButton(canvas, state, row, line.Members);
            }

            Type.Draw(canvas, Type.Fit(title, textWidth), row.X + 17, row.Y + 2, Theme.Text);
            Type.Draw(canvas, Type.Fit(detail, textWidth, FontFace.Small), row.X + 17, row.Y + 18, Theme.Muted, FontFace.Small);
        }

        var footer = ListTop + (Rows * RowHeight) + 8;
        if (problems.Count == 0)
        {
            Type.Draw(canvas, "Alles in Ordnung.", Width / 2, ListTop + 60, Theme.Good, align: TextAlign.Center);
        }
        else
        {
            var count = problems.Count == 1 ? "1 Problem" : $"{problems.Count} Probleme";
            var scroll = lines.Count > Rows ? $"  ·  Zeilen {_first + 1}–{Math.Min(lines.Count, _first + Rows)} von {lines.Count}" : string.Empty;
            Type.Draw(canvas, $"{count}{scroll}  ·  Klick springt hin", 16, footer, Theme.Muted, FontFace.Small);
        }
    }

    private void Toggle(ProblemKind kind)
    {
        if (!_open.Remove(kind))
        {
            // Unfolded, the group goes to the top, so that its buildings come into view.
            _open.Add(kind);
            var index = _lines.ToList().FindIndex(l => !l.Child && l.Members.Count > 1 && l.Kind == kind);
            if (index >= 0)
            {
                _first = index;
            }
        }
    }

    // "Renovieren" for all run-down buildings of a group line; returns the width it takes.
    private int RenovateButton(UiCanvas canvas, GameState state, UiRect row, IReadOnlyList<Problem> members)
    {
        const int width = 150;
        var buildings = members.Select(p => p.Building!).ToList();
        var cost = buildings.Sum(state.RenovationCost);
        var button = new UiRect(row.Right - width - 6, row.Y + 4, width, row.Height - 8);
        ModernButton(
            canvas,
            button,
            $"Renovieren {Ui.Money(cost)}",
            () =>
            {
                foreach (var building in buildings.Where(b => state.RenovationCost(b) > 0))
                {
                    state.Renovate(building);
                }

                Ui.ShowMessage($"Renoviert: {Ui.Money(cost)}");
            },
            enabled: cost > 0 && cost <= state.Money,
            help: "Alle diese Gebäude renovieren");
        return width + 8;
    }

    private void Show(Problem problem)
    {
        if (Ui.Main is not { } main)
        {
            return;
        }

        // Out of the way first: the place comes to the middle of the screen, where the list usually is.
        var free = MainWindow.FreeArea(Ui);
        var (cx, cy) = (free.X + (free.Width / 2), free.Y + (free.Height / 2));
        if (cx >= X - 40 && cx < X + Width + 40 && cy >= Y - 40 && cy < Y + Height + 40)
        {
            X = Math.Max(free.X + 8, free.Right - Width - 8);
            Y = free.Y + 8;
        }

        main.CenterOn(problem.Row, problem.Col);
        if (LayerFor(problem.Kind) is var layer && layer != MapLayer.None)
        {
            main.Layer = layer;
        }
    }
}

/// <summary>A line of the problem list: one problem, or several buildings with the same kind of problem.</summary>
public sealed record ProblemLine(ProblemKind Kind, IReadOnlyList<Problem> Members, bool Child);
