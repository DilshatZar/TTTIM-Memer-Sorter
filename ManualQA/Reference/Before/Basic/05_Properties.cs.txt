namespace Basic;

public class Properties
{
    public int Computed => 1;
    public int Mutable { get; set; }
    public int Assembly { get; internal set; }
    public int Family { get; protected set; }
    public int Private { get; private set; }
    public int Initial { get; init; }
    public int Read { get; }
}
