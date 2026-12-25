namespace Basic;

public interface ILogger { }

public class Worker
{
    private readonly System.Guid _id;
    private readonly ILogger _log;
    public Worker(ILogger log, System.Guid id)
    {
        _log = log ?? throw new System.ArgumentNullException(nameof(log));
        _id = id;
    }
    public bool Ready => _log != null && _id != System.Guid.Empty;
}
