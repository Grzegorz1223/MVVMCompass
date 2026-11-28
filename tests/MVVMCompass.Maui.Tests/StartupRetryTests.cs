using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using MVVMCompass.Core;

namespace MVVMCompass.Maui.Tests;

public sealed partial class UnifiedNavigationTests
{
    [Fact]
    public Task Retry_requires_root_failure_recovery_after_a_committed_startup_failure() => OnRootUI(async () =>
    {
        var actions = services.GetRequiredService<RootActions>();
        actions.Appear = _ => throw new InvalidOperationException("activation");
        var window = factory.CreateWindow<ApplicationRoot>();
        var host = MauiNavigationHostFactory.GetOrCreateHost(window); hosts.Add(host);
        var original = await Settle(factory.WaitForInitializationAsync(window, Token));
        Assert.Equal(NavigationStatus.Failed, original.Status);
        Assert.True(original.HasCommitted);
        Assert.NotNull(host.CurrentRoot);
        var page = window.Page;
        actions.Appear = null;
        Assert.Equal(NavigationStatus.InvalidOrigin, (await Settle(factory.RetryInitializationAsync(window, Token))).Status);
        Assert.Same(page, window.Page);
        Assert.Single(actions.Created);
    });

    [Fact]
    public Task Retry_reuses_the_resolver_on_UI_preserves_parameters_and_keeps_the_original_result() => OnRootUI(async () =>
    {
        var attempts = 0; var thread = Environment.CurrentManagedThreadId;
        var window = factory.CreateWindow(_ =>
        {
            Assert.Equal(thread, Environment.CurrentManagedThreadId);
            return ++attempts == 1 ? Task.FromException<InitialRoot>(new InvalidOperationException("offline"))
                : Task.FromResult(InitialRoot.For<Leaf>(new Dictionary<string, object> { ["filter"] = "retry parameter" }));
        });
        var host = MauiNavigationHostFactory.GetOrCreateHost(window); hosts.Add(host);
        var original = await Settle(factory.WaitForInitializationAsync(window, Token));
        Assert.Equal(NavigationStatus.Failed, original.Status);
        Success(await Settle(Task.Run(() => factory.RetryInitializationAsync(window, Token), Token)));
        Assert.Equal("retry parameter", ((Leaf)host.CurrentContentNavigation!.Current!.ViewModel).Filter);
        Assert.Equal(2, attempts);
        Assert.Same(original, await factory.WaitForInitializationAsync(window, Token));
        var page = window.Page;
        Assert.Equal(NavigationStatus.InvalidOrigin, (await Settle(factory.RetryInitializationAsync(window, Token))).Status);
        Assert.Equal(2, attempts); Assert.Same(page, window.Page);
    });

    [Fact]
    public Task Retry_repeated_failure_keeps_fallback_and_allows_a_later_attempt() => OnRootUI(async () =>
    {
        var attempts = 0;
        var window = factory.CreateWindow(_ => ++attempts < 3
            ? Task.FromException<InitialRoot>(new InvalidOperationException($"failure {attempts}"))
            : Task.FromResult(InitialRoot.For<Leaf>()));
        hosts.Add(MauiNavigationHostFactory.GetOrCreateHost(window));
        await Settle(factory.WaitForInitializationAsync(window, Token));
        var fallback = window.Page;
        var result = await Settle(factory.RetryInitializationAsync(window, Token));
        Assert.Equal(NavigationStatus.Failed, result.Status); Assert.Equal("failure 2", result.Error!.Message);
        Assert.Same(fallback, window.Page);
        Success(await Settle(factory.RetryInitializationAsync(window, Token)));
        Assert.NotSame(fallback, window.Page);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Retry_supports_known_roots_and_committed_root_recovery(bool laterFailure) => OnRootUI(async () =>
    {
        var actions = services.GetRequiredService<RootActions>();
        if (!laterFailure) actions.Appear = _ => throw new InvalidOperationException("activation");
        var window = factory.CreateWindow<ApplicationRoot>(new() { ["filter"] = "original" }, new()
        { RootFailureContentFactory = _ => new Label { Text = "Retry" } });
        var host = MauiNavigationHostFactory.GetOrCreateHost(window); hosts.Add(host);
        await Settle(factory.WaitForInitializationAsync(window, Token));
        if (laterFailure)
        {
            actions.Appear = _ => throw new InvalidOperationException("activation");
            Assert.Equal(NavigationStatus.Failed, (await Settle(factory.SetRoot<ApplicationRoot>(window, cancellationToken: Token))).Status);
        }
        Assert.Null(host.CurrentRoot);
        Assert.All(actions.Created, model => Assert.True(model.IsDismissed));
        actions.Appear = null;
        Success(await Settle(factory.RetryInitializationAsync(window, Token)));
        Assert.Equal("original", ((ApplicationRoot)host.CurrentContentNavigation!.Current!.ViewModel).Filter);
    });

    [Theory]
    [InlineData("cancel")]
    [InlineData("supersede")]
    [InlineData("close")]
    public Task Retry_cancels_uncooperative_resolution_and_ignores_late_success(string terminal) => OnRootUI(async () =>
    {
        var attempts = 0; var entered = RootSignal();
        var resolution = new TaskCompletionSource<InitialRoot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var resolverToken = CancellationToken.None;
        var window = factory.CreateWindow(token =>
        {
            if (++attempts == 1) throw new InvalidOperationException("startup");
            resolverToken = token; entered.TrySetResult(); return resolution.Task;
        });
        var host = MauiNavigationHostFactory.GetOrCreateHost(window); hosts.Add(host);
        await Settle(factory.WaitForInitializationAsync(window, Token));
        using var cancellation = new CancellationTokenSource();
        var retry = factory.RetryInitializationAsync(window, cancellation.Token);
        await Settle(entered.Task);
        Assert.Equal(NavigationStatus.Busy, (await factory.RetryInitializationAsync(window, Token)).Status);
        if (terminal == "cancel") cancellation.Cancel();
        else if (terminal == "supersede") Success(await Settle(factory.RequestRoot<Leaf>(window, options: Enforced, cancellationToken: Token).Completion));
        else await Settle(host.DisposeAsync().AsTask());
        Assert.Equal(terminal == "supersede" ? NavigationStatus.Superseded : NavigationStatus.Cancelled, (await Settle(retry)).Status);
        Assert.True(resolverToken.IsCancellationRequested); Assert.Equal(2, attempts);
        var page = window.Page;
        resolution.SetResult(InitialRoot.For<ApplicationRoot>());
        await host.DispatchContentAsync(() => { });
        Assert.Same(page, window.Page); Assert.Empty(services.GetRequiredService<RootActions>().Created);
    });

    [Fact]
    public Task Retry_rejects_initial_attempt_foreign_closed_cancelled_and_reentrant_calls() => OnRootUI(async () =>
    {
        var resolution = new TaskCompletionSource<InitialRoot>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = factory.CreateWindow(_ => resolution.Task);
        var host = MauiNavigationHostFactory.GetOrCreateHost(window); hosts.Add(host);
        Assert.Equal(NavigationStatus.Busy, (await factory.RetryInitializationAsync(window, Token)).Status);
        Assert.Equal(NavigationStatus.Cancelled, (await factory.RetryInitializationAsync(window, new CancellationToken(true))).Status);
        await Assert.ThrowsAsync<ArgumentException>(() => factory.RetryInitializationAsync(new Window(new ContentPage()), Token));
        resolution.SetResult(InitialRoot.For<Leaf>());
        Success(await Settle(factory.WaitForInitializationAsync(window, Token)));
        var model = (Leaf)host.CurrentContentNavigation!.Current!.ViewModel;
        model.Guard = async () =>
        {
            Assert.Equal(NavigationStatus.Reentrant, (await factory.RetryInitializationAsync(window, Token)).Status);
            return false;
        };
        Assert.Equal(NavigationStatus.GuardRejected, (await Settle(factory.SetRoot<ApplicationRoot>(window, cancellationToken: Token))).Status);
        await Settle(host.DisposeAsync().AsTask());
        Assert.Equal(NavigationStatus.InvalidOrigin, (await factory.RetryInitializationAsync(window, Token)).Status);
    });
}
