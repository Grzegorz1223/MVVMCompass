using CommunityToolkit.Maui;

namespace MVVMCompass;

internal interface IContainerView
{
    NavigationPresentation Kind { get; }
    void Attach(NavigationContext context);
}

/// <summary>Shared visual configuration for ViewModel-owned tabs and flyouts. Destinations are declared by the model.</summary>
public abstract partial class ContainerViewBase : ViewBase, IContainerView
{
    private NavigationContext? context;
    /// <summary>Creates a container bound to its owner model.</summary>
    protected ContainerViewBase(ViewModelBase model) : base(model) { }
    internal abstract NavigationPresentation Presentation { get; }
    NavigationPresentation IContainerView.Kind => Presentation;
    void IContainerView.Attach(NavigationContext owner)
    {
        context = owner;
        owner.PropertyChanged += ContainerChanged;
        owner.SelectionChanged += ContainerSelectionChanged;
        ViewModel.RegisterSubscriptionCleanup(() => { owner.PropertyChanged -= ContainerChanged; owner.SelectionChanged -= ContainerSelectionChanged; CurrentTabChanged = null; context = null; lastSelectedTab = null; lastSelectedModel = null; });
        owner.View.BindingContext = ViewModel;
        Content = owner.View;
        ApplyVisuals();
    }

    /// <summary>Persistent content bound to this container model.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? SharedContent { get; set; }

    /// <summary>Placement of shared content above or below the detail body.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(ValidSharedPosition))]
    public partial SharedContentPosition SharedContentPosition { get; set; } = SharedContentPosition.Top;

    /// <summary>Persistent content above the body and selector.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? HeaderContent { get; set; }

    /// <summary>Persistent content below the body and selector.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? FooterContent { get; set; }

    /// <summary>Content covering the entire container.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? OverlayContent { get; set; }

    /// <summary>Content covering the detail body.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? BodyOverlayContent { get; set; }

    /// <summary>The edge occupied by tabs.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(ValidTabBarPosition))]
    public partial TabBarPosition TabBarPosition { get; set; } = TabBarPosition.Top;

    /// <summary>Natural or equal sizing of visible tabs.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(ValidTabItemSizing))]
    public partial TabItemSizing TabItemSizing { get; set; } = TabItemSizing.Content;

    /// <summary>Gets or sets tab-strip insets on every edge. The default is 4; zero removes the insets.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.Insets))]
    public partial Thickness TabBarPadding { get; set; } = new Thickness(4);

    /// <summary>Gets or sets the gap between tabs and additional strip content, in device-independent units. The default is 4.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.Spacing))]
    public partial double TabItemSpacing { get; set; } = 4d;

    /// <summary>Gets or sets scrollbar visibility along the strip's axis for natural-size tabs. The default is Never. Equal-size tabs do not scroll.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.ScrollBar))]
    public partial ScrollBarVisibility TabScrollBarVisibility { get; set; } = ScrollBarVisibility.Never;

    /// <summary>The background of the entire tab strip, including unused space.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial Brush? TabBarBackground { get; set; }

    /// <summary>Content reserved in the tab strip between two groups of items.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? TabBarCenterContent { get; set; }

    /// <summary>Content reserved at the end of the tab strip.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? TabBarTrailingContent { get; set; }

    /// <summary>The appearance of a selected tab; selection input is handled by the library.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial DataTemplate? SelectedTabItemTemplate { get; set; }

    /// <summary>The appearance of an unselected tab.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial DataTemplate? UnselectedTabItemTemplate { get; set; }

    /// <summary>The background of the entire flyout panel.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial Brush? FlyoutPanelBackground { get; set; }

    /// <summary>Content at the top of the flyout panel.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? FlyoutHeaderContent { get; set; }

    /// <summary>Content at the bottom of the flyout panel.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? FlyoutFooterContent { get; set; }

    /// <summary>Gets or sets ordinary interactive content after the visible destinations. It inherits this container's model and scrolls with the list.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? FlyoutTrailingContent { get; set; }

    /// <summary>Gets or sets destination-list padding. Header and footer padding are independent. The default is 4.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.Insets))]
    public partial Thickness FlyoutListPadding { get; set; } = new Thickness(4);

    /// <summary>Gets or sets the gap between flyout destinations in device-independent units. The default is 4.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.Spacing))]
    public partial double FlyoutItemSpacing { get; set; } = 4d;

    /// <summary>Gets or sets the native vertical scrollbar policy. The default follows the platform.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed), ValidateValueMethodName = nameof(LayoutValidation.ScrollBar))]
    public partial ScrollBarVisibility FlyoutScrollBarVisibility { get; set; } = ScrollBarVisibility.Default;

    /// <summary>The appearance of a selected flyout item.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial DataTemplate? SelectedFlyoutItemTemplate { get; set; }

    /// <summary>The appearance of an unselected flyout item.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial DataTemplate? UnselectedFlyoutItemTemplate { get; set; }

    private static bool ValidTabItemSizing(BindableObject _, object value) => Enum.IsDefined((TabItemSizing)value);
    private static bool ValidTabBarPosition(BindableObject _, object value) => Enum.IsDefined((TabBarPosition)value);
    private static bool ValidSharedPosition(BindableObject _, object value) => Enum.IsDefined((SharedContentPosition)value);

    private static void Changed(BindableObject bindable, object oldValue, object newValue) => ((ContainerViewBase)bindable).ApplyVisuals();
    private void ApplyVisuals()
    {
        if (context == null) return;
        var view = context.View;
        ApplyLayout(view);
        view.SharedContent = SharedContent;
        view.SharedContentPosition = SharedContentPosition;
        view.HeaderContent = HeaderContent;
        view.FooterContent = FooterContent;
        view.OverlayContent = OverlayContent;
        view.BodyOverlayContent = BodyOverlayContent;
        view.TabBarPosition = TabBarPosition;
        view.TabItemSizing = TabItemSizing;
        view.TabBarPadding = TabBarPadding;
        view.TabItemSpacing = TabItemSpacing;
        view.TabScrollBarVisibility = TabScrollBarVisibility;
        view.TabBarBackground = TabBarBackground;
        view.TabBarCenterContent = TabBarCenterContent;
        view.TabBarTrailingContent = TabBarTrailingContent;
        view.SelectedTabItemTemplate = SelectedTabItemTemplate;
        view.UnselectedTabItemTemplate = UnselectedTabItemTemplate;
        view.FlyoutPanelBackground = FlyoutPanelBackground;
        view.FlyoutHeaderContent = FlyoutHeaderContent;
        view.FlyoutFooterContent = FlyoutFooterContent;
        view.FlyoutTrailingContent = FlyoutTrailingContent;
        view.FlyoutListPadding = FlyoutListPadding;
        view.FlyoutItemSpacing = FlyoutItemSpacing;
        view.FlyoutScrollBarVisibility = FlyoutScrollBarVisibility;
        view.SelectedFlyoutItemTemplate = SelectedFlyoutItemTemplate;
        view.UnselectedFlyoutItemTemplate = UnselectedFlyoutItemTemplate;
        view.Refresh();
    }
}

/// <summary>Custom tabs with XAML visuals and membership supplied by SetTabs in the model.</summary>
public class TabbedViewBase<TViewModel> : ContainerViewBase where TViewModel : ViewModelBase
{
    /// <summary>Creates tabs bound to the supplied model.</summary>
    public TabbedViewBase(TViewModel model) : base(model) { }
    /// <summary>Gets the container model.</summary>
    public new TViewModel ViewModel => (TViewModel)base.ViewModel;
    internal override NavigationPresentation Presentation => NavigationPresentation.Tabs;
}

/// <summary>A custom flyout with XAML visuals and membership supplied by SetFlyoutItems in the model.</summary>
public class FlyoutViewBase<TViewModel> : ContainerViewBase where TViewModel : ViewModelBase
{
    /// <summary>Creates a flyout bound to the supplied model.</summary>
    public FlyoutViewBase(TViewModel model) : base(model) { }
    /// <summary>Gets the container model.</summary>
    public new TViewModel ViewModel => (TViewModel)base.ViewModel;
    internal override NavigationPresentation Presentation => NavigationPresentation.Flyout;
}
