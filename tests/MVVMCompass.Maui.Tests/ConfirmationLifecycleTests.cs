using Microsoft.Maui.Controls;
using MVVMCompass.Core;

namespace MVVMCompass.Maui.Tests;

public sealed partial class UnifiedNavigationTests
{
    [Theory]
    [InlineData("back_to_root", false, false)]
    [InlineData("back_to_root", true, false)]
    [InlineData("back_to_root", false, true)]
    [InlineData("back_to_root", true, true)]
    [InlineData("factory_root", false, false)]
    [InlineData("factory_root", true, true)]
    [InlineData("screen_root", false, true)]
    [InlineData("screen_root", true, false)]
    public Task Hidden_screen_confirmation_is_authorized_only_while_navigation_awaits_its_guard(
        string operation, bool accept, bool background) => OnRootUI(async () =>
    {
        NavigationContext context;
        Leaf hidden;
        if (operation == "back_to_root")
        {
            context = await Open<Leaf>();
            Success(await ((Leaf)context.Current!.ViewModel).Navigation.NavigateTo<Detail>(cancellationToken: Token));
            hidden = (Leaf)context.Current!.ViewModel;
            Success(await hidden.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        }
        else
        {
            context = await Open<Tabs>();
            hidden = (Leaf)context.Deepest.Current!.ViewModel;
            Success(await ((Tabs)context.Current!.ViewModel).Navigation.Select("archive", cancellationToken: Token));
        }
        var visible = (Leaf)context.Deepest.Current!.ViewModel;
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Deepest.Current.View);
        await Assert.ThrowsAsync<InvalidOperationException>(() => hidden.Confirm(Discard, Token));
        hidden.Guard = () => background ? Task.Run(() => hidden.Confirm(Discard, Token), Token) : hidden.Confirm(Discard, Token);
        // Invoking CanNavigate directly does not grant permission to a hidden origin.
        await Assert.ThrowsAsync<InvalidOperationException>(() => hidden.CanNavigate());
        var navigating = operation switch
        {
            "back_to_root" => visible.Navigation.NavigateBackToRoot(cancellationToken: Token),
            "factory_root" => factory.SetRoot<Leaf>(context.Window, cancellationToken: Token),
            _ => visible.Navigation.SetRoot<Leaf>(cancellationToken: Token)
        };
        try
        {
            while (alerts.Pending == null && !navigating.IsCompleted) await Task.Yield();
            Assert.NotNull(alerts.Pending);
            Assert.False(navigating.IsCompleted);
            Assert.Same(visible, context.Deepest.Current!.ViewModel);
            alerts.Answer(accept);
            Assert.Equal(accept ? NavigationStatus.Completed : NavigationStatus.GuardRejected, (await Settle(navigating)).Status);
            Assert.Equal(accept, hidden.IsDismissed);
            if (!accept) Assert.Same(visible, context.Deepest.Current.ViewModel);
        }
        finally { hidden.Guard = null; }
    });

    [Fact]
    public Task Guard_authorization_does_not_allow_another_hidden_model_or_outlive_the_guard() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var root = (Leaf)context.Current!.ViewModel;
        Success(await root.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var hidden = (Leaf)context.Current!.ViewModel;
        Success(await hidden.Navigation.NavigateTo<Detail>(cancellationToken: Token));
        var visible = (Leaf)context.Current!.ViewModel;
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current.View);
        var release = RootSignal();
        Task<bool>? lateConfirmation = null;
        hidden.Guard = async () =>
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => root.Confirm(Discard, Token));
            lateConfirmation = Task.Run(async () => { await release.Task; return await hidden.Confirm(Discard, Token); }, Token);
            return false;
        };
        try
        {
            Assert.Equal(NavigationStatus.GuardRejected, (await Settle(visible.Navigation.NavigateBackToRoot(cancellationToken: Token))).Status);
            Assert.NotNull(lateConfirmation);
            release.TrySetResult();
            await Assert.ThrowsAsync<InvalidOperationException>(() => Settle(lateConfirmation));
            Assert.Null(alerts.Pending);
        }
        finally { release.TrySetResult(); hidden.Guard = null; }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Root_replacement_releases_the_alert_reservation_before_the_old_native_answer(bool external) => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current!.View);
        var original = ((Leaf)context.Current.ViewModel).Confirm(Discard, Token);
        while (alerts.Pending == null && !original.IsCompleted) await Task.Yield();
        var oldAlert = Assert.IsType<Microsoft.Maui.Controls.Internals.AlertArguments>(alerts.Pending);
        try
        {
            if (external)
            {
                context.Window.Page = new ContentPage();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Settle(original));
            }
            Success(await Settle(factory.SetRoot<Leaf>(context.Window, options: Enforced, cancellationToken: Token)));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Settle(original));
            var replacement = context.Host.CurrentContentNavigation!;
            alerts.Attach(context.Window, replacement.Current!.View);
            var model = (Leaf)replacement.Current.ViewModel;
            var next = model.Confirm(Discard, Token);
            while (ReferenceEquals(alerts.Pending, oldAlert) && !next.IsCompleted) await Task.Yield();
            Assert.NotSame(oldAlert, alerts.Pending);
            Assert.False(next.IsCompleted);
            alerts.Answer(true);
            Assert.True(await Settle(next));
        }
        finally { oldAlert.SetResult(false); }
    });

    [Fact]
    public Task Late_native_failure_cannot_release_a_new_roots_alert_reservation() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        using var alerts = new HeadlessAlerts(); alerts.Attach(context.Window, context.Current!.View);
        var original = ((Leaf)context.Current.ViewModel).Confirm(Discard, Token);
        while (alerts.Pending == null && !original.IsCompleted) await Task.Yield();
        var oldAlert = Assert.IsType<Microsoft.Maui.Controls.Internals.AlertArguments>(alerts.Pending);
        var lateError = new InvalidOperationException("late native alert failure");
        var observed = RootSignal();
        void Reported(Exception error, string _) { if (ReferenceEquals(error, lateError)) observed.TrySetResult(); }
        NavigationDiagnostics.Error += Reported;
        try
        {
            Success(await Settle(factory.SetRoot<Leaf>(context.Window, options: Enforced, cancellationToken: Token)));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Settle(original));
            var replacement = context.Host.CurrentContentNavigation!;
            alerts.Attach(context.Window, replacement.Current!.View);
            var model = (Leaf)replacement.Current.ViewModel;
            var next = model.Confirm(Discard, Token);
            while (ReferenceEquals(alerts.Pending, oldAlert) && !next.IsCompleted) await Task.Yield();
            Assert.NotSame(oldAlert, alerts.Pending);
            oldAlert.Result.TrySetException(lateError);
            await Settle(observed.Task);
            await Assert.ThrowsAsync<ModalPresentationBusyException>(() => model.Confirm(Discard, Token));
            alerts.Answer(true);
            Assert.True(await Settle(next));
        }
        finally { NavigationDiagnostics.Error -= Reported; oldAlert.Result.TrySetResult(false); }
    });

    [Fact]
    public Task Popup_models_require_an_application_supplied_confirmation_presenter() => OnRootUI(async () =>
    {
        var context = await Open<Leaf>();
        var (popup, showing) = await OpenPopup((Leaf)context.Current!.ViewModel);
        popup.ViewModel.Guard = () => popup.ViewModel.Confirm(Discard, Token);
        var rejected = await Settle(popup.ViewModel.Navigation.ClosePopup("answer", Token));
        Assert.Equal(NavigationStatus.Failed, rejected.Status);
        Assert.Contains("exactly one attached presenter", Assert.IsType<InvalidOperationException>(rejected.Error).Message);
        Assert.False(showing.IsCompleted);
        popup.ViewModel.ConfirmationRequested += (_, _) => Task.FromResult(true);
        Success(await Settle(popup.ViewModel.Navigation.ClosePopup("answer", Token)));
        Assert.Equal("answer", (await Settle(showing)).Result);
    });
}
