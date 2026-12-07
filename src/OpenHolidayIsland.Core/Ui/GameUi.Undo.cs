using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Ui;

/// <summary>
/// Undoing building, roads, demolition and land changes in the modern interface (not in the original). Before a stroke
/// of such a tool the game is kept in memory as a save; if the stroke changed something the copy goes onto a stack.
/// Z goes back to it, but only on the same game day, so that time cannot be turned back.
/// </summary>
public sealed partial class GameUi
{
    private const int UndoDepth = 20;

    private readonly List<(DateOnly Date, byte[] Data)> _undo = [];
    private (DateOnly Date, byte[] Data)? _undoPending;

    /// <summary>True if <see cref="Undo"/> has something of today to go back to.</summary>
    public bool CanUndo
    {
        get
        {
            DropStaleUndo();
            return Settings.Modern && State is not null && _undo.Count > 0;
        }
    }

    /// <summary>Called when a stroke of a changing tool begins.</summary>
    public void BeginUndoStep()
    {
        _undoPending = Settings.Modern && State is not null ? (State.Date, Snapshot(State)) : null;
    }

    /// <summary>Called when the stroke ends: keeps the copy if the game changed in between.</summary>
    public void EndUndoStep()
    {
        if (_undoPending is not { } pending || State is null)
        {
            return;
        }

        _undoPending = null;
        if (pending.Date != State.Date || pending.Data.AsSpan().SequenceEqual(Snapshot(State)))
        {
            return;
        }

        DropStaleUndo();
        _undo.Add(pending);
        if (_undo.Count > UndoDepth)
        {
            _undo.RemoveAt(0);
        }
    }

    public void Undo()
    {
        if (!CanUndo || State is null)
        {
            ShowMessage("Nichts rückgängig zu machen (nur am selben Spieltag).");
            return;
        }

        var (_, bytes) = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        SaveData data;
        using (var stream = new MemoryStream(bytes))
        {
            data = SaveData.Read(stream);
        }

        var rest = _undo.ToList();
        var main = Main;
        var view = main is null ? default : (main.CenterX, main.CenterY, main.Zoom, main.Tool, main.BuildType);
        var build = _windows.OfType<Windows.BuildWindow>().FirstOrDefault();
        var (session, tables, rules) = LoadSession(data.Scenario);
        Begin(GameState.Load(session, rules, data), tables);
        _undo.AddRange(rest);
        if (build is not null)
        {
            // the build menu reads the game anew on each paint, it can stay open
            _windows.Add(build);
            _instances[typeof(Windows.BuildWindow)] = build;
        }

        if (main is not null && Main is not null)
        {
            Main.RestoreView(view.CenterX, view.CenterY, view.Zoom);
            Main.SelectTool(view.Tool, view.BuildType);
        }

        ShowMessage("Rückgängig gemacht.");
        PlaySound("BUTTLO8B");
    }

    private void ClearUndo()
    {
        _undo.Clear();
        _undoPending = null;
    }

    private void DropStaleUndo()
    {
        if (State is not null)
        {
            _undo.RemoveAll(u => u.Date != State.Date);
        }
    }

    private static byte[] Snapshot(GameState state)
    {
        using var stream = new MemoryStream();
        state.Save(stream);
        return stream.ToArray();
    }
}
