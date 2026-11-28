using MVVMCompass.Core;

namespace MVVMCompass.Sample;

internal sealed partial class UnifiedNativeCoverage
{
    internal async Task GuardConfirmationsAsync(PopupLifecycleProbe probe, MauiNavigationHostFactory factory)
    {
        // Use actual navigation transactions and real native Toolkit popup windows.
        // Native alert cases require UI input, so run them only in the focused suite.
        if (Environment.GetEnvironmentVariable("MVVMCOMPASS_SMOKE_SUITE") == "guards")
        {
            var number = 0;
            foreach (var presentation in new[] { "view", "window", "model" })
            foreach (var accept in new[] { false, true })
            {
                var detail = await OpenDetail();
                var view = (DemoDetailView)Root.Deepest.Current!.View;
                var title = "Guard confirmation " + ++number;
                detail.Guard = () => presentation switch
                {
                    "model" => detail.ConfirmDiscardAsync(title),
                    "window" => factory.DisplayAlertAsync(host.Window, title, "Discard unsaved changes?", "Discard", "Stay"),
                    _ => view.DisplayAlertAsync(title, "Discard unsaved changes?", "Discard", "Stay")
                };
                try
                {
                    var back = detail.Navigation.NavigateBack();
                    Check(!back.IsCompleted, title + ": Back waits for native alert input");
                    var result = await back.WaitAsync(TimeSpan.FromSeconds(90));
                    Check(result.Status == (accept ? NavigationStatus.Completed : NavigationStatus.GuardRejected),
                        title + $": {presentation} alert returns expected decision {accept}");
                    Check(ReferenceEquals(Current, detail) != accept, title + ": correct screen retained");
                }
                finally { detail.Guard = null; }
            }
        }

        foreach (var accept in new[] { false, true })
        {
            var detail = await OpenDetail();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            detail.Guard = async () => { entered.TrySetResult(); return await answer.Task; };
            var back = detail.Navigation.NavigateBack();
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                Check(!back.IsCompleted && ReferenceEquals(Current, detail), $"guard answer {accept}: Back waits on current screen");
                answer.TrySetResult(accept);
                var result = await back.WaitAsync(TimeSpan.FromSeconds(10));
                Check(result.Status == (accept ? NavigationStatus.Completed : NavigationStatus.GuardRejected),
                    $"guard answer {accept}: navigation respects asynchronous decision");
                Check(ReferenceEquals(Current, detail) != accept, $"guard answer {accept}: correct screen retained");
            }
            finally { answer.TrySetResult(false); detail.Guard = null; }
        }

        foreach (var accept in new[] { false, true })
        {
            var detail = await OpenDetail();
            var caption = "direct-guard-" + accept;
            detail.Guard = async () =>
            {
                var result = await detail.Navigation.DisplayPopup<DeferredNoticeModel, string?>(new() { ["caption"] = caption });
                return result.HasResult && result.Result == "accept";
            };
            // SConnect also invokes CanNavigate explicitly before some editor operations.
            var decision = detail.CanNavigate();
            try
            {
                var popup = await Notice(caption);
                Check(!decision.IsCompleted && host.Window.Navigation.ModalStack.Count == 1,
                    caption + ": direct CanNavigate call awaits visible native popup");
                Success(await popup.ViewModel.Navigation.ClosePopup(accept ? "accept" : "cancel"), caption + ": close popup");
                Check(await decision.WaitAsync(TimeSpan.FromSeconds(10)) == accept, caption + ": popup decision returned");
            }
            finally { detail.Guard = null; }
        }

        {
            var detail = await OpenDetail();
            detail.Guard = async () =>
            {
                var result = await detail.Navigation.DisplayPopup<DeferredNoticeModel, string?>();
                return result.HasResult && result.Result == "accept";
            };
            try
            {
                var back = await detail.Navigation.NavigateBack().WaitAsync(TimeSpan.FromSeconds(10));
                Check(!back.IsSuccess && back.Error is InvalidOperationException error && error.Message.Contains("navigation callbacks"),
                    "registered guard popup: navigator reports callback restriction");
                Check(ReferenceEquals(Current, detail) && host.Window.Navigation.ModalStack.Count == 0,
                    "registered guard popup: screen retained and no popup presented");
            }
            finally { detail.Guard = null; }
        }

        {
            var detail = await OpenDetail();
            var context = Root;
            PopupRequest<string?>? request = null;
            // Exact notification timing of SConnect BaseView.ShowIssueMessage's default overload.
            Task NotifyAsync()
            {
                request = detail.Navigation.RequestPopup<DeferredNoticeModel, string?>(
                    new() { ["caption"] = "sconnect-save-failed" }, requestKey: "save-failed");
                return Task.CompletedTask;
            }
            detail.Guard = async () => { await NotifyAsync(); return false; };
            try
            {
                var back = await detail.Navigation.NavigateBack().WaitAsync(TimeSpan.FromSeconds(10));
                Check(back.Status == NavigationStatus.GuardRejected, "SConnect notification: Back rejected before dismissal");
                var popup = await Notice("sconnect-save-failed");
                Check(ReferenceEquals(context.Deepest.Current!.ViewModel, detail) && !request!.Completion.IsCompleted,
                    "SConnect notification: native popup shown over retained editor");
                Success(await popup.ViewModel.Navigation.ClosePopup("acknowledged"), "SConnect notification: close explanation");
                Check((await request!.Completion.WaitAsync(TimeSpan.FromSeconds(10))).Status == PopupRequestStatus.Completed,
                    "SConnect notification: deferred result completed");
            }
            finally { detail.Guard = null; }
        }

        {
            var detail = await OpenDetail();
            using var cancellation = new CancellationTokenSource();
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            PopupRequest<string?>? request = null;
            detail.Guard = async () =>
            {
                request = detail.Navigation.RequestPopup<DeferredNoticeModel, string?>(
                    new() { ["caption"] = "awaited-deferred-guard" }, cancellationToken: cancellation.Token);
                entered.TrySetResult();
                return (await request.Completion).PopupResult?.Result == "accept";
            };
            var back = detail.Navigation.NavigateBack();
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
                await Task.Delay(150);
                Check(!back.IsCompleted && !request!.Completion.IsCompleted && host.Window.Navigation.ModalStack.Count == 0,
                    "awaited deferred guard: callback and presentation both wait");
            }
            finally { cancellation.Cancel(); }
            try
            {
                Check((await back.WaitAsync(TimeSpan.FromSeconds(10))).Status == NavigationStatus.GuardRejected,
                    "awaited deferred guard: cancellation releases guard");
                Check((await request!.Completion).Status == PopupRequestStatus.Cancelled
                    && probe.Opened.All(view => view.ViewModel.Caption != "awaited-deferred-guard"),
                    "awaited deferred guard: cancelled request never presented");
            }
            finally { detail.Guard = null; }
        }

#if IOS
        // UIKit removes the old alert with the page without completing its native
        // result task. A replacement root must still be able to present an alert.
        Success(await Current.Navigation.SetRoot<WelcomeViewModel>(), "root alert: reset home");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await Ready(Root.Deepest.Current!.View);
            var confirmation = Current.ConfirmDiscardAsync("Root replacement confirmation");
            await Until(() => confirmation.IsCompleted || NativeCoveragePlatform.IsNativeAlertVisible(host.Window));
            if (confirmation.IsCompleted) await confirmation;
            Check(!confirmation.IsCompleted && NativeCoveragePlatform.IsNativeAlertVisible(host.Window),
                $"root alert {attempt}: native confirmation is visible");
            Success(await factory.SetRoot<WelcomeViewModel>(host.Window, options: new() { Mode = RootTransitionMode.Enforced }),
                $"root alert {attempt}: replace root while native confirmation is open");
            try
            {
                await confirmation.WaitAsync(TimeSpan.FromSeconds(10));
                Check(false, "root alert: old confirmation should be cancelled");
            }
            catch (OperationCanceledException) { }
            await Until(() => !NativeCoveragePlatform.IsNativeAlertVisible(host.Window));
        }
#endif

        Success(await Current.Navigation.SetRoot<WelcomeViewModel>(), "guard confirmations: restore home");
        Check(host.Window.Navigation.ModalStack.Count == 0 && probe.Subscribers == 0,
            "guard confirmations: all native popups and subscriptions released");
        probe.Opened.Clear(); probe.Created.Clear();

        async Task<DemoViewModel> OpenDetail()
        {
            Success(await Current.Navigation.SetRoot<WelcomeViewModel>(), "guard confirmations: reset root");
            Success(await Current.Navigation.NavigateTo<DemoDetailViewModel>(), "guard confirmations: push editor");
            return Current;
        }

        async Task<DeferredNoticeView> Notice(string caption)
        {
            await Until(() => probe.Opened.Any(view => view.ViewModel.Caption == caption));
            var view = probe.Opened.Last(view => view.ViewModel.Caption == caption);
            await Ready(view.CountLabel);
            Check(view.CountLabel.Handler != null && view.OnMainThread, caption + ": popup has native UI handler");
            return view;
        }
    }
}
