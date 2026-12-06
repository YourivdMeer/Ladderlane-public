namespace FactorySim.Core.Scenes;

/// <summary>
/// The operator panel of a scene: rows of elements. Holds the layout and the limits; the checks against
/// other tag names are made by <see cref="Scene"/>.
/// </summary>
public sealed class ScenePanel
{
    public const int MaxRows = 8;

    public const int MaxPerRow = 12;

    private readonly List<List<PanelElement>> _rows = new();

    public IReadOnlyList<IReadOnlyList<PanelElement>> Rows => _rows;

    public IEnumerable<PanelElement> Elements => _rows.SelectMany(row => row);

    public bool IsEmpty => !Elements.Any();

    public PanelElement? Find(string id) => Elements.FirstOrDefault(element => element.Id == id);

    internal void Clear() => _rows.Clear();

    internal List<List<PanelElement>> Snapshot() => _rows.Select(row => row.ToList()).ToList();

    internal void Restore(List<List<PanelElement>> rows)
    {
        _rows.Clear();
        _rows.AddRange(rows);
    }

    /// <summary>Loads a row list as stored in a file; empty rows are dropped.</summary>
    internal void Load(IEnumerable<IEnumerable<PanelElement>> rows)
    {
        _rows.Clear();
        _rows.AddRange(rows.Select(row => row.ToList()).Where(row => row.Count > 0));
    }

    /// <summary>Rows without elements are not kept in a file.</summary>
    internal IEnumerable<IReadOnlyList<PanelElement>> NonEmptyRows => _rows.Where(row => row.Count > 0);

    internal string NextId()
    {
        var used = new HashSet<string>(Elements.Select(element => element.Id), StringComparer.Ordinal);
        int n = 1;
        while (used.Contains("p" + n))
        {
            n++;
        }

        return "p" + n;
    }

    internal string? AddRow()
    {
        if (_rows.Count >= MaxRows)
        {
            return Full;
        }

        _rows.Add(new List<PanelElement>());
        return null;
    }

    /// <summary>Puts an element at (row, index); row = row count makes a new row. Index is clamped.</summary>
    internal string? Insert(int row, int index, PanelElement element)
    {
        if (row < 0 || row > _rows.Count)
        {
            return $"The panel has no row {row + 1}.";
        }

        if (row == _rows.Count)
        {
            if (_rows.Count >= MaxRows)
            {
                return Full;
            }

            _rows.Add(new List<PanelElement>());
        }
        else if (_rows[row].Count >= MaxPerRow)
        {
            return Full;
        }

        _rows[row].Insert(Math.Clamp(index, 0, _rows[row].Count), element);
        return null;
    }

    internal string? Remove(string id)
    {
        foreach (List<PanelElement> row in _rows)
        {
            int index = row.FindIndex(element => element.Id == id);
            if (index >= 0)
            {
                row.RemoveAt(index);
                DropEmptyRows();
                return null;
            }
        }

        return $"The panel has no element '{id}'.";
    }

    /// <summary>Moves an element to (row, index), the index counted after it has left its old place.</summary>
    internal string? Move(string id, int row, int index)
    {
        PanelElement? element = Find(id);
        if (element is null)
        {
            return $"The panel has no element '{id}'.";
        }

        List<List<PanelElement>> before = Snapshot();
        List<PanelElement> source = _rows.First(r => r.Contains(element));
        source.Remove(element);
        string? error = Insert(row, index, element);
        if (error is not null)
        {
            Restore(before);
            return error;
        }

        DropEmptyRows();
        return null;
    }

    internal void Replace(string id, Func<PanelElement, PanelElement> change)
    {
        foreach (List<PanelElement> row in _rows)
        {
            int index = row.FindIndex(element => element.Id == id);
            if (index >= 0)
            {
                row[index] = change(row[index]);
                return;
            }
        }
    }

    private void DropEmptyRows() => _rows.RemoveAll(row => row.Count == 0);

    private const string Full = "The panel holds at most 8 rows of 12 elements.";
}
