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

    protected override void OnPaint(UiCanvas canvas)
    {
        ModernFrame(canvas, "Was läuft schief?");
        if (Ui.State is not { } state)
        {
            return;
        }

        var problems = Ui.Main?.CurrentProblems ?? state.Problems();
        _first = Math.Clamp(_first, 0, Math.Max(0, problems.Count - Rows));
        for (var i = 0; i < Rows && _first + i < problems.Count; i++)
        {
            var problem = problems[_first + i];
            var row = new UiRect(10, ListTop + (i * RowHeight), Width - 20, RowHeight - 2);
            ModernButton(canvas, row, string.Empty, () => Show(problem), flat: true, help: "Hinspringen");
            var serious = problem.Kind is ProblemKind.Transport or ProblemKind.Loss || problem.Penalty >= 20;
            canvas.Round(new UiRect(row.X + 6, row.Y + 8, 3, row.Height - 16), 1, serious ? Theme.Bad : Theme.Warn);
            var (title, detail) = Describe(Ui, problem);
            Type.Draw(canvas, Type.Fit(title, row.Width - 30), row.X + 17, row.Y + 2, Theme.Text);
            Type.Draw(canvas, Type.Fit(detail, row.Width - 30, FontFace.Small), row.X + 17, row.Y + 18, Theme.Muted, FontFace.Small);
        }

        var footer = ListTop + (Rows * RowHeight) + 8;
        if (problems.Count == 0)
        {
            Type.Draw(canvas, "Alles in Ordnung.", Width / 2, ListTop + 60, Theme.Good, align: TextAlign.Center);
        }
        else
        {
            var shown = Math.Min(Rows, problems.Count - _first);
            var range = problems.Count > Rows ? $"{_first + 1}–{_first + shown} von {problems.Count}" : $"{problems.Count}";
            Type.Draw(canvas, $"{range} Probleme  ·  Klick springt hin", 16, footer, Theme.Muted, FontFace.Small);
        }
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
