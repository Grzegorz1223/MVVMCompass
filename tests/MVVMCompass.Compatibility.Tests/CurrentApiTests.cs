using System.Reflection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using MVVMCompass.ApiContracts;
using MVVMCompass.Core;

namespace MVVMCompass.Compatibility.Tests;

public sealed class CurrentApiTests
{
    [Theory]
    [InlineData(true, "CurrentCoreApi.txt")]
    [InlineData(false, "CurrentMauiApi.txt")]
    public void Current_contract_includes_constraints_inheritance_defaults_nullability_and_AOT_annotations(bool core, string snapshot)
    {
        var actual = ApiSurface.Capture(core ? typeof(NavigationEntry).Assembly : typeof(ViewModelBase).Assembly);
        var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, snapshot));
        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Public_bindable_fields_match_their_properties_and_binding_modes()
    {
        // The API snapshots cover signatures, but cannot see the registrations consumed by XAML.
        var fields = typeof(ViewBase).Assembly.GetExportedTypes()
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(field => field.FieldType == typeof(BindableProperty));
        Assert.All(fields, field =>
        {
            var registration = Assert.IsType<BindableProperty>(field.GetValue(null));
            Assert.Equal(field.DeclaringType, registration.DeclaringType);
            Assert.Equal(field.Name, registration.PropertyName + "Property");
            var property = registration.DeclaringType.GetProperty(registration.PropertyName);
            Assert.NotNull(property);
            Assert.Equal(property.PropertyType, registration.ReturnType);
            Assert.Equal(!property.CanWrite, registration.IsReadOnly);
            Assert.Equal(property.CanWrite ? BindingMode.OneWay : BindingMode.OneWayToSource, registration.DefaultBindingMode);
        });
    }

    [Fact]
    public void Bindable_defaults_preserve_layout_toolbar_and_loading_behavior()
    {
        Assert.Equal(Thickness.Zero, ContainerViewBase.DetailMarginProperty.DefaultValue);
        Assert.Equal(new Thickness(4), ContainerViewBase.TabBarPaddingProperty.DefaultValue);
        Assert.Equal(4d, NavigationSelector.ItemSpacingProperty.DefaultValue);
        Assert.Equal(180u, NavigationContentPresenter.TransitionDurationProperty.DefaultValue);
        Assert.Equal(string.Empty, ViewBase.TitleProperty.DefaultValue);
        Assert.Null(NavigationToolbarDefinition.IsVisibleProperty.DefaultValue);
        Assert.Null(NavigationToolbar.EffectiveBackgroundProperty.DefaultValue);
        Assert.Equal(Colors.Black, NavigationToolbar.EffectiveForegroundColorProperty.DefaultValue);
        Assert.Equal(LoadingType.Loading, LoadingPresentationContext.LoadingTypeProperty.DefaultValue);
        Assert.Null(LoadingPresentationContext.OwnerProperty.DefaultValue);
    }
}
