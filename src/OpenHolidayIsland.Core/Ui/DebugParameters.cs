using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>One value of the debug menu.</summary>
public sealed record DebugParameter(
    string Group, string Name, Func<double> Get, Action<double> Set, double Min, double Max, double Step = 1, int Decimals = 0)
{
    /// <summary>Sets the value, kept within its range.</summary>
    public void Apply(double value) => Set(Math.Round(Math.Clamp(value, Min, Max), Decimals));
}

/// <summary>Every value the debug menu offers, by group (not in the original).</summary>
public static class DebugParameters
{
    private const double Billion = 1_000_000_000;

    public static IReadOnlyList<DebugParameter> For(GameUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        var list = new List<DebugParameter>();
        Display(list, ui.Settings);
        if (ui.State is { } state)
        {
            Game(list, state);
            Economy(list, state.Rules);
            Rules(list, state);
            Weights(list, state.Rules);
            Guests(list, state.Rules);
            Buildings(list, state.Rules);
        }

        return list;
    }

    private static void Display(List<DebugParameter> list, UiSettings s)
    {
        const string group = "Anzeige";
        list.Add(new(group, "Auto-Save: aufbewahrte Stände", () => s.AutoSaveKeep, v => s.AutoSaveKeep = (int)v, 1, 20));
        list.Add(new(group, "Gelände-Tooltip nach Sekunden", () => s.TooltipSeconds, v => s.TooltipSeconds = v, 0, 5, 0.1, 1));
        list.Add(new(group, "Spielgeschwindigkeit (0..1)", () => s.GameSpeed, v => s.GameSpeed = v, 0, 1, 0.05, 2));
        list.Add(new(group, "Fenster: Deckkraft", () => s.WindowOpacity, v => s.WindowOpacity = v, UiSettings.LeastWindowOpacity, 1, 0.05, 2));
        list.Add(new(group, "Oberflächengröße (0 = auto)", () => s.UiScale, v => s.UiScale = v, 0, 6, 0.25, 2));
        list.Add(new(group, "Auto-Größe: Bildzeilen je Stufe", () => s.LinesPerSizeStep, v => s.LinesPerSizeStep = (int)v, 300, 2000, 50));
        list.Add(new(group, "Film: Tiefe der Zeilen", () => s.FilmLineDepth, v => s.FilmLineDepth = v, 0, 1, 0.05, 2));
        list.Add(new(group, "Film: Helligkeit mit Zeilen", () => s.FilmLineBrightness, v => s.FilmLineBrightness = v, 0.5, 2, 0.02, 2));
        list.Add(new(group, "Film: Zeilen ab Punkten je Zeile", () => s.FilmLinePixels, v => s.FilmLinePixels = v, 1, 10, 0.25, 2));
        list.Add(new(group, "Touchpad: Punkte je Raste", () => s.TouchpadPixels, v => s.TouchpadPixels = (int)v, 1, 200, 2));
    }

    private static void Game(List<DebugParameter> list, GameState state)
    {
        const string group = "Spielstand";
        list.Add(new(group, "Guthaben", () => state.Money, v => state.DebugSetMoney((long)v), -Billion, Billion, 100_000));
        list.Add(new(group, "Schulden", () => state.Loan, v => state.DebugSetLoan((long)v), 0, Billion, 100_000));
        list.Add(new(group, "Höchstschuld", () => state.MaxDebt, v => state.DebugSetMaxDebt((long)v), 0, Billion, 1_000_000));
        list.Add(new(group, "Ruf", () => state.Reputation, v => state.DebugSetReputation((int)v), 0, 100, 5));
        list.Add(new(group, "Werbestufe", () => state.AdvertisingLevel, v => state.SetAdvertising((int)v), 0, 7));
        list.Add(new(group, "Renovierung alle Jahre (0 = nie)", () => state.RenovationLevel, v => state.SetRenovation((int)v), 0, 5));
        list.Add(new(group, "Versichert (0/1)", () => state.Insured ? 1 : 0, v => state.Insured = v >= 1, 0, 1));
        foreach (var opponent in state.Opponents)
        {
            var owner = opponent.Owner;
            OpponentSummary Now() => state.Opponents.First(o => o.Owner == owner);
            list.Add(new(group, $"Gegner {owner}: Guthaben", () => Now().Money, v => state.DebugSetOpponent(owner, money: (long)v), -Billion, Billion, 100_000));
            list.Add(new(group, $"Gegner {owner}: Schulden", () => Now().Loan, v => state.DebugSetOpponent(owner, loan: (long)v), 0, Billion, 100_000));
        }
    }

    private static void Economy(List<DebugParameter> list, GameRules rules)
    {
        const string group = "Wirtschaft";
        void Add(string name, Func<EconomyParameters, long> get, Func<EconomyParameters, long, EconomyParameters> with, long step, long max = (long)Billion) =>
            list.Add(new(group, name, () => get(rules.Economy), v => rules.Economy = with(rules.Economy, (long)v), 0, max, step));

        Add("Währungsfaktor", e => e.CurrencyFactor, (e, v) => e with { CurrencyFactor = (int)Math.Max(1, v) }, 1, 1000);
        Add("Renovierungskosten %", e => e.RenovationCostPercent, (e, v) => e with { RenovationCostPercent = (int)v }, 1, 100);
        Add("Werbungskosten-Faktor", e => e.AdvertisingCostFactor, (e, v) => e with { AdvertisingCostFactor = (int)v }, 1, 1000);
        Add("Kreditschritt", e => e.LoanStep, (e, v) => e with { LoanStep = v }, 50_000);
        Add("Höchstschuld (Grundwert)", e => e.MaxDebt, (e, v) => e with { MaxDebt = v }, 1_000_000);
        Add("Zinsen % im Jahr", e => e.InterestPercentPerYear, (e, v) => e with { InterestPercentPerYear = (int)v }, 1, 100);
        Add("Wasser zu Land", e => e.RaiseWaterToLandCost, (e, v) => e with { RaiseWaterToLandCost = v }, 50_000);
        Add("Land anheben", e => e.RaiseLandCost, (e, v) => e with { RaiseLandCost = v }, 10_000);
        Add("Land zu Wasser", e => e.SinkLandToWaterCost, (e, v) => e with { SinkLandToWaterCost = v }, 10_000);
        Add("Land absenken", e => e.SinkLandCost, (e, v) => e with { SinkLandCost = v }, 10_000);
        Add("Straße bauen", e => e.RoadCost, (e, v) => e with { RoadCost = v }, 5_000);
        Add("Straße abreißen", e => e.RoadDemolishCost, (e, v) => e with { RoadDemolishCost = v }, 1_000);
        Add("Palme abreißen", e => e.PalmDemolishCost, (e, v) => e with { PalmDemolishCost = v }, 100);
        Add("Fundament", e => e.FoundationCost, (e, v) => e with { FoundationCost = v }, 1_000);
        Add("Lebenshaltung im Monat", e => e.LivingCostPerMonth, (e, v) => e with { LivingCostPerMonth = v }, 500);
        string[] decay = ["Unterkünfte", "Gewerbe", "übrige"];
        for (var i = 0; i < decay.Length; i++)
        {
            var index = i;
            Add($"Verfall % im Monat: {decay[i]}", e => e.DecayProbabilityPercent[index], (e, v) => e with { DecayProbabilityPercent = Replace(e.DecayProbabilityPercent, index, (int)v) }, 1, 100);
        }
    }

    private static void Rules(List<DebugParameter> list, GameState state)
    {
        const string group = "Regeln";
        var t = state.Tuning;
        void Add(string name, Func<int> get, Action<int> set, int min, int max, int step = 1) =>
            list.Add(new(group, name, () => get(), v => set((int)v), min, max, step));

        Add("Gegner: Züge je Tag", () => t.OpponentStepsPerDay, v => t.OpponentStepsPerDay = v, 0, 500);
        Add("Gegner: kleinste Insel", () => t.OpponentIslandArea, v => t.OpponentIslandArea = v, 1, 5000, 10);
        Add("Gegner: Felder je Straßenstück", () => t.OpponentRoadSegment, v => t.OpponentRoadSegment = v, 1, 30);
        Add("Gegner: Lagewert für Häuser", () => t.OpponentLodgingLocation, v => t.OpponentLodgingLocation = v, 0, 255, 5);
        Add("Auktion: Pause vor dem Aufruf", () => t.AuctionCallPause, v => t.AuctionCallPause = v, 0, 200);
        Add("Auktion: Aufruf 1 zu N", () => t.AuctionCallChance, v => t.AuctionCallChance = v, 2, 500);
        Add("Auktion: Gebot 1 zu N", () => t.AuctionBidChance, v => t.AuctionBidChance = v, 2, 500);
        Add("Sabotage: Fehlschlag %", () => t.SabotageFailurePercent, v => t.SabotageFailurePercent = v, 0, 100, 5);
        Add("Sabotage: Rufverlust", () => t.SabotageCaughtPenalty, v => t.SabotageCaughtPenalty = v, 0, 100, 5);
        Add("Sabotage: Lagewirkung", () => t.SabotageLocation, v => t.SabotageLocation = v, 0, 255, 5);
        Add("Sabotage: Hai-Umkreis", () => t.SharkRadius, v => t.SharkRadius = v, 1, 60);
        Add("Sabotage: Wartezeit Landung (Tage)", () => t.LandingWaitDays, v => t.LandingWaitDays = v, 1, 365);
        Add("Wettbewerb: Lagewirkung", () => t.ContestLocation, v => t.ContestLocation = v, 0, 255, 5);
        Add("Erdbeben: Einschläge", () => t.QuakeHits, v => t.QuakeHits = v, 0, 2000, 10);
        Add("Ölpest: Lagewirkung", () => t.OilLocation, v => t.OilLocation = v, 0, 255, 5);
        Add("Ölpest: Umkreis", () => t.OilRadius, v => t.OilRadius = v, 1, 100);
        Add("Ziel Weltwunder: Auslastung %", () => t.WonderUsePercent, v => t.WonderUsePercent = v, 0, 100, 5);
    }

    private static void Weights(List<DebugParameter> list, GameRules rules)
    {
        const string group = "Gewichte";
        var names = typeof(WeightIndex).GetFields()
            .Where(f => f.Name != nameof(WeightIndex.Count))
            .ToDictionary(f => (int)f.GetRawConstantValue()!, f => f.Name);
        for (var i = 0; i < WeightIndex.Count; i++)
        {
            var index = i;
            void Add(string part, Func<Weight, int> get, Func<Weight, int, Weight> with) => list.Add(new(
                group,
                $"{index} {names[index]}: {part}",
                () => get(rules.Weights[index]),
                v => rules.Weights = rules.Weights.With(index, with(rules.Weights[index], (int)v)),
                -100_000,
                100_000));

            Add("A", w => w.A, (w, v) => w with { A = v });
            Add("B", w => w.B, (w, v) => w with { B = v });
            Add("Min", w => w.Min, (w, v) => w with { Min = v });
            Add("Max", w => w.Max, (w, v) => w with { Max = v });
        }
    }

    private static void Guests(List<DebugParameter> list, GameRules rules)
    {
        const string group = "Gäste";
        list.Add(new(group, "Klassenmischung: Teiler", () => rules.Economy.GuestMixDivisor, v => rules.Economy = rules.Economy with { GuestMixDivisor = (int)v }, 1, 1000));
        for (var i = 0; i < rules.Economy.GuestMix.Count; i++)
        {
            var index = i;
            list.Add(new(
                group,
                $"Preisklasse {(i / 10) + 1}, Mietklasse {(i % 10) + 1}",
                () => rules.Economy.GuestMix[index],
                v => rules.Economy = rules.Economy with { GuestMix = Replace(rules.Economy.GuestMix, index, (int)v) },
                0,
                1000));
        }
    }

    private static void Buildings(List<DebugParameter> list, GameRules rules)
    {
        const string group = "Gebäude";
        foreach (var b in rules.Buildings)
        {
            if (b is null || b.IsScenery)
            {
                continue;
            }

            list.Add(new(group, $"{b.Type} {b.Name}: Preis", () => b.Price, v => b.Price = (long)v, 0, Billion, 10_000));
            list.Add(new(group, $"{b.Type} {b.Name}: Unterhalt", () => b.MonthlyCost, v => b.MonthlyCost = (long)v, 0, Billion, 1_000));
            list.Add(new(group, $"{b.Type} {b.Name}: Kapazität", () => b.Capacity, v => b.Capacity = (int)v, 0, 100_000, 5));
            list.Add(new(group, $"{b.Type} {b.Name}: Bauzeit (Tage)", () => b.BuildDays, v => b.BuildDays = (int)v, 0, 10_000));
        }
    }

    private static int[] Replace(IReadOnlyList<int> values, int index, int value)
    {
        var copy = values.ToArray();
        copy[index] = value;
        return copy;
    }
}
