namespace Inklapse.Core.Timeline;

/// <summary>Linear edit history. Recorded states must not be mutated.</summary>
public sealed class EditHistory<T>
{
    private const int MaximumEntries = 100;
    private readonly List<(string Label, T State)> entries;
    public EditHistory(T initialState) => entries = new() { ("New drawing", initialState) };
    public int Position { get; private set; }
    public int Count => entries.Count;
    public T Current => entries[Position].State;
    public bool CanUndo => Position > 0;
    public bool CanRedo => Position < entries.Count - 1;
    public string[] Labels => entries.Select((entry, index) => $"{index}. {entry.Label}").ToArray();

    public void Record(string label, T state)
    {
        entries.RemoveRange(Position + 1, entries.Count - Position - 1);
        entries.Add((label, state));
        Position = entries.Count - 1;
        if (entries.Count > MaximumEntries)
        {
            entries.RemoveAt(0);
            Position--;
        }
    }

    public void MoveTo(int position)
    {
        if (position < 0 || position >= entries.Count)
            throw new ArgumentOutOfRangeException(nameof(position));
        Position = position;
    }
}
