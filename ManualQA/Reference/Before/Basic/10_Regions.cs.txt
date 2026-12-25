namespace Basic;

public class Regions
{
    public void Outside() { }
    public int OutsideField;

    #region Public API
    public void Start() { }
    public int A;
    #region Helpers
    private void Clear() => B = 0;
    public int B;
    #endregion
    public void Stop() { }
    public int C;
    #region Empty
    #endregion
    public int D;
    #endregion Public API

    // Keep this divider.
    #region Other
    public void Read() { }
    public int E;
    #endregion
}
