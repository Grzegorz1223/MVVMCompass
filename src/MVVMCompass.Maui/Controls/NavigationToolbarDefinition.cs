using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows.Input;
using CommunityToolkit.Maui;

namespace MVVMCompass;

/// <summary>Controls how toolbar center content uses the space between or behind the edge controls.</summary>
public enum ToolbarCenterPlacement
{
    /// <summary>Reserves symmetric sides when possible and gives the title more room on compact widths.</summary>
    Balanced,
    /// <summary>Centers content in the remaining slot between independently measured edge areas.</summary>
    Middle,
    /// <summary>Spans the complete toolbar width, including padding, without intercepting edge-control input.</summary>
    FullWidth
}

/// <summary>Bindable toolbar content. Unset areas inherit the navigation view's defaults.</summary>
public sealed partial class NavigationToolbarDefinition : BindableObject
{
    /// <summary>Gets or sets the default title when no center content is configured.</summary>
    [BindableProperty]
    public partial string? Title { get; set; }

    /// <summary>Gets or sets an arbitrary center view.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial View? CenterContent { get; set; }

    /// <summary>Gets or sets a center template bound to this definition's model.</summary>
    [BindableProperty]
    public partial DataTemplate? CenterContentTemplate { get; set; }

    /// <summary>Gets or sets buttons; null inherits defaults and an empty collection removes default buttons.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial ObservableCollection<ToolbarButton>? RightItems { get; set; }

    /// <summary>Gets or sets a button template whose context is ToolbarButton.</summary>
    [BindableProperty]
    public partial DataTemplate? RightItemTemplate { get; set; }

    /// <summary>Gets or sets visibility; null inherits the host default.</summary>
    [BindableProperty]
    public partial bool? IsVisible { get; set; }

    /// <summary>Gets or sets the full toolbar background, including padding. Null inherits; a transparent brush explicitly overrides.</summary>
    [BindableProperty(PropertyChangedMethodName = nameof(Changed))]
    public partial Brush? Background { get; set; }

    /// <summary>Gets or sets the default title and button text color. Null inherits. Icons and custom content keep their own colors.</summary>
    [BindableProperty]
    public partial Color? ForegroundColor { get; set; }

    /// <summary>Gets or sets content insets. Null inherits; the default is 8 horizontal and 4 vertical DIP.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidInsets))]
    public partial Thickness? Padding { get; set; }

    /// <summary>Gets or sets the preferred height in DIP. Null inherits. An explicit height replaces the automatic 56-DIP minimum unless a minimum is explicitly configured.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? HeightRequest { get; set; }

    /// <summary>Gets or sets the minimum height in DIP. Null inherits; zero removes the minimum.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? MinimumHeightRequest { get; set; }

    /// <summary>Gets or sets a fixed leading-column width in DIP, overriding automatic measurement and its 44-DIP floor. Null inherits automatic sizing.</summary>
    /// <remarks>The column remains reserved when the navigation control is hidden. Custom templates must fit the chosen width.</remarks>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? LeadingSlotWidth { get; set; }

    /// <summary>Gets or sets column spacing in DIP. Null inherits; the library default is 4.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? ColumnSpacing { get; set; }

    /// <summary>Gets or sets spacing between visible actions in DIP. Null inherits; the library default is 4.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? ActionSpacing { get; set; }

    /// <summary>Gets or sets an extra logical gap between the title and action area, including an empty area. Null inherits; the library default is zero.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidLength))]
    public partial double? ActionAreaSpacing { get; set; }

    /// <summary>Gets or sets how center content is placed. Null inherits the closest configured mode.</summary>
    [BindableProperty(ValidateValueMethodName = nameof(ValidPlacement))]
    public partial ToolbarCenterPlacement? CenterPlacement { get; set; }

    private static bool ValidPlacement(BindableObject _, object value) =>
        value == null || value is ToolbarCenterPlacement placement && Enum.IsDefined(placement);

    private static bool ValidLength(BindableObject bindable, object value) =>
        value == null || LayoutValidation.Spacing(bindable, value);

    private static bool ValidInsets(BindableObject bindable, object value) =>
        value == null || LayoutValidation.Insets(bindable, value);

    private static void Changed(BindableObject bindable, object oldValue, object newValue)
    {
        var definition = (NavigationToolbarDefinition)bindable;
        if (oldValue is INotifyCollectionChanged oldItems) oldItems.CollectionChanged -= definition.ItemsChanged;
        if (newValue is INotifyCollectionChanged newItems) newItems.CollectionChanged += definition.ItemsChanged;
        definition.InheritContexts();
    }
    private void ItemsChanged(object? sender, NotifyCollectionChangedEventArgs args) => InheritContexts();
    /// <summary>Passes the configuration owner's binding context to its content and actions.</summary>
    protected override void OnBindingContextChanged() { base.OnBindingContextChanged(); InheritContexts(); }
    private void InheritContexts()
    {
        if (Background != null) SetInheritedBindingContext(Background, BindingContext);
        if (CenterContent != null) SetInheritedBindingContext(CenterContent, BindingContext);
        foreach (var item in RightItems ?? []) SetInheritedBindingContext(item, BindingContext);
    }
}

/// <summary>A bindable toolbar action. Templates bind to this definition and its guarded Command.</summary>
public sealed partial class ToolbarButton : BindableObject
{
    /// <summary>Gets or sets text.</summary>
    [BindableProperty]
    public partial string Text { get; set; } = "";

    /// <summary>Gets or sets an image source.</summary>
    [BindableProperty]
    public partial ImageSource? Icon { get; set; }

    /// <summary>Gets or sets the action.</summary>
    [BindableProperty]
    public partial ICommand? Command { get; set; }

    /// <summary>Gets or sets the action parameter.</summary>
    [BindableProperty]
    public partial object? CommandParameter { get; set; }

    /// <summary>Gets or sets visibility.</summary>
    [BindableProperty]
    public partial bool IsVisible { get; set; } = true;

    /// <summary>Gets or sets availability in addition to Command.CanExecute.</summary>
    [BindableProperty]
    public partial bool IsEnabled { get; set; } = true;

    /// <summary>Gets or sets a label for assistive technology.</summary>
    [BindableProperty]
    public partial string AccessibilityLabel { get; set; } = "";
}
