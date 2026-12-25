namespace Basic;

public class ConditionalRanges
{
    #region API
    public void Start() => First++;
    public int First;

    #if DEBUG
    public void DebugOnly() => DebugCount++;
    public int DebugCount;
        #if TRACE
    public const int Level = 2;
        #else
    public const int Level = 1;
        #endif
    #elif STAGING
    public void StageOnly() => StageCount++;
    public int StageCount;
    public const int Level = 3;
    #else
    public void ReleaseOnly() => ReleaseCount++;
    public int ReleaseCount;
    public const int Level = 0;
    #endif

    public void End() => Last++;
    public int Last;
    #endregion

    public void Report()
    {
#if DEBUG
        DebugOnly();
#elif STAGING
        StageOnly();
#else
        ReleaseOnly();
#endif
    }

    public void Reset() => Total = 0;
    public int Total;
}
