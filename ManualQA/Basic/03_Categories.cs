namespace Basic;

public class Meter
{
    public class Nested { }
    public struct Point { }
    public void Reset() => Value = 0;
    public static Meter operator +(Meter a, Meter b) => new Meter();
    public static explicit operator int(Meter m) => m.Value;
    public int this[int index] => Value;
    public int Current => Value;
    public interface IReader { }
    public enum State { Idle, Ready }
    public event System.Action Changed { add { } remove { } }
    public delegate void Notify();
    ~Meter() { }
    public Meter() { }
    public int Value;
}

public static class MeterExtensions
{
    public static void Ping() { }
    public static int Unit => 1;
    extension(Meter meter)
    {
        public int Twice => meter.Current * 2;
    }
    public const int Zero = 0;
}
