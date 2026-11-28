namespace MVVMCompass;

internal sealed partial class MauiNavigationHost
{
    private static readonly AsyncLocal<GuardExecution?> guardExecution = new();

    internal async Task<bool> EvaluateGuardAsync(ViewModelBase model)
    {
        var previous = guardExecution.Value;
        var frame = new GuardExecution(this, model);
        guardExecution.Value = frame;
        try { return await model.CanNavigate(); }
        finally
        {
            // Background work may retain this execution context after the guard
            // returns. Revoke its permission and release the model/window too.
            frame.Executing = false;
            frame.Model = null;
            frame.Host = null;
            guardExecution.Value = previous;
        }
    }

    internal bool IsEvaluatingGuard(ViewModelBase model) =>
        guardExecution.Value is { Executing: true } frame && ReferenceEquals(frame.Host, this)
            && ReferenceEquals(frame.Model, model) && !model.IsDismissed;

    private sealed class GuardExecution(MauiNavigationHost host, ViewModelBase model)
    {
        internal MauiNavigationHost? Host = host;
        internal ViewModelBase? Model = model;
        internal volatile bool Executing = true;
    }
}
