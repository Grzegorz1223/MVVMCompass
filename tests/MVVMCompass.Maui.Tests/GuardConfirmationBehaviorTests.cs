using MVVMCompass.Core;

namespace MVVMCompass.Maui.Tests;

public sealed partial class UnifiedNavigationTests
{
    // Exercise the real navigator, rather than only invoking CanNavigate directly.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Guard_confirmation_can_await_an_external_answer_during_back(bool accept) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var root = (Leaf)context.Current!.ViewModel;
        Success(await root.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        var entered = RootSignal();
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        detail.Guard = async () => { entered.TrySetResult(); return await answer.Task; };

        var navigating = detail.Navigation.NavigateBack(Token);
        try
        {
            await Settle(entered.Task);
            Assert.False(navigating.IsCompleted);
            Assert.Same(detail, context.Current!.ViewModel);
            answer.SetResult(accept);

            var result = await Settle(navigating);
            Assert.Equal(accept ? NavigationStatus.Completed : NavigationStatus.GuardRejected, result.Status);
            Assert.Same(accept ? root : detail, context.Current!.ViewModel);
        }
        finally { answer.TrySetResult(false); detail.Guard = null; }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Guard_confirmation_registered_popup_works_when_guard_is_called_outside_navigation(bool accept) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var model = (Leaf)context.Current!.ViewModel;
        var opened = NextPopup();
        model.Guard = async () =>
        {
            var result = await model.Navigation.DisplayPopup<PopupModel, string?>(cancellationToken: Token);
            return result.HasResult && result.Result == "accept";
        };

        var decision = model.CanNavigate();
        var popup = await Opened(opened);
        Assert.False(decision.IsCompleted);
        Assert.Single(context.Window.Navigation.ModalStack);
        Success(await popup.ViewModel.Navigation.ClosePopup(accept ? "accept" : "cancel", Token));
        Assert.Equal(accept, await decision.WaitAsync(TimeSpan.FromSeconds(10), Token));
        Assert.Same(model, context.Current!.ViewModel);
        model.Guard = null;
    });

    [Fact]
    public Task Guard_confirmation_registered_popup_is_rejected_when_back_invokes_the_guard() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var root = (Leaf)context.Current!.ViewModel;
        Success(await root.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        var opened = NextPopup();
        detail.Guard = async () =>
        {
            var result = await detail.Navigation.DisplayPopup<PopupModel, string?>(cancellationToken: Token);
            return result.HasResult && result.Result == "accept";
        };

        var result = await Settle(detail.Navigation.NavigateBack(Token));
        Assert.False(result.IsSuccess);
        Assert.Contains("navigation callbacks", Assert.IsType<InvalidOperationException>(result.Error).Message);
        Assert.Same(detail, context.Current!.ViewModel);
        Assert.False(opened.Task.IsCompleted);
        Assert.Empty(context.Window.Navigation.ModalStack);
        detail.Guard = null;
    });

    [Fact]
    public Task Guard_confirmation_sconnect_notification_pattern_opens_after_rejected_back() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        Success(await ((Leaf)context.Current!.ViewModel).Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        var opened = NextPopup();
        PopupRequest<string?>? request = null;
        // SConnect BaseView.ShowIssueMessage defaults to waitForDismissal: false.
        Task NotifyAsync()
        {
            request = detail.Navigation.RequestPopup<PopupModel, string?>(requestKey: "save-failed", cancellationToken: Token);
            return Task.CompletedTask;
        }
        detail.Guard = async () => { await NotifyAsync(); return false; };

        var navigation = await Settle(detail.Navigation.NavigateBack(Token));
        Assert.Equal(NavigationStatus.GuardRejected, navigation.Status);
        var popup = await Opened(opened);
        Assert.False(request!.Completion.IsCompleted);
        Assert.Same(detail, context.Current!.ViewModel);
        Success(await popup.ViewModel.Navigation.ClosePopup("acknowledged", Token));
        Assert.Equal(PopupRequestStatus.Completed, (await Settle(request.Completion)).Status);
        Assert.Same(detail, context.Current!.ViewModel);
        detail.Guard = null;
    });

    [Fact]
    public Task Guard_confirmation_awaiting_deferred_result_waits_until_request_is_cancelled() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        Success(await ((Leaf)context.Current!.ViewModel).Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var detail = (Detail)context.Current!.ViewModel;
        var entered = RootSignal(); var opened = NextPopup();
        using var cancellation = new CancellationTokenSource();
        PopupRequest<string?>? request = null;
        detail.Guard = async () =>
        {
            request = detail.Navigation.RequestPopup<PopupModel, string?>(cancellationToken: cancellation.Token);
            entered.TrySetResult();
            var outcome = await request.Completion;
            return outcome.PopupResult?.Result == "accept";
        };

        var navigating = detail.Navigation.NavigateBack(Token);
        try
        {
            await Settle(entered.Task);
            await Task.Delay(100, Token); // Give queued presentation a chance to run.
            Assert.False(navigating.IsCompleted);
            Assert.False(opened.Task.IsCompleted);
            Assert.False(request!.Completion.IsCompleted);
            Assert.Empty(context.Window.Navigation.ModalStack);
        }
        finally { cancellation.Cancel(); }
        Assert.Equal(NavigationStatus.GuardRejected, (await Settle(navigating)).Status);
        Assert.Equal(PopupRequestStatus.Cancelled, (await Settle(request!.Completion)).Status);
        Assert.False(opened.Task.IsCompleted);
        detail.Guard = null;
    });
}
