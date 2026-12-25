namespace Rules;

public class Custom
{
    public int Value;
    public void Reset() => Value = 0;
    public int Read { get; }
    public int Writable { get; set; }
    public int Twice => Value * 2;
    private void Add() => Value++;
    public Custom() { }
}
