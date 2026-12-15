using System;
using System.Collections.Generic;
using System.Linq;

namespace ShoutRunner.Runtime;

public interface IEndSession
{
    bool Ready { get; }
    bool AtTitle { get; }
    ulong CharacterId { get; }
    bool MultiEnabled { get; }
    void Logout();
    void EnableAuto();
    void EnableMulti();
    void Relog(ulong id);
}

public enum EndResult { Waiting, Next, RunAction, Restart, Finished }

public sealed class EndRoutine(IReadOnlyList<RouteAction> steps)
{
    public int Index { get; private set; }
    public RouteAction? Current => Index < steps.Count ? steps[Index] : null;
    private DateTime? started;
    private DateTime? stableSince;
    private bool sent;
    private bool loggedOut;

    public static string? Validate(IReadOnlyList<RouteAction> steps)
    {
        var title = false;
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i].Node;
            if (!Enum.IsDefined(step.Kind)) return $"Unknown end step {i + 1}.";
            if (title && step.Kind is not (NodeKind.Pause or NodeKind.Relog))
                return "After logout, relog before running another in-game action.";
            switch (step.Kind)
            {
                case NodeKind.Logout: title = true; break;
                case NodeKind.Relog:
                    if (step.CharacterId == 0) return $"Step {i + 1}: select a character.";
                    title = false;
                    break;
                case NodeKind.Cmd when !step.Rows.Any(r => r.Enabled && !string.IsNullOrWhiteSpace(r.Text)):
                    return $"Step {i + 1}: enter a command.";
                case NodeKind.Restart when i != steps.Count - 1:
                    return "Restart repeats this preset. Move it to the end.";
                case NodeKind.Pause when step.DelaySeconds < 0:
                    return $"Step {i + 1}: enter a positive delay.";
            }
        }
        return null;
    }

    public void Resume(TimeSpan paused)
    {
        started += paused;
        stableSince = null;
    }

    // The executor advances shared route actions only after their usual completion checks.
    public void Advance()
    {
        Index++;
        started = stableSince = null;
        sent = false;
    }

    public EndResult Tick(DateTime now, IEndSession session)
    {
        if (Current?.Node is not { } step) return EndResult.Finished;
        started ??= now;
        var elapsed = now - started.Value;
        if (step.Kind == NodeKind.Pause)
            return elapsed.TotalSeconds >= step.DelaySeconds ? EndResult.Next : EndResult.Waiting;
        if (elapsed.TotalMinutes >= (step.Kind == NodeKind.Relog ? 15 : 2))
            throw new TimeoutException($"End step {Index + 1} ({step.Kind}) timed out");

        if (!sent)
        {
            if (loggedOut ? !session.AtTitle : !session.Ready) return EndResult.Waiting;
            switch (step.Kind)
            {
                case NodeKind.World or NodeKind.City or NodeKind.Home or NodeKind.Cmd
                    or NodeKind.Speak or NodeKind.Wait or NodeKind.Goto: return EndResult.RunAction;
                case NodeKind.Restart: return EndResult.Restart;
                case NodeKind.AutoMode: session.EnableAuto(); return EndResult.Next;
                case NodeKind.MultiMode:
                    if (!session.MultiEnabled) session.EnableMulti();
                    break;
                case NodeKind.Logout: session.Logout(); break;
                case NodeKind.Relog:
                    if (loggedOut || session.CharacterId != step.CharacterId) session.Relog(step.CharacterId);
                    break;
                default: throw new InvalidOperationException("Unknown end step");
            }
            sent = true;
            started = now;
            return EndResult.Waiting;
        }

        if (step.Kind == NodeKind.Logout)
        {
            loggedOut = session.AtTitle;
            return loggedOut ? EndResult.Next : EndResult.Waiting;
        }
        if (step.Kind == NodeKind.MultiMode)
            return session.MultiEnabled ? EndResult.Next : EndResult.Waiting;

        if (!session.Ready || session.CharacterId != step.CharacterId)
        {
            stableSince = null;
            return EndResult.Waiting;
        }
        stableSince ??= now;
        if ((now - stableSince.Value).TotalSeconds < 2) return EndResult.Waiting;
        loggedOut = false;
        return EndResult.Next;
    }
}
