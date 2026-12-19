namespace Steven.Core.State
{
    /// <summary>The five top-level presentation states. Spec: docs/04-animation-states.md.</summary>
    public enum AvatarState
    {
        Idle = 0,
        Listening = 1,
        Thinking = 2,
        Speaking = 3,
        /// <summary>Transient. Plays once, then resumes the prior state (or a state requested meanwhile).</summary>
        Attention = 4,
    }

    public enum StateChangeCause
    {
        /// <summary>Applied because the host asked for it (possibly deferred by Attention's minimum dwell).</summary>
        Command = 0,
        /// <summary>Attention finished on its own and returned to the state it interrupted.</summary>
        AttentionComplete = 1,
        /// <summary>The host connection was lost; runtime fell back to Idle.</summary>
        HostLost = 2,
    }

    public readonly struct StateChange
    {
        public readonly AvatarState From;
        public readonly AvatarState To;
        public readonly StateChangeCause Cause;

        public StateChange(AvatarState from, AvatarState to, StateChangeCause cause)
        {
            From = from;
            To = to;
            Cause = cause;
        }

        public override string ToString() => $"{From} -> {To} ({Cause})";
    }
}
