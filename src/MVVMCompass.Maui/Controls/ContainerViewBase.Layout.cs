using CommunityToolkit.Maui;

namespace MVVMCompass;

public abstract partial class ContainerViewBase
{
    /// <summary>Optional frame around the tabs, shared content and detail. Include a ContentPresenter; the header and footer remain outside the frame.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial ControlTemplate? BodyTemplate { get; set; }

    /// <summary>Insets the retained detail presenter without moving the rail, shared content or overlays.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.Insets))]
    public partial Thickness DetailMargin { get; set; }

    /// <summary>Optional replacement for the entire tab row, including application-owned trailing chrome.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? TabBarContent { get; set; }

    /// <summary>Whether the tab selector row occupies layout space.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial bool IsTabBarVisible { get; set; } = true;

    /// <summary>Whether built-in tab selection input is enabled. Trailing controls remain interactive.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial bool IsTabBarEnabled { get; set; } = true;

    /// <summary>Height of the horizontal tab row; -1 uses its natural height.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(ValidTabBarHeight))]
    public partial double TabBarHeight { get; set; } = -1d;

    /// <summary>Content beside the detail body, below shared content.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? LeadingContent { get; set; }

    /// <summary>Width reserved for visible leading body content.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(ValidLeadingWidth))]
    public partial GridLength LeadingContentWidth { get; set; } = GridLength.Auto;

    /// <summary>Whether leading body content occupies layout space.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial bool IsLeadingContentVisible { get; set; } = true;

    /// <summary>Overlay across the detail and leading body content, below shared content.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? BodyRowOverlayContent { get; set; }

    private static bool ValidTabBarHeight(BindableObject _, object value) =>
        value is double height && double.IsFinite(height) && height >= -1;

    private static bool ValidLeadingWidth(BindableObject _, object value) =>
        value is GridLength length && double.IsFinite(length.Value) && length.Value >= 0;

    /// <summary>Gets declared tab metadata, including hidden destinations and any eagerly prepared models.</summary>
    public IReadOnlyList<NavigationItemContext> TabItems => context?.TabItems ?? (IReadOnlyList<NavigationItemContext>)Array.Empty<NavigationItemContext>();
    /// <summary>Gets the selected tab root metadata.</summary>
    public NavigationItemContext? CurrentTab => context?.TabItems.FirstOrDefault(item => item.Id == context.SelectedDestinationId);
    /// <summary>Raised after the selected root is activated and its container's OnActiveTabChanged callback completes, including replacement of a selected root.</summary>
    public event EventHandler? CurrentTabChanged;
    private NavigationItemContext? lastSelectedTab;
    private ViewModelBase? lastSelectedModel;
    private void ContainerChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(NavigationContext.SelectedDestinationId)) return;
        OnPropertyChanged(nameof(TabItems));
        var selected = CurrentTab;
        if (ReferenceEquals(selected, lastSelectedTab) && ReferenceEquals(selected?.ViewModel, lastSelectedModel)) return;
        lastSelectedTab = selected; lastSelectedModel = selected?.ViewModel;
        OnPropertyChanged(nameof(CurrentTab));
    }
    private void ContainerSelectionChanged(object? sender, EventArgs args) => CurrentTabChanged?.Invoke(this, EventArgs.Empty);
    private void ApplyLayout(NavigationView view)
    {
        view.BodyTemplate = BodyTemplate;
        view.DetailMargin = DetailMargin;
        view.TabBarContent = TabBarContent;
        view.IsTabBarVisible = IsTabBarVisible;
        view.IsTabBarEnabled = IsTabBarEnabled;
        view.TabBarHeight = TabBarHeight;
        view.LeadingContent = LeadingContent;
        view.LeadingContentWidth = LeadingContentWidth;
        view.IsLeadingContentVisible = IsLeadingContentVisible;
        view.BodyRowOverlayContent = BodyRowOverlayContent;
    }
}
