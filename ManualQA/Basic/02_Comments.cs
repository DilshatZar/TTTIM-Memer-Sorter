namespace Basic;

public class Comments
{
    // Reset both counters.
    /* Called from the toolbar. */
    public void Clear() => Count = 0; // clear

    /// <summary>Visible count.</summary>
    [System.Obsolete("Use Current instead")]
    public int OldCount => Count;

    public int Count; // storage
}
