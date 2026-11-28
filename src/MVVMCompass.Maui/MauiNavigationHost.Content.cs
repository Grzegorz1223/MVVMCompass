using MVVMCompass.Core;
using MVVMCompass.Services;
using Microsoft.Maui.Dispatching;

namespace MVVMCompass;

internal sealed partial class MauiNavigationHost
{
    /// <summary>Gets the custom content scope at the visible window or modal root.</summary>
    public NavigationContext? CurrentContentNavigation
    {
        get
        {
            var visible = Window.Navigation.ModalStack.LastOrDefault() ?? Window.Page;
            return ownedPages.Select(item => item.Entry.ViewModel).OfType<NavigationContext>()
                .LastOrDefault(context => !context.IsClosed && visible != null && context.OwnsPage(visible));
        }
    }

    /// <summary>Installs a persistent custom toolbar and view-based stacks in this window.</summary>
    public async Task<NavigationOutcome<MauiNavigationRoot<NavigationContext>>> ReplaceContentRootAsync(
        NavigationRequest<NavigationDefinition> request, Action<NavigationView>? configure = null,
        CancellationToken cancellationToken = default, RootTransitionMode? applicationMode = null, bool submitted = false)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Parameter);
        var result = await RunReplacementAsync(request,
            ContentRootFactory(() => new NavigationContext(this, request.Parameter, false), context =>
            {
                var page = context.CreatePage();
                configure?.Invoke(context.View);
                return page;
            }),
            async (entry, definition, token) =>
            {
                entry.ViewModel.Attach(entry);
                await entry.InitializeAsync(definition, token);
            }, cancellationToken, applicationMode, submitted);
        return result;
    }

    internal async Task<NavigationOutcome<MauiNavigationRoot<NavigationContext>>> InitializeContentRootAsync(
        Func<CancellationToken, Task<InitialRoot>> resolve, RegisteredScreenFactory registry, bool submitted,
        CancellationToken cancellationToken = default, bool requireEmptyRoot = false)
    {
        NavigationDefinition? definition = null;
        using var resolverCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        return await RunReplacementAsync(new NavigationRequest<object?>(null),
            ContentRootFactory(() => new NavigationContext(this, definition!, false), context => context.CreatePage()),
            async (entry, _, token) =>
            {
                entry.ViewModel.Attach(entry);
                await entry.InitializeAsync(definition!, token);
            }, resolverCancellation.Token, submitted: submitted, prepare: async token =>
            {
                Task<InitialRoot>? resolution = null;
                InitialRoot selected;
                try
                {
                    resolution = resolve(token) ?? throw new InvalidOperationException("The initial-root resolver returned no task.");
                    selected = await resolution.WaitAsync(token);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    // A resolver may ignore cancellation. Let the enforced request/closure
                    // proceed and observe a late fault without retaining this host's context.
                    if (resolution != null) ObserveAbandonedResolution(resolution);
                    throw;
                }
                catch (OperationCanceledException)
                {
                    resolverCancellation.Cancel();
                    throw;
                }
                token.ThrowIfCancellationRequested();
                if (selected == null) throw new InvalidOperationException("The initial-root resolver returned no root.");
                definition = registry.Definition(selected.ViewModelType,
                    selected.Parameters == null ? null : new Dictionary<string, object>(selected.Parameters));
            }, requireEmptyRoot: requireEmptyRoot);
    }

    private static void ObserveAbandonedResolution(Task task)
    {
        if (ExecutionContext.IsFlowSuppressed()) Observe();
        else using (ExecutionContext.SuppressFlow()) Observe();
        void Observe() => _ = task.ContinueWith(static completed => { _ = completed.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    internal async Task<bool> ShowBootstrapFailureAsync(Page bootstrap, Func<bool> isCurrent, Func<View> createContent)
    {
        var result = await coordinator.SubmitAsync(new NavigationRequest<object?>(null), async operation =>
        {
            using var gate = await RootOperationGate.EnterAsync(Window, operation.CancellationToken);
            if (IsClosed || CurrentRoot != null || !ReferenceEquals(Window.Page, bootstrap)) return true;
            if (!isCurrent()) return false;
            var content = createContent();
            // User content factories can submit another root while executing.
            if (!isCurrent()) return false;
            operation.BeginCommit();
            installing = true;
            try { Window.Page = new ContentPage { Content = content }; }
            finally { installing = false; }
            return true;
        });
        if (result.Error != null)
            throw new InvalidOperationException("The window's bootstrap error page could not be displayed.", result.Error);
        return result.IsSuccess && result.Value;
    }

    internal NavigationEntry<ViewModelBase> ClaimContentScreen(ViewModelBase model)
    {
        if (model.Ownership.Parent != null || NavigationEntryScope.IsOwned(model) || PopupOwnership.IsOwnedModel(model))
            throw new InvalidOperationException("Each navigation entry requires a fresh, unowned view model.");
        return Claim(model, () => coordinator.AttachEntry(model, model.Lifetime));
    }

    internal NavigationEntry<NavigationContext> CreateContentScope(NavigationContext context) =>
        Claim(context, () => coordinator.CreateEntry(context));

    internal Task DispatchContentAsync(Action callback) => Window.Dispatcher.DispatchAsync(callback);
    internal bool IsContentCallback => InHostCallback() || NavigationCallbackScope.IsActive(coordinator);

    internal async Task<NavigationOutcome<T>> RunContentOperationAsync<T>(NavigationContext scope,
        NavigationRequestOptions? options, Func<NavigationOperationContext<object?>, Task<T>> callback, CancellationToken token)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, closingToken);
        var request = new NavigationRequest<object?>(null)
        {
            Origin = options?.Origin, Priority = options?.Priority ?? NavigationPriority.Normal,
            CoalescingKey = options?.CoalescingKey, RejectIfBusy = options?.RejectIfBusy ?? false
        };
        return await coordinator.RunAsync(request, async operation =>
        {
            using var callbacks = NavigationCallbackScope.Enter(this);
            using var gate = await RootOperationGate.EnterAsync(Window, operation.CancellationToken);
            if (IsClosed || scope.IsClosed) operation.Reject(NavigationStatus.InvalidOrigin);
            var parent = execution.Value;
            var frame = new Execution(this, parent) { Committed = () => operation.HasCommitted, CancellationToken = operation.CancellationToken };
            execution.Value = frame;
            activeCancellation = linked;
            try { return await callback(operation); }
            finally
            {
                activeCancellation = null; frame.Executing = false; execution.Value = parent;
                ObserveNativeTree();
            }
        }, linked.Token);
    }

    internal async Task PresentContentModalAsync(NavigationContext context, NavigationEntry<NavigationContext> entry)
    {
        var page = context.PresentedPage;
        // The custom scope supplies its own guarded dismissal gesture. A native sheet must not dismiss first.
        Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.Page.SetModalPresentationStyle(page.On<Microsoft.Maui.Controls.PlatformConfiguration.iOS>(),
            Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific.UIModalPresentationStyle.FullScreen);
        var owned = new MauiNavigationPage<NavigationContext>(page, page, entry, Window.Page!, true);
        TrackPage(owned);
        try
        {
            containerMutation++;
            await WaitForNativePresentationAsync(Window.Navigation.ModalStack.LastOrDefault() ?? Window.Page!, entry.Lifetime.Token);
            await Window.Navigation.PushModalAsync(page, context.View.Presenter.AnimateNavigation);
            await WaitForNativePresentationAsync(page, entry.Lifetime.Token);
            owned.WasPresented = Window.Navigation.ModalStack.Contains(page);
            if (!owned.WasPresented) throw new InvalidOperationException("The modal was not installed.");
        }
        finally
        {
            containerMutation--;
            if (!Window.Navigation.ModalStack.Contains(page)) ForgetPages([owned]);
        }
    }

    private void ContentModalPopping(object? sender, ModalPoppingEventArgs args)
    {
        if (containerMutation != 0 || IsClosed || CurrentContentNavigation is not { IsModal: true } context ||
            !context.OwnsPage(args.Modal)) return;
        args.Cancel = true;
        context.RequestPlatformModalClose();
    }

    internal async Task CloseContentModalAsync(NavigationContext context)
    {
        var page = context.PresentedPage;
        if (!ReferenceEquals(Window.Navigation.ModalStack.LastOrDefault(), page))
            throw new InvalidOperationException("Only the visible modal can be closed.");
        try
        {
            containerMutation++;
            await Window.Navigation.PopModalAsync(context.View.Presenter.AnimateNavigation);
            await FinishNativeRemovalAsync();
        }
        finally { containerMutation--; }
        if (Window.Navigation.ModalStack.Contains(page)) throw new InvalidOperationException("The platform retained the modal.");
        await DismissTreeAsync(page, context.ScopeEntry, ViewModelTree.Collect(page), DismissalReason.Back);
        await ActivateVisibleEntriesAsync();
        CurrentContentNavigation?.RefreshState();
    }
}
