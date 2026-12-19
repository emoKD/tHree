namespace Steven.Core.State
{
    /// <summary>
    /// Authoritative presentation state. Engine-free and time-injected so it is unit-testable;
    /// the Unity layer calls <see cref="Tick"/> once per frame and drives the Animator from <see cref="Current"/>.
    ///
    /// Rules (docs/04-animation-states.md, "Transition rules"):
    ///  - Any non-transient state may move to any other state on command. Self-transitions are no-ops.
    ///  - Attention remembers the state it interrupted and returns there after <see cref="AttentionDurationMs"/>.
    ///  - A command received during Attention is held until <see cref="AttentionMinDwellMs"/> has elapsed, then applied.
    ///  - Attention requested during Attention restarts its timer and keeps the original return state.
    ///  - Host loss forces Idle and discards anything pending.
    /// </summary>
    public sealed class AvatarStateMachine
    {
        public const long AttentionDurationMs = 1200;
        public const long AttentionMinDwellMs = 400;

        private AvatarState _returnTo = AvatarState.Idle;
        private AvatarState? _pending;
        private long _attentionStartMs;

        public AvatarState Current { get; private set; } = AvatarState.Idle;

        /// <summary>Host asked for <paramref name="target"/>. Returns the change applied now, if any.</summary>
        public StateChange? Request(AvatarState target, long nowMs)
        {
            if (Current == AvatarState.Attention)
            {
                if (target == AvatarState.Attention)
                {
                    _attentionStartMs = nowMs;
                    return null;
                }

                _pending = target;
                return nowMs - _attentionStartMs >= AttentionMinDwellMs ? ApplyPending() : null;
            }

            if (target == Current)
                return null;

            if (target == AvatarState.Attention)
            {
                _returnTo = Current;
                _pending = null;
                _attentionStartMs = nowMs;
            }

            return Set(target, StateChangeCause.Command);
        }

        /// <summary>Advance timers. Returns the change applied, if any.</summary>
        public StateChange? Tick(long nowMs)
        {
            if (Current != AvatarState.Attention)
                return null;

            long elapsed = nowMs - _attentionStartMs;
            if (_pending.HasValue && elapsed >= AttentionMinDwellMs)
                return ApplyPending();

            if (elapsed >= AttentionDurationMs)
                return Set(_returnTo, StateChangeCause.AttentionComplete);

            return null;
        }

        public StateChange? HostLost()
        {
            _pending = null;
            return Current == AvatarState.Idle ? (StateChange?)null : Set(AvatarState.Idle, StateChangeCause.HostLost);
        }

        private StateChange? ApplyPending()
        {
            AvatarState target = _pending.Value;
            _pending = null;
            return target == Current ? (StateChange?)null : Set(target, StateChangeCause.Command);
        }

        private StateChange Set(AvatarState to, StateChangeCause cause)
        {
            var change = new StateChange(Current, to, cause);
            Current = to;
            return change;
        }
    }
}
