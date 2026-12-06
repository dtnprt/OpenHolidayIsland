using OpenHolidayIsland.Core.Simulation;
using OpenHolidayIsland.Core.Ui.Modern;

namespace OpenHolidayIsland.Core.Ui.Windows;

/// <summary>
/// "Was läuft schief?" (not in the original): the player's problems from <see cref="GameState.Problems"/>; a click
/// jumps to the place and shows the colour layer that belongs to it.
/// </summary>
public sealed class ProblemsWindow : UiWindow
{
    private const int Rows = 8;
    private const int RowHeight = 36;
    private const int ListTop = 44;

    private int _first;

    public ProblemsWindow(GameUi ui)
        : base(ui)
    {
    }

    public override int Width => 460;

    public override int Height => ListTop + (Rows * RowHeight) + 34;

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
        return problem.Kind switch
        {
            ProblemKind.Transport => (
                problem.Have == 0 ? "Kein Flughafen und kein Hafen" : "Zu wenig Flug- und Schiffsplätze",
                $"{GameUi.Number(problem.Need)} Betten, {GameUi.Number(problem.Have)} Plätze für die Anreise"),
            ProblemKind.Supply => (
                $"{ui.State?.Rules.Get(problem.SupplyType)?.Name ?? "Versorgung"} {(problem.Have == 0 ? "fehlt" : "reicht nicht")}",
                $"{GameUi.Number(problem.Need)} Betten, versorgt werden {GameUi.Number(problem.Have)}"),
            ProblemKind.NoRoad => ($"{name}: keine Straße", "Ohne Straße in der Nähe sinken Sterne und Gäste"),
            ProblemKind.Loss => ($"{name}: Verlust", $"{ui.Money(problem.Have)} im letzten Monat"),
            ProblemKind.FewGuests => ($"{name}: kaum Gäste", $"Auslastung {problem.Have} %"),
            _ => ($"{name}: verfallen", $"Zustand {problem.Have} %, Renovieren hilft"),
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
        _first = Math.Clamp(_first, 0, Math.Max(0, problems.Count - Rows));
        for (var i = 0; i < Rows && _first + i < problems.Count; i++)
        {
            var problem = problems[_first + i];
            var row = new UiRect(10, ListTop + (i * RowHeight), Width - 20, RowHeight - 2);
            ModernButton(canvas, row, string.Empty, () => Show(problem), flat: true, help: "Hinspringen");
            var serious = problem.Kind is ProblemKind.Transport or ProblemKind.Supply or ProblemKind.NoRoad;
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

        main.CenterOn(problem.Row, problem.Col);
        if (LayerFor(problem.Kind) is var layer && layer != MapLayer.None)
        {
            main.Layer = layer;
        }
    }
}
