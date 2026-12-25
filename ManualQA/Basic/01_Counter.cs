namespace Basic;

public class Counter
{
    private void Increment() => _value++;
    public void Reset() => _value = 0;
    public int Value => _value;
    private int _value;
}
