namespace FS.Wheel.Core.Domain;

public sealed class RoundStateTransitionException : InvalidOperationException
{
    public RoundStateTransitionException(string message)
        : base(message)
    {
    }
}
