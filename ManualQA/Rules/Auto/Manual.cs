namespace Rules;

public class Manual
{
    public int Value;
    #region My API
    public int Limit;
    public void Reset() => Value = 0;
    #endregion My API
    public int Twice => Value * 2;
}
