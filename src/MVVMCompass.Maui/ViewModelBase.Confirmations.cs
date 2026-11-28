namespace MVVMCompass;

public abstract partial class ViewModelBase
{
    /// <summary>Presentation hook supplied by ViewBase. Isolated model tests can supply a typed presenter.</summary>
    /// <remarks>Exactly one presenter is required. Presenters must dispatch UI work to the owning window and honor cancellation before showing UI.</remarks>
    public event Func<ConfirmationRequest, CancellationToken, Task<bool>>? ConfirmationRequested;

    /// <summary>Awaits a native confirmation, including inside CanNavigate, without submitting another navigation operation.</summary>
    /// <remarks>Requires a ViewBase presenter or an application-supplied presenter; PopupViewBase does not supply one.
    /// Navigation may authorize its currently evaluated guard to confirm for a retained hidden screen. Other calls require an active attached screen.
    /// The built-in presenter also honors cancellation of its enclosing navigation.
    /// The wait ends when the caller cancels or this model is dismissed.
    /// Cancellation does not programmatically close a native alert; presentation observation continues until it closes or its root is removed.</remarks>
    protected virtual async Task<bool> ConfirmAsync(ConfirmationRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, LifetimeToken);
        cancellation.Token.ThrowIfCancellationRequested();
        var presenter = ConfirmationRequested;
        if (presenter == null || presenter.GetInvocationList().Length != 1)
            throw new InvalidOperationException("A confirmation requires exactly one attached presenter.");
        var accepted = await presenter(request, cancellation.Token).WaitAsync(cancellation.Token);
        cancellation.Token.ThrowIfCancellationRequested();
        return accepted;
    }
}
