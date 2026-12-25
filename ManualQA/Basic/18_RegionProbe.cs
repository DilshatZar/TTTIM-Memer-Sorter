namespace Basic;

public class RegionProbe
{
    public void Before() { }
    public int First;

    #region Public API
    private void Add() => Count++;
    public void Zebra() { }
    public void Apple() { }
    public int Value => Count;
    public int Count;
    #endregion

    public void After() { }
    public int Last;
}
