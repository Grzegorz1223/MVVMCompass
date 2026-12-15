using CommunityToolkit.Maui;

namespace MVVMCompass;

/// <summary>Persistent custom navigation layout shared by plain, tabbed, rail, and flyout configurations.</summary>
internal sealed partial class NavigationView : ContentView
{
    private readonly Grid root = new();
    private readonly Grid chrome = new() { RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
    private readonly Grid flyoutOverlay = new() { IsVisible = false };
    private NavigationView? presentedFlyout;
    private WeakReference<VisualElement>? previousFocus;
    private readonly Grid body = new() { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)],
        RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
    private readonly ContentView sharedTop = new();
    private readonly ContentView sharedBottom = new();
    private readonly Grid drawer = new() { WidthRequest = 300, HorizontalOptions = LayoutOptions.Start,
        RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
    private readonly Grid drawerLayer = new();
    private readonly Button scrim = NavigationButton.Create();
    private readonly NavigationSelector menu = new() { Orientation = StackOrientation.Vertical };
    private readonly ContentView menuHeader = new();
    private readonly ContentView menuFooter = new();
    private readonly ContentView header = new();
    private readonly ContentView footer = new();
    private readonly ContentView overlay = new() { InputTransparent = true };
    private readonly ContentView bodyOverlay = new() { InputTransparent = true };
    private readonly Grid bodyLayers;
    private readonly Grid detail;
    private readonly Brush defaultLoadingBackdrop = new SolidColorBrush(Color.FromArgb("#33FFFFFF"));
    private readonly Grid busy = new() { InputTransparent = true };
    private NavigationContext? context;
    private bool disconnected;

    /// <summary>Creates a reusable layout and its default toolbar and selectors.</summary>
    public NavigationView()
    {
        Toolbar = new NavigationToolbar();
        Presenter = new NavigationContentPresenter();
        TabSelector = new NavigationSelector();
        RailSelector = new NavigationSelector { Orientation = StackOrientation.Vertical };
        chrome.Add(Toolbar, 0, 0); chrome.Add(header, 0, 1);
        bodyLayers = new Grid(); bodyLayers.Add(Presenter); bodyLayers.Add(bodyOverlay);
        detail = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto)] };
        detail.Add(sharedTop, 0, 0); detail.Add(bodyLayers, 0, 1); detail.Add(sharedBottom, 0, 2);
        body.Add(detail, 1, 1); body.Add(TabSelector, 1, 0); body.Add(RailSelector, 0, 1);
        chrome.Add(body, 0, 2); chrome.Add(footer, 0, 3);
        scrim.BackgroundColor = Color.FromArgb("#77000000");
        scrim.Command = new Command(() => context?.SetFlyout(false));
        SemanticProperties.SetDescription(scrim, "Close menu");
        drawer.Add(menuHeader, 0, 0); drawer.Add(menu, 0, 1); drawer.Add(menuFooter, 0, 2);
        drawerLayer.Add(scrim); drawerLayer.Add(drawer);
        root.Add(chrome); root.Add(overlay); root.Add(busy); root.Add(flyoutOverlay);
        Content = root;
        ToolbarDefaults = new NavigationToolbarDefinition();
        Refresh();
    }

    /// <summary>Gets the persistent toolbar instance.</summary>
    public NavigationToolbar Toolbar { get; }
    /// <summary>Gets the body transition presenter.</summary>
    public NavigationContentPresenter Presenter { get; }
    /// <summary>Gets the horizontal tab selector for customization.</summary>
    public NavigationSelector TabSelector { get; }
    /// <summary>Gets the vertical rail selector for customization.</summary>
    public NavigationSelector RailSelector { get; }
    /// <summary>Gets the owning navigation context, or null for an unattached layout.</summary>
    public NavigationContext? Context => context;
    /// <summary>Gets or sets toolbar defaults inherited by screens.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial NavigationToolbarDefinition ToolbarDefaults { get; set; }

    /// <summary>Gets or sets the shared header.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? HeaderContent { get; set; }

    /// <summary>Gets or sets the shared footer.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? FooterContent { get; set; }

    /// <summary>Gets or sets an overlay over the complete layout.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? OverlayContent { get; set; }

    /// <summary>Gets or sets an overlay over the body only.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? BodyOverlayContent { get; set; }

    /// <summary>Gets or sets the loading indicator independently of navigation permission.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial bool IsBusy { get; set; }

    /// <summary>Gets or sets an opt-in swipe that uses the same guard as toolbar and platform Back.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial bool IsBackSwipeEnabled { get; set; }

    /// <summary>Persistent content bound to this container model.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? SharedContent { get; set; }

    /// <summary>Placement of shared content above or below the detail body.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial SharedContentPosition SharedContentPosition { get; set; } = SharedContentPosition.Top;

    /// <summary>The edge occupied by tabs.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial TabBarPosition TabBarPosition { get; set; } = TabBarPosition.Top;

    /// <summary>Natural or equal sizing of visible tabs.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial TabItemSizing TabItemSizing { get; set; } = TabItemSizing.Content;

    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    internal partial Thickness TabBarPadding { get; set; } = new Thickness(4);

    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    internal partial double TabItemSpacing { get; set; } = 4d;

    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    internal partial ScrollBarVisibility TabScrollBarVisibility { get; set; } = ScrollBarVisibility.Never;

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

    /// <summary>Gets or sets interactive content after the visible destinations, with the container's binding context.</summary>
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

    private SwipeGestureRecognizer? swipe;
    private static void Changed(BindableObject bindable, object oldValue, object newValue) => ((NavigationView)bindable).Refresh();
    /// <summary>Preserves the host's binding context for shared toolbar defaults.</summary>
    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (ToolbarDefaults != null) SetInheritedBindingContext(ToolbarDefaults, BindingContext);
    }
    internal void Bind(NavigationContext owner) { disconnected = false; context = owner; Refresh(); }
    internal void Refresh()
    {
        if (Toolbar == null || disconnected) return;
        if (ToolbarDefaults != null) SetInheritedBindingContext(ToolbarDefaults, BindingContext);
        Toolbar.Bind(context, ToolbarDefaults);
        header.Content = HeaderContent; header.IsVisible = HeaderContent != null;
        footer.Content = FooterContent; footer.IsVisible = FooterContent != null;
        overlay.Content = OverlayContent; overlay.IsVisible = OverlayContent != null;
        overlay.InputTransparent = OverlayContent == null;
        bodyOverlay.Content = BodyOverlayContent; bodyOverlay.IsVisible = BodyOverlayContent != null;
        bodyOverlay.InputTransparent = BodyOverlayContent == null;
        RefreshBodyLayout();
        RefreshBusy();
        var position = context?.Definition.Presentation == NavigationPresentation.Rail ? TabBarPosition.Left : TabBarPosition;
        var rail = position is TabBarPosition.Left or TabBarPosition.Right;
        var hasTabs = context?.TabItems.Count > 0 && IsTabBarVisible;
        RefreshTabLayout(position, hasTabs);
        // Empty Auto tracks on both axes defer selector measurement until after the
        // star-sized body. Give unused edges zero size so chrome reserves its space first.
        body.RowDefinitions[0].Height = hasTabs && position == TabBarPosition.Top ? GridLength.Auto : new GridLength(0);
        body.RowDefinitions[2].Height = hasTabs && position == TabBarPosition.Bottom ? GridLength.Auto : new GridLength(0);
        body.ColumnDefinitions[0].Width = hasTabs && position == TabBarPosition.Left ? GridLength.Auto : new GridLength(0);
        body.ColumnDefinitions[2].Width = hasTabs && position == TabBarPosition.Right ? GridLength.Auto : new GridLength(0);
        Toolbar.IsVisible = context?.ParentContext == null && Toolbar.IsVisible;
        Grid.SetRow(TabSelector, position == TabBarPosition.Bottom ? 2 : 0);
        Grid.SetColumn(RailSelector, position == TabBarPosition.Right ? 2 : 0);
        var selected = rail ? RailSelector : TabSelector;
        var unused = rail ? TabSelector : RailSelector;
        unused.CenterContent = null; unused.TrailingContent = null;
        unused.ItemsSource = null; unused.IsVisible = false;
        selected.ItemsSource = TabBarContent == null ? context?.TabItems : null;
        selected.IsVisible = hasTabs && TabBarContent == null;
        selected.IsSelectionEnabled = IsTabBarEnabled;
        selected.HeightRequest = rail ? -1 : TabBarHeight;
        selected.ItemSizing = TabItemSizing;
        selected.Padding = TabBarPadding;
        selected.ItemSpacing = TabItemSpacing;
        selected.ScrollBarVisibility = TabScrollBarVisibility;
        selected.SelectedItemTemplate = SelectedTabItemTemplate;
        selected.UnselectedItemTemplate = UnselectedTabItemTemplate;
        selected.CenterContent = TabBarCenterContent;
        selected.TrailingContent = TabBarTrailingContent;
        selected.Background = TabBarBackground;
        var sharedHost = SharedContentPosition == SharedContentPosition.Top ? sharedTop : sharedBottom;
        var unusedShared = ReferenceEquals(sharedHost, sharedTop) ? sharedBottom : sharedTop;
        unusedShared.Content = null; unusedShared.IsVisible = false;
        sharedHost.Content = SharedContent; sharedHost.IsVisible = SharedContent != null;
        menu.ItemsSource = context?.MenuItems;
        menu.TrailingContent = FlyoutTrailingContent;
        menu.Padding = FlyoutListPadding;
        menu.ItemSpacing = FlyoutItemSpacing;
        menu.ScrollBarVisibility = FlyoutScrollBarVisibility;
        menu.SelectedItemTemplate = SelectedFlyoutItemTemplate; menu.UnselectedItemTemplate = UnselectedFlyoutItemTemplate;
        menuHeader.Content = FlyoutHeaderContent; menuHeader.IsVisible = FlyoutHeaderContent != null;
        menuFooter.Content = FlyoutFooterContent; menuFooter.IsVisible = FlyoutFooterContent != null;
        drawer.Background = FlyoutPanelBackground ?? new SolidColorBrush(Colors.White);
        context?.RootContext.View.RefreshFlyoutOverlay();
        var backSwipeEnabled = IsBackSwipeEnabled || context?.Current is { Children: null }
            && context.RootContext.ActiveChain().Any(owner => owner.Current?.View.IsBackSwipeEnabled == true);
        if (backSwipeEnabled && swipe == null)
        {
            swipe = new SwipeGestureRecognizer { Direction = SwipeDirection.Right };
            swipe.Swiped += BackSwiped;
            Presenter.GestureRecognizers.Add(swipe);
        }
        else if (!backSwipeEnabled && swipe != null)
        { swipe.Swiped -= BackSwiped; Presenter.GestureRecognizers.Remove(swipe); swipe = null; }
    }
    private void BackSwiped(object? sender, SwipedEventArgs args) => context?.RequestPlatformBack();
    internal void RefreshFlyoutOverlay()
    {
        if (context?.ParentContext != null || disconnected) return;
        var next = context is { IsActive: true, IsClosed: false }
            ? context.ActiveChain().LastOrDefault(owner => owner.ParentContext != null && !owner.IsClosed && owner.IsFlyoutOpen)?.View : null;
        if (ReferenceEquals(next, presentedFlyout)) return;
        var wasOpen = presentedFlyout != null;
        if (presentedFlyout != null)
        {
            FindFocused(presentedFlyout.drawerLayer)?.Unfocus();
            presentedFlyout.drawerLayer.IsVisible = false;
        }
        presentedFlyout = next;
        if (next != null)
        {
            if (!wasOpen)
            {
                var focused = FindFocused(root);
                previousFocus = focused == null ? null : new(focused);
                focused?.Unfocus();
            }
            // The menu retains its declaring container's data and local resources,
            // while its single visual parent is the window/modal root overlay.
            next.drawerLayer.BindingContext = next.BindingContext;
            next.drawerLayer.Resources = next.context?.ContainerScreen?.View.Resources ?? next.Resources;
            // Retain the native parent across close/reopen. Reattaching an Android
            // ScrollView with unchanged bounds can leave a pending native layout
            // request that prevents its programmatic scrolling from completing.
            if (!flyoutOverlay.Children.Contains(next.drawerLayer)) flyoutOverlay.Add(next.drawerLayer);
            next.drawerLayer.IsVisible = true;
        }
        flyoutOverlay.IsVisible = next != null;
        chrome.IsEnabled = overlay.IsEnabled = busy.IsEnabled = next == null;
        AutomationProperties.SetExcludedWithChildren(chrome, next != null);
        AutomationProperties.SetExcludedWithChildren(overlay, next != null);
        AutomationProperties.SetExcludedWithChildren(busy, next != null);
        if (next != null)
        {
            Dispatcher.Dispatch(() =>
            {
                if (ReferenceEquals(next, presentedFlyout) && context?.IsActive == true && !next.menu.FocusSelected()) next.scrim.Focus();
            });
        }
        else
        {
            if (context?.IsActive == true && previousFocus?.TryGetTarget(out var focused) == true && focused.IsEnabled && focused.IsVisible && IsInChrome(focused)) focused.Focus();
            previousFocus = null;
        }
    }

    private bool IsInChrome(Element element)
    {
        for (Element? current = element; current != null; current = current.Parent)
            if (ReferenceEquals(current, chrome)) return true;
        return false;
    }

    private static VisualElement? FindFocused(IVisualTreeElement element)
    {
        if (element is VisualElement { IsVisible: false }) return null;
        if (element is VisualElement { IsFocused: true } focused) return focused;
        foreach (var child in element.GetVisualChildren())
            if (FindFocused(child) is { } found) return found;
        return null;
    }
    internal void Unbind()
    {
        context?.RootContext.View.RefreshFlyoutOverlay();
        context?.RootContext.View.flyoutOverlay.Remove(drawerLayer);
        flyoutOverlay.Clear(); presentedFlyout = null; previousFocus = null;
        disconnected = true;
        ClearBusy();
        ClearLayoutContent();
        if (swipe != null) { swipe.Swiped -= BackSwiped; Presenter.GestureRecognizers.Remove(swipe); swipe = null; }
        Toolbar.Disconnect(); TabSelector.Disconnect(); RailSelector.Disconnect(); menu.Disconnect();
        sharedTop.Content = null; sharedBottom.Content = null; menuHeader.Content = null; menuFooter.Content = null;
        Presenter.Install(null); context = null;
        HeaderContent = null; FooterContent = null; OverlayContent = null; BodyOverlayContent = null;
        FlyoutHeaderContent = null; FlyoutFooterContent = null; FlyoutTrailingContent = null;
        header.Content = null; footer.Content = null; overlay.Content = null; bodyOverlay.Content = null;
    }
}
