using Microsoft.Maui.Controls;
using MVVMCompass.Core;

namespace MVVMCompass.Maui.Tests;

public sealed partial class UnifiedNavigationTests
{
    private static readonly ConfirmationRequest Discard = new("Unsaved changes", "Discard your changes?", "Discard", "Keep editing");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Cancelling_or_superseding_navigation_releases_its_pending_typed_guard(bool enforcedRoot) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        Success(await ((Leaf)context.Current!.ViewModel).Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current.View);
        using var cancellation = new CancellationTokenSource();
        detail.Guard = () => detail.Confirm(Discard, Token);
        var back = detail.Navigation.NavigateBack(cancellation.Token);
        while (alerts.Pending == null && !back.IsCompleted) await Task.Yield();
        Assert.NotNull(alerts.Pending);
        Task<NavigationResult>? replacement = null;
        try
        {
            if (enforcedRoot) replacement = factory.RequestRoot<Leaf>(context.Window, options: Enforced, cancellationToken: Token).Completion;
            else cancellation.Cancel();
            var result = await back.WaitAsync(TimeSpan.FromSeconds(2), Token);
            Assert.Equal(enforcedRoot ? NavigationStatus.Superseded : NavigationStatus.Cancelled, result.Status);
            if (replacement != null) Success(await Settle(replacement));
        }
        finally { alerts.Answer(false); detail.Guard = null; await Settle(back); }
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public Task Typed_confirmation_awaits_the_native_answer_inside_a_real_back_guard(bool accept, bool background) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var root = (Leaf)context.Current!.ViewModel;
        Success(await root.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current.View);
        detail.Guard = () => background ? Task.Run(() => detail.Confirm(Discard, Token), Token) : detail.Confirm(Discard, Token);
        var back = detail.Navigation.NavigateBack(Token);
        while (alerts.Pending == null && !back.IsCompleted) await Task.Yield();
        Assert.NotNull(alerts.Pending); Assert.False(back.IsCompleted);
        Assert.Equal(Discard.Title, alerts.Pending.Title); Assert.Equal(Discard.Message, alerts.Pending.Message);
        Assert.Equal(Discard.Accept, alerts.Pending.Accept); Assert.Equal(Discard.Cancel, alerts.Pending.Cancel);
        alerts.Answer(accept);
        Assert.Equal(accept ? NavigationStatus.Completed : NavigationStatus.GuardRejected, (await Settle(back)).Status);
        Assert.Same(accept ? root : detail, context.Current!.ViewModel);
    });

    [Theory]
    [InlineData("caller")]
    [InlineData("root")]
    [InlineData("window")]
    public Task Typed_confirmation_cancellation_and_dismissal_release_the_waiter(string terminal) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>(); var model = (Leaf)context.Current!.ViewModel;
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current.View);
        using var cancellation = new CancellationTokenSource();
        var confirmation = model.Confirm(Discard, cancellation.Token);
        while (alerts.Pending == null && !confirmation.IsCompleted) await Task.Yield();
        Assert.NotNull(alerts.Pending);
        await Assert.ThrowsAsync<ModalPresentationBusyException>(() => model.Confirm(Discard, Token));
        if (terminal == "caller") cancellation.Cancel();
        else if (terminal == "root") Success(await Settle(factory.SetRoot<Leaf>(context.Window, options: Enforced, cancellationToken: Token)));
        else await Settle(context.Host.DisposeAsync().AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Settle(confirmation));
        if (terminal == "caller")
            await Assert.ThrowsAsync<ModalPresentationBusyException>(() => model.Confirm(Discard, Token));
        alerts.Answer(true); // A late answer cannot revive the cancelled result.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => confirmation);
    });

    [Fact]
    public Task Typed_confirmation_rejects_hidden_detached_and_precancelled_origins() => OnRootUI(async () =>
    {
        var context = await Open<Tabs>(); var tabs = (Tabs)context.Current!.ViewModel;
        var first = (Leaf)context.Deepest.Current!.ViewModel;
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.Confirm(Discard, Token));
        using var alerts = new HeadlessAlerts();
        alerts.Attach(context.Window, context.Deepest.Current.View);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.Confirm(Discard, new CancellationToken(true)));
        Assert.Null(alerts.Pending);
        Success(await tabs.Navigation.Select("archive", cancellationToken: Token));
        alerts.Attach(context.Window, context.Deepest.Current!.View);
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.Confirm(Discard, Token));
        Assert.Null(alerts.Pending);
    });
}

public sealed class ConfirmationModelTests
{
    private sealed class Model : ViewModelBase
    {
        internal Task<bool> Ask(CancellationToken token = default) => ConfirmAsync(new("Title", "Message", "Yes", "No"), token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Typed_presenter_returns_its_answer(bool answer)
    {
        var model = new Model(); model.ConfirmationRequested += (_, _) => Task.FromResult(answer);
        Assert.Equal(answer, await model.Ask(TestContext.Current.CancellationToken));
        await model.DismissAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => model.Ask(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Missing_or_ambiguous_presenters_are_rejected()
    {
        var model = new Model();
        await Assert.ThrowsAsync<InvalidOperationException>(() => model.Ask(TestContext.Current.CancellationToken));
        model.ConfirmationRequested += (_, _) => Task.FromResult(true);
        model.ConfirmationRequested += (_, _) => Task.FromResult(false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => model.Ask(TestContext.Current.CancellationToken));
        await model.DismissAsync();
    }

    [Fact]
    public async Task Dismissal_cancels_even_an_uncooperative_presenter()
    {
        var model = new Model(); var token = CancellationToken.None;
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        model.ConfirmationRequested += (_, cancellation) => { token = cancellation; return answer.Task; };
        var pending = model.Ask(TestContext.Current.CancellationToken);
        await model.DismissAsync();
        Assert.True(token.IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        answer.SetResult(true);
    }
}
