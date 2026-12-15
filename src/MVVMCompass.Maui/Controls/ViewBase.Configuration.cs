using System.Collections.ObjectModel;
using CommunityToolkit.Maui;
using Microsoft.Extensions.DependencyInjection;
using MVVMCompass.Services;

namespace MVVMCompass;

public abstract partial class ViewBase
{
    /// <summary>Enables a right swipe on the active body. CanNavigate guards it just like toolbar and platform Back.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(BackSwipeChanged))]
    public partial bool IsBackSwipeEnabled { get; set; }

    /// <summary>The default toolbar title.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial string? Title { get; set; } = "";

    /// <summary>Persistent custom content in the toolbar center.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial View? ToolbarCenterContent { get; set; }

    /// <summary>The toolbar center template.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial DataTemplate? ToolbarCenterTemplate { get; set; }

    /// <summary>The template for each right-side toolbar button.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial DataTemplate? ToolbarItemTemplate { get; set; }

    /// <summary>The template for the automatic Back, Menu, or Close button.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial DataTemplate? ToolbarLeadingTemplate { get; set; }

    /// <summary>Toolbar visibility, inherited when unset.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(VisualChanged))]
    public partial bool? IsToolbarVisible { get; set; }

    private static void BackSwipeChanged(BindableObject view, object oldValue, object newValue) =>
        ((ViewBase)view).Navigator?.Context.RootContext.RefreshState();

    /// <summary>Gets right-side toolbar actions. An empty, explicitly assigned collection clears inherited actions.</summary>
    public ObservableCollection<ToolbarButton> ToolbarItems
    {
        get { EnsureToolbar(); return Toolbar!.RightItems ??= new(); }
        set { EnsureToolbar(); Toolbar!.RightItems = value; }
    }
    /// <summary>Resolves a service from this destination's owned scope.</summary>
    public TService GetService<TService>() where TService : notnull =>
        (NavigationEntryScope.For(this) ?? throw new InvalidOperationException("This view is not owned by navigation.")).GetRequiredService<TService>();

    private void EnsureToolbar() => Toolbar ??= new NavigationToolbarDefinition();
    private static void VisualChanged(BindableObject bindable, object oldValue, object newValue)
    {
        var view = (ViewBase)bindable;
        view.EnsureToolbar();
        if (view.IsSet(TitleProperty)) view.Toolbar!.Title = view.Title;
        if (view.IsSet(ToolbarCenterContentProperty)) view.Toolbar!.CenterContent = view.ToolbarCenterContent;
        if (view.IsSet(ToolbarCenterTemplateProperty)) view.Toolbar!.CenterContentTemplate = view.ToolbarCenterTemplate;
        if (view.IsSet(ToolbarItemTemplateProperty)) view.Toolbar!.RightItemTemplate = view.ToolbarItemTemplate;
        if (view.IsSet(IsToolbarVisibleProperty)) view.Toolbar!.IsVisible = view.IsToolbarVisible;
        view.Navigator?.Context.RootContext.RefreshState();
    }
}
