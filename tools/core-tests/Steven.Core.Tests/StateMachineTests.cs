using Steven.Core.State;
using Xunit;

public class StateMachineTests
{
    [Fact]
    public void StartsIdle() => Assert.Equal(AvatarState.Idle, new AvatarStateMachine().Current);

    [Fact]
    public void CommandsApplyImmediately_AndSelfTransitionIsNoOp()
    {
        var sm = new AvatarStateMachine();
        var c = sm.Request(AvatarState.Listening, 0);
        Assert.Equal(new StateChange(AvatarState.Idle, AvatarState.Listening, StateChangeCause.Command).ToString(), c.ToString());
        Assert.Null(sm.Request(AvatarState.Listening, 10));
        Assert.Equal(AvatarState.Thinking, sm.Request(AvatarState.Thinking, 20).Value.To);
        Assert.Equal(AvatarState.Speaking, sm.Request(AvatarState.Speaking, 30).Value.To);
        Assert.Equal(AvatarState.Listening, sm.Request(AvatarState.Listening, 40).Value.To); // barge-in
    }

    [Fact]
    public void AttentionReturnsToInterruptedState()
    {
        var sm = new AvatarStateMachine();
        sm.Request(AvatarState.Thinking, 0);
        Assert.Equal(AvatarState.Attention, sm.Request(AvatarState.Attention, 100).Value.To);
        Assert.Null(sm.Tick(100 + AvatarStateMachine.AttentionDurationMs - 1));
        var back = sm.Tick(100 + AvatarStateMachine.AttentionDurationMs).Value;
        Assert.Equal(AvatarState.Thinking, back.To);
        Assert.Equal(StateChangeCause.AttentionComplete, back.Cause);
    }

    [Fact]
    public void CommandDuringAttentionWaitsForMinDwell()
    {
        var sm = new AvatarStateMachine();
        sm.Request(AvatarState.Attention, 0);
        Assert.Null(sm.Request(AvatarState.Speaking, 100));
        Assert.Equal(AvatarState.Attention, sm.Current);
        Assert.Null(sm.Tick(AvatarStateMachine.AttentionMinDwellMs - 1));
        var c = sm.Tick(AvatarStateMachine.AttentionMinDwellMs).Value;
        Assert.Equal(AvatarState.Speaking, c.To);
        Assert.Equal(StateChangeCause.Command, c.Cause);
    }

    [Fact]
    public void CommandAfterMinDwellAppliesImmediately()
    {
        var sm = new AvatarStateMachine();
        sm.Request(AvatarState.Attention, 0);
        Assert.Equal(AvatarState.Listening, sm.Request(AvatarState.Listening, 500).Value.To);
    }

    [Fact]
    public void RetriggeringAttentionRestartsTimerAndKeepsReturnState()
    {
        var sm = new AvatarStateMachine();
        sm.Request(AvatarState.Listening, 0);
        sm.Request(AvatarState.Attention, 0);
        Assert.Null(sm.Request(AvatarState.Attention, 1000));
        Assert.Null(sm.Tick(1000 + AvatarStateMachine.AttentionDurationMs - 1));
        Assert.Equal(AvatarState.Listening, sm.Tick(1000 + AvatarStateMachine.AttentionDurationMs).Value.To);
    }

    [Fact]
    public void HostLostForcesIdleAndDropsPending()
    {
        var sm = new AvatarStateMachine();
        sm.Request(AvatarState.Attention, 0);
        sm.Request(AvatarState.Speaking, 10);
        var c = sm.HostLost().Value;
        Assert.Equal(AvatarState.Idle, c.To);
        Assert.Equal(StateChangeCause.HostLost, c.Cause);
        Assert.Null(sm.Tick(5000));
        Assert.Null(sm.HostLost());
    }
}
