using MVVMCompass.Core;
using MVVMCompass.Interfaces;

namespace MVVMCompass.Sample;

public sealed class ModalTabsProbeModel : DemoViewModel
{
    public ModalTabsProbeModel(INavigationService navigation, DemoResource resource) : base(navigation, resource) => IsModal = true;
    public override async Task BeforeFirstShown() => await Apply(SetTabs(TabsDemoViewModel.Items(false)));
}
public sealed class ModalTabsProbeView(ModalTabsProbeModel model) : TabbedViewBase<ModalTabsProbeModel>(model);

public sealed class FlyoutTabProbeModel(INavigationService navigation, DemoResource resource) : DemoViewModel(navigation, resource)
{
    public override async Task BeforeFirstShown() => await Apply(SetTabs((NavigationItem[])[
        new(typeof(FlyoutDemoViewModel), "Workspace", "workspace"), new(typeof(DocumentViewModel), "Other", "other")]));
}
public sealed class FlyoutTabProbeView(FlyoutTabProbeModel model) : TabbedViewBase<FlyoutTabProbeModel>(model);

internal sealed partial class UnifiedNativeCoverage
{
    internal async Task TabRegressionsAsync(PopupLifecycleProbe probe, MauiNavigationHostFactory factory)
    {
        await SharedTabStackAsync(factory);
        await TabStripSettingsAsync(factory);
        foreach (var stage in new[] { "before", "appearing" })
        {
            Success(await factory.SetRoot<TabsDemoViewModel>(host.Window), "tabs: deferred initialization root");
            var root = Root;
            var parent = (TabsDemoViewModel)root.Current!.ViewModel;
            Success(await parent.ReplaceItems((NavigationItem[])[new(typeof(DocumentViewModel), "Inbox", "inbox"),
                new(typeof(DeferredDestinationModel), "Warning", "warning", new() { ["stage"] = stage })]), "tabs: deferred initialization membership");
            var count = probe.Opened.Count;
            Success(await parent.Navigation.Select("warning"), "tabs: activate warning tab from " + stage);
            var owner = (DeferredDestinationModel)root.Deepest.Current!.ViewModel;
            await Until(() => probe.Opened.Count > count);
            var popup = probe.Opened[^1]; await Ready(popup.CountLabel);
            Check(!root.View.IsBusyPresented && owner.Warning is { IsAccepted: true }, "tabs: initialized tab presents popup without a loader");
            Success(await popup.ViewModel.Navigation.ClosePopup("ready"), "tabs: close initialization warning");
            Check((await owner.Warning!.Completion).PopupResult!.Result == "ready", "tabs: initialization warning completes");
        }
        foreach (var nesting in new[] { "plain", "flyout", "modal" }) await TabBranchStateAsync(nesting, probe, factory);
        await FlyoutInsideTabAsync(factory);
        Success(await factory.SetRoot<WelcomeViewModel>(host.Window), "tabs: release qualification root");
        probe.Opened.Clear(); probe.Created.Clear();
    }

    private async Task SharedTabStackAsync(MauiNavigationHostFactory factory)
    {
        Success(await factory.SetRoot<SharedTabsDemoViewModel>(host.Window), "shared tabs: root");
        var root = Root; var container = root.Current!; var view = (SharedTabsDemoView)container.View;
        var tabs = container.Children!; var first = (DocumentViewModel)tabs.Current!.ViewModel;
        var shared = view.SharedContent; var toolbar = view.ToolbarCenterContent;
        await Ready(tabs.View.TabSelector);
        Check(view.TabItems.Count == 4 && view.TabItems.All(item => item.ViewModel != null), "shared tabs: eager roots include hidden and disabled destinations");
        Success(await first.Navigation.NavigateTo<DemoDetailViewModel>(), "shared tabs: detail covers container");
        var detail = (DemoDetailViewModel)root.Current!.ViewModel;
        await Ready(root.Current.View);
        Check(root.Current.Children == null && ReferenceEquals(root.View.Presenter.CurrentContent, root.Current.View), "shared tabs: only detail is presented above tabs");
        Check(!tabs.IsActive && first.Dismissals == 0 && first.Resource.Disposals == 0, "shared tabs: covering retains tab lifetime");
        var popupContent = new Label { Text = "Window-owned notification while the tabs are covered" };
        var popup = new CommunityToolkit.Maui.Views.Popup<string> { Content = popupContent };
        var opened = false; popup.Opened += (_, _) => opened = true;
        var showing = factory.ShowPopupAsync(host.Window, popup);
        await Until(() => opened || showing.IsCompleted);
        if (showing.IsFaulted) await showing;
        await Ready(popupContent);
        Check(view.ModalDepth == 1, "window popup: covered container observes presentation");
        var busy = false;
        try { await factory.ShowPopupAsync(host.Window, new CommunityToolkit.Maui.Views.Popup()); }
        catch (ModalPresentationBusyException) { busy = true; }
        Check(busy, "window popup: overlap has a distinguishable rejection");
        await popup.CloseAsync("done");
        Check((await showing).Result == "done" && view.ModalDepth == 0,
            "window popup: result and covered-container dismissal balance");
        Success(await detail.Navigation.NavigateBack(), "shared tabs: return");
        await Ready(tabs.View.TabSelector);
        Check(ReferenceEquals(container, root.Current) && ReferenceEquals(first, tabs.Current!.ViewModel), "shared tabs: Back restores original root");
        Check(ReferenceEquals(shared, view.SharedContent) && ReferenceEquals(toolbar, view.ToolbarCenterContent), "shared tabs: shared controls retain instances");
        Success(await first.Navigation.Select("archive"), "shared tabs: select retained eager root");
        Check(first.Dismissals == 1 && !first.IsDismissed && first.Resource.Disposals == 0, "shared tabs: selection callback retains ownership");
        var rail = new Label { Text = "Rail", BackgroundColor = Colors.LightGray };
        view.SharedContent = new Label { Text = "Full-width shared panel", HeightRequest = 40 };
        view.LeadingContent = rail; view.LeadingContentWidth = new GridLength(48); view.IsTabBarVisible = false;
        await Ready(rail); await Task.Delay(60);
        Check(Math.Abs(rail.Width - 48) <= 2 && !tabs.View.TabSelector.IsVisible, "shared tabs: dock reserves a 48 DIP rail without a tab row");
        var picker = new Label { Text = "Body picker", BackgroundColor = Colors.White };
        view.BodyRowOverlayContent = picker; view.IsLeadingContentVisible = false;
        await Ready(picker); await Task.Delay(60);
        Check(picker.Width >= view.Width - 2, "shared tabs: body overlay spans rail and detail");
        view.BodyRowOverlayContent = null; view.LeadingContent = null; view.IsTabBarVisible = true;
        var customRow = new Grid { BackgroundColor = Colors.LightGray }; customRow.Add(new Label { Text = "Application tab row" });
        view.TabBarContent = customRow; view.TabBarHeight = 32;
        await Ready(customRow); await Task.Delay(60);
        Check(Math.Abs(customRow.Height - 32) <= 2 && !tabs.View.TabSelector.IsVisible, "shared tabs: custom 32 DIP row replaces built-in selector");
        view.TabBarContent = null; view.TabBarHeight = -1;
        var retained = tabs.Current;
        var sharedPanel = view.SharedContent!;
        var headerHost = (View)view.HeaderContent!.Parent!;
        view.BodyTemplate = new ControlTemplate(() => new Border
        {
            StrokeThickness = 0, Margin = new Thickness(8, 0, 8, 8),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new ContentPresenter()
        });
        view.DetailMargin = new Thickness(0, 0, 8, 8);
        await Ready(sharedPanel); await Task.Delay(60);
        Check(Math.Abs(sharedPanel.Width - (headerHost.Width - 16)) <= 2,
            "shared tabs: body frame insets shared content while header remains outside");
        Check(tabs.View.Presenter.Margin == new Thickness(0, 0, 8, 8), "shared tabs: detail inset leaves shared content in place");
        await CaptureUiAsync("shared-tabs-body-frame");
        view.BodyTemplate = null; view.DetailMargin = Thickness.Zero;
        await Ready(sharedPanel); await Task.Delay(60);
        Check(Math.Abs(sharedPanel.Width - headerHost.Width) <= 2 && ReferenceEquals(retained, tabs.Current),
            "shared tabs: removing frame restores full width and retains the selected root");
        Check(!root.View.IsBusyPresented, "shared tabs: no automatic navigation loader");
        await CaptureUiAsync("shared-tabs-desktop-slots");
    }

    private static async Task<(Rect First, Rect Second)> WaitForTabGapAsync(
        Button[] buttons, bool horizontal, double expected, string name)
    {
        // The selector can already have a size while the native children still use the previous spacing.
        Rect first = default, second = default;
        var gap = double.NaN;
        try
        {
            await Until(() =>
            {
                if (buttons.Any(button => button.Handler?.PlatformView == null)) return false;
                first = NativeCoveragePlatform.Bounds(buttons[0]);
                second = NativeCoveragePlatform.Bounds(buttons[1]);
                gap = horizontal ? Math.Max(first.Left, second.Left) - Math.Min(first.Right, second.Right)
                    : Math.Max(first.Top, second.Top) - Math.Min(first.Bottom, second.Bottom);
                return first.Width > 0 && first.Height > 0 && second.Width > 0 && second.Height > 0
                    && Math.Abs(gap - expected) <= 2;
            });
        }
        catch (TimeoutException error)
        {
            throw new TimeoutException($"{name}: expected {expected} DIP gap, got {gap} ({first}, {second})", error);
        }
        return (first, second);
    }

    private async Task TabStripSettingsAsync(MauiNavigationHostFactory factory)
    {
        Success(await factory.SetRoot<TabsDemoViewModel>(host.Window), "tabs: strip settings root");
        var root = Root; var owner = (TabsDemoView)root.Current!.View; var child = root.Current.Children!;
        var sizingControl = Descendants(owner.SharedContent!).OfType<CommunityToolkit.Maui.Views.SegmentedControl>().Single();
        await Ready(sizingControl);
        var initial = child.Current;
        sizingControl.SelectedIndex = (int)TabItemSizing.Equal;
        await Until(() => owner.TabItemSizing == TabItemSizing.Equal);
        Check(owner.ViewModel.ItemSizing == TabItemSizing.Equal, "tabs: sizing segment updates the bound tab strip");
        owner.ViewModel.SharedPosition = SharedContentPosition.Bottom;
        await Ready(sizingControl);
        Check(sizingControl.SelectedIndex == (int)TabItemSizing.Equal && owner.TabItemSizing == TabItemSizing.Equal,
            "tabs: moving shared controls preserves the selected segment");
        owner.ViewModel.ItemSizing = TabItemSizing.Content;
        await Until(() => sizingControl.SelectedIndex == (int)TabItemSizing.Content);
        Check(ReferenceEquals(initial, child.Current), "tabs: updating the sizing segment retains the selected destination");
        owner.SharedContent = null; owner.TabBarCenterContent = null; owner.TabBarTrailingContent = null;
        owner.HorizontalOptions = LayoutOptions.Center;
        Success(await owner.ViewModel.ReplaceItems((NavigationItem[])[
            new(typeof(DocumentViewModel), "Inbox", "inbox"), new(typeof(DocumentViewModel), "Archive", "archive"),
            new(typeof(DocumentViewModel), "Hidden", "hidden") { IsVisible = false }]), "tabs: compact strip membership");
        root.View.Resources.Add(new Style(typeof(Button)) { Setters =
        {
            new() { Property = VisualElement.HeightRequestProperty, Value = 88d },
            new() { Property = VisualElement.MinimumWidthRequestProperty, Value = 160d },
            new() { Property = Button.CornerRadiusProperty, Value = 20 },
            new() { Property = VisualElement.BackgroundColorProperty, Value = Colors.Purple }
        } });
        foreach (var position in Enum.GetValues<TabBarPosition>())
        foreach (var sizing in Enum.GetValues<TabItemSizing>())
        foreach (var direction in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
        foreach (var font in new[] { 14d, 18.2d })
        {
            var name = $"tabs: {position}/{sizing}/{direction}/{font}";
            owner.WidthRequest = font == 14 ? 320 : 360;
            owner.FlowDirection = direction; owner.TabBarPosition = position; owner.TabItemSizing = sizing;
            owner.TabBarPadding = new Thickness(7, 3, 11, 5); owner.TabItemSpacing = 9;
            owner.TabScrollBarVisibility = ScrollBarVisibility.Always;
            var template = new DataTemplate(() =>
            {
                var label = new Label { FontSize = font, Padding = 6, VerticalTextAlignment = TextAlignment.Center };
                label.SetBinding(Label.TextProperty, Binding.Create(static (NavigationItemContext model) => model.Title)); return label;
            });
            owner.SelectedTabItemTemplate = owner.UnselectedTabItemTemplate = template;
            var horizontal = position is TabBarPosition.Top or TabBarPosition.Bottom;
            var selector = horizontal ? child.View.TabSelector : child.View.RailSelector;
            await Ready(selector);
            var buttons = Descendants(selector).OfType<Button>().Where(button => button.AutomationId?.StartsWith("destination-") == true).ToArray();
            Check(buttons.Length == 2, name + ": hidden tab has no native target");
            var (first, second) = await WaitForTabGapAsync(buttons, horizontal, 9, name);
            var bounds = NativeCoveragePlatform.Bounds(selector);
            Check(first.Width >= 43 && first.Height >= 43 && second.Width >= 43 && second.Height >= 43,
                name + ": native targets retain minimum size");
            Check(buttons.All(button => button.HeightRequest != 88 && button.MinimumWidthRequest == 44 && button.CornerRadius == 0),
                name + ": app primary-button style does not alter navigation inputs");
            Check(first.Left >= bounds.Left + 2 && first.Right <= bounds.Right - 2 && first.Top >= bounds.Top + 2 && first.Bottom <= bounds.Bottom - 2,
                name + ": asymmetric padding reserves native insets");
            var archive = buttons.Single(button => button.AutomationId == "destination-archive");
            Check(NativeCoveragePlatform.Label(archive)?.Contains("Archive") == true, name + ": native accessibility label");
            var handler = archive.Handler; var content = selector.Content; var retained = child.Current;
            owner.TabBarPadding = 0; owner.TabItemSpacing = 0;
            await WaitForTabGapAsync(buttons, horizontal, 0, name);
            Check(ReferenceEquals(handler, archive.Handler) && ReferenceEquals(content, selector.Content) && ReferenceEquals(retained, child.Current),
                name + ": zero settings preserve native handlers, scroller and model");
            NativeCoveragePlatform.TapAt(archive);
            await Until(() => child.SelectedDestinationId == "archive" && !root.IsNavigating);
            Check(!root.View.IsBusyPresented, name + ": tab input requests no loader");
            Success(await owner.ViewModel.Navigation.Select("inbox"), name + ": restore retained tab");
        }
        // Scroll through long natural-size lists on both axes with the public policy.
        owner.FlowDirection = FlowDirection.LeftToRight;
        owner.TabItemSizing = TabItemSizing.Content; owner.TabBarPadding = 4; owner.TabItemSpacing = 6;
        foreach (var position in Enum.GetValues<TabBarPosition>())
        {
            owner.TabBarPosition = position;
            Success(await owner.ViewModel.ReplaceItems(Enumerable.Range(0, 24).Select(index =>
                new NavigationItem(typeof(DocumentViewModel), "Folder " + index, "folder-" + index))), "tabs: add overflow destinations");
            var horizontal = position is TabBarPosition.Top or TabBarPosition.Bottom;
            var selector = horizontal ? child.View.TabSelector : child.View.RailSelector;
            await Ready(selector); await Task.Delay(60);
            var scroll = (ScrollView)selector.Content;
            Check((horizontal ? scroll.HorizontalScrollBarVisibility : scroll.VerticalScrollBarVisibility) == ScrollBarVisibility.Always,
                position + ": public scrollbar policy reaches the active native scroller");
            var last = Descendants(selector).OfType<Button>().Single(button => button.AutomationId == "destination-folder-23");
            await scroll.ScrollToAsync(horizontal ? scroll.Content.Width : 0, horizontal ? 0 : scroll.Content.Height, false);
            await Task.Delay(70);
            var target = NativeCoveragePlatform.Bounds(last); var viewport = NativeCoveragePlatform.Bounds(selector);
            Check(horizontal ? target.Right <= viewport.Right + 2 && target.Left >= viewport.Left - 2
                : target.Bottom <= viewport.Bottom + 2 && target.Top >= viewport.Top - 2,
                position + ": last overflow destination is reachable");
            await CaptureUiAsync("tabs-" + position.ToString().ToLowerInvariant());
        }
    }

    private async Task TabBranchStateAsync(string nesting, PopupLifecycleProbe probe, MauiNavigationHostFactory factory)
    {
        if (nesting == "flyout") Success(await factory.SetRoot<FlyoutDemoViewModel>(host.Window), "tabs: nested root");
        else Success(await factory.SetRoot<TabsDemoViewModel>(host.Window), "tabs: standalone root");
        if (nesting == "modal") Success(await Current.Navigation.NavigateTo<ModalTabsProbeModel>(), "tabs: modal root");
        var root = Root;
        var parentContext = root.ActiveChain().Single(context => context.Current?.View is TabbedViewBase<TabsDemoViewModel> or ModalTabsProbeView);
        var parent = (DemoViewModel)parentContext.Current!.ViewModel; var owner = parentContext.Current.View;
        var child = parentContext.Current.Children!; var first = child.Current!; var firstModel = (DemoViewModel)first.ViewModel;
        var toolbar = root.View.Toolbar;
        first.View.Toolbar = new() { Title = "Inbox", Background = new SolidColorBrush(Colors.Red), Padding = new Thickness(9, 4),
            RightItems = [new() { Icon = "oversize_refresh.png", AccessibilityLabel = "Refresh", Command = new Command(() => { }) }] };
        owner.LoadingPresentationTemplate = new DataTemplate(() => new Label { Text = "App loading", VerticalOptions = LayoutOptions.Center });
        first.View.LoadingBackdrop = new SolidColorBrush(Colors.Pink);
        await Ready(toolbar); await Task.Delay(50);
        var oldAction = Descendants(toolbar).OfType<Button>().Single(button => button.BindingContext is ToolbarButton).Command!;
        first.View.IsBusy = true; await Ready(root.View.BusyContent!);
        Check(root.View.IsBusyPresented && ReferenceEquals(root.View.BusyBackdrop, first.View.LoadingBackdrop), nesting + ": app loader and backdrop");
        Success(await parent.Navigation.Select("archive"), nesting + ": select second tab");
        var second = child.Current!; var secondModel = (DemoViewModel)second.ViewModel;
        second.View.Toolbar = new() { Title = "Archive with a longer heading", Background = new SolidColorBrush(Colors.Blue),
            Padding = new Thickness(20, 4, 10, 4), LeadingSlotWidth = 30, CenterPlacement = ToolbarCenterPlacement.Middle,
            RightItems = [new() { Icon = "oversize_refresh.png", AccessibilityLabel = "Reload" }, new() { Icon = "oversize_phone.png", AccessibilityLabel = "Status" }] };
        await Task.Delay(60);
        Check(!root.View.IsBusyPresented && ReferenceEquals(toolbar.EffectiveBackground, second.View.Toolbar.Background) && !oldAction.CanExecute(null),
            nesting + ": new tab owns toolbar and source loading stays hidden");
        first.View.Toolbar.Background = new SolidColorBrush(Colors.Green);
        Check(ReferenceEquals(toolbar.EffectiveBackground, second.View.Toolbar.Background), nesting + ": inactive tab appearance is ignored");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        PopupRequest<string?>? warning = null;
        secondModel.Guard = async () =>
        {
            warning = secondModel.Navigation.RequestPopup<DeferredNoticeModel, string?>(new() { ["caption"] = "tab-" + nesting });
            entered.TrySetResult(); return await release.Task;
        };
        var target = Descendants(child.View.TabSelector).OfType<Button>().Single(button => button.AutomationId == "destination-inbox");
        await Ready(target); NativeCoveragePlatform.TapAt(target);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(12));
        Check(!probe.Opened.Any(view => view.ViewModel.Caption == "tab-" + nesting) && !root.View.IsBusyPresented,
            nesting + ": native tab press waits for guard without popup or loader");
        release.TrySetResult(false);
        await Until(() => probe.Opened.Any(view => view.ViewModel.Caption == "tab-" + nesting));
        var popup = probe.Opened.Last(view => view.ViewModel.Caption == "tab-" + nesting); await Ready(popup.CountLabel);
        Check(ReferenceEquals(second, child.Current) && ReferenceEquals(toolbar.EffectiveBackground, second.View.Toolbar.Background),
            nesting + ": rejected tab preserves selection and toolbar");
        Success(await popup.ViewModel.Navigation.ClosePopup("explained"), nesting + ": close tab warning");
        Check((await warning!.Completion).PopupResult!.Result == "explained", nesting + ": warning result");
        secondModel.Guard = () =>
        {
            warning = secondModel.Navigation.RequestPopup<DeferredNoticeModel, string?>(new() { ["caption"] = "stale-tab-" + nesting });
            return Task.FromResult(true);
        };
        Success(await parent.Navigation.Select("inbox"), nesting + ": accept switch");
        Check(root.View.IsBusyPresented && ReferenceEquals(root.View.BusyBackdrop, first.View.LoadingBackdrop), nesting + ": retained tab loader restores");
        Success(await parent.Navigation.Select("archive"), nesting + ": rapid retained return");
        Check((await warning!.Completion).Status == PopupRequestStatus.InvalidOrigin && !probe.Opened.Any(view => view.ViewModel.Caption == "stale-tab-" + nesting),
            nesting + ": departed activation never presents a stale warning");
        secondModel.Guard = null; first.View.IsBusy = false;
        var pending = secondModel.Navigation.RequestPopup<DeferredNoticeModel, string?>(new() { ["caption"] = "replace-tab-" + nesting });
        Success(await factory.SetRoot<WelcomeViewModel>(host.Window, options: new() { Mode = RootTransitionMode.Enforced }), nesting + ": force root replacement");
        var ending = await pending.Completion;
        Check(ending.Status == PopupRequestStatus.RootReplaced || ending is { Status: PopupRequestStatus.Completed, PopupResult.Reason: DismissalReason.RootReplaced },
            nesting + ": forced root settles queued or presented warning");
        Check(firstModel.Resource.Disposals == 1 && secondModel.Resource.Disposals == 1 && probe.Subscribers == 0,
            nesting + ": root replacement releases retained tabs and popup subscriptions");
    }

    private async Task FlyoutInsideTabAsync(MauiNavigationHostFactory factory)
    {
        Success(await factory.SetRoot<FlyoutTabProbeModel>(host.Window), "tabs: flyout inside retained tab");
        var root = Root; var tabs = root.Current!.Children!;
        var flyout = root.ActiveChain().Single(context => context.HasFlyout);
        var target = Descendants(tabs.View.TabSelector).OfType<Button>().Single(button => button.AutomationId == "destination-other");
        await Ready(target); target.Focus(); await Task.Delay(40);
        var heldFocus = target.IsFocused;
        flyout.SetFlyout(true); await Task.Delay(60);
        Check(!target.IsFocused && !NativeCoveragePlatform.Enabled(target), "tabs: nested drawer removes tab focus and blocks native tab input");
        Check(AutomationProperties.GetExcludedWithChildren(((Grid)root.View.Content).Children.OfType<Grid>().First()) == true,
            "tabs: nested drawer excludes underlying chrome from accessibility");
        Check(root.LeadingAction == NavigationLeadingAction.Menu, "tabs: one root toolbar owns nested menu action");
        Success(await Current.Navigation.CloseFlyout(), "tabs: close nearest nested flyout");
        await Task.Delay(60);
        Check(NativeCoveragePlatform.Enabled(target), "tabs: closing drawer restores tab input");
        Check(!heldFocus || target.IsFocused, "tabs: closing drawer restores previously held tab focus");
        NativeCoveragePlatform.TapAt(target);
        await Until(() => tabs.SelectedDestinationId == "other" && !root.IsNavigating);
        Check(root.LeadingAction == NavigationLeadingAction.None, "tabs: switching away from flyout removes menu leading action");
    }
}
