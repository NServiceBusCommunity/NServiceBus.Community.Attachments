static class ToBeReceivedHelper
{
    // The ApplyTimeToBeReceived step sets the constraint on the DispatchProperties of the outgoing message,
    // so the send behaviors are registered after that step.
    public static TimeSpan? GetTimeToBeReceivedFromConstraint(this ContextBag extensions)
    {
        if (extensions.TryGet(out DispatchProperties? properties))
        {
            return properties.DiscardIfNotReceivedBefore?.MaxTime;
        }

        return null;
    }
}