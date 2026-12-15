using CommunityToolkit.Maui;

namespace MVVMCompass;

/// <summary>Observable state supplied to a customer loading presentation.</summary>
public sealed partial class LoadingPresentationContext : BindableObject
{
    /// <summary>Gets the most recent active loading category, or Loading for direct IsBusy state.</summary>
    [BindableProperty]
    public partial LoadingType LoadingType { get; } = LoadingType.Loading;

    /// <summary>Gets the binding context of the view that declared the active loading template.</summary>
    [BindableProperty]
    public partial object? Owner { get; }

    internal void Update(LoadingType type, object? owner)
    {
        SetValue(loadingTypePropertyKey, type);
        SetValue(ownerPropertyKey, owner);
    }

    internal void Clear() => SetValue(ownerPropertyKey, null);
}

public abstract partial class ViewBase
{
    private readonly object loadingGate = new();
    private readonly List<LoadingToken> loadingTokens = [];

    /// <summary>Gets or sets a loading template. Null inherits the closest active ancestor's template.</summary>
    /// <remarks>The window/modal root renders one overlay. Content inherits the declaring view's binding context and resources,
    /// is reused while that view/template remains active, and is shown from the deepest active screen's IsBusy state.</remarks>
    [BindableProperty(PropertyChangedMethodName = nameof(BusyPresentationChanged))]
    public partial DataTemplate? BusyOverlayTemplate { get; set; }

    /// <summary>Gets or sets a loading template whose binding context reports the loading category and declaring owner.</summary>
    /// <remarks>The closest active declaration wins. On the same view this template takes precedence over BusyOverlayTemplate.</remarks>
    [BindableProperty(PropertyChangedMethodName = nameof(BusyPresentationChanged))]
    public partial DataTemplate? LoadingPresentationTemplate { get; set; }

    /// <summary>Gets or sets the loading backdrop independently of template selection. Null inherits the nearest active ancestor; the library fallback is #33FFFFFF.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(LoadingBackdropChanged))]
    public partial Brush? LoadingBackdrop { get; set; }

    /// <summary>Gets or sets whether this view and its active descendants allow the default indicator. The default is true. Custom templates take precedence.</summary>
    /// <remarks>Any active ancestor can disable the fallback. This changes visual presentation only; it does not change IsBusy or navigation guards.</remarks>
    [BindableProperty(PropertyChangedMethodName = nameof(BusyPresentationChanged))]
    public partial bool UseDefaultBusyIndicator { get; set; } = true;

    private static void LoadingBackdropChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (ViewBase)bindable;
        if (newValue is Brush brush) SetInheritedBindingContext(brush, view.BindingContext);
        view.NotifyLoadingStateChanged();
    }

    private static void BusyPresentationChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((ViewBase)bindable).Navigator?.Context.RootContext.View.RefreshBusy();

    internal (bool Requested, LoadingType Type) LoadingState
    {
        get
        {
            lock (loadingGate)
            {
                if (loadingTokens.Count != 0) return (true, loadingTokens[^1].Type);
                return (IsBusy, LoadingType.Loading);
            }
        }
    }

    private IDisposable AddLoadingToken(LoadingType type)
    {
        LoadingToken token;
        lock (loadingGate)
        {
            token = new(this, type);
            loadingTokens.Add(token);
        }
        NotifyLoadingStateChanged();
        return token;
    }

    private void ReleaseLoadingToken(LoadingToken token)
    {
        lock (loadingGate)
        {
            if (!loadingTokens.Remove(token)) return;
        }
        NotifyLoadingStateChanged();
    }

    private bool ClearLoadingTokens()
    {
        LoadingToken[] removed;
        lock (loadingGate)
        {
            if (loadingTokens.Count == 0) return false;
            removed = [.. loadingTokens];
            loadingTokens.Clear();
        }
        foreach (var token in removed) token.Detach();
        return true;
    }

    private void NotifyLoadingStateChanged()
    {
        if (Navigator is not { } navigator) return;
        var root = navigator.Context.RootContext;
        void Refresh()
        {
            if (!root.IsClosed) root.View.RefreshBusy();
        }
        if (root.Window.Dispatcher.IsDispatchRequired) root.Window.Dispatcher.Dispatch(Refresh);
        else Refresh();
    }

    private sealed class LoadingToken(ViewBase owner, LoadingType type) : IDisposable
    {
        private ViewBase? owner = owner;
        internal LoadingType Type { get; } = type;
        public void Dispose() => Interlocked.Exchange(ref owner, null)?.ReleaseLoadingToken(this);
        internal void Detach() => Interlocked.Exchange(ref owner, null);
    }
}
