namespace MVVMCompass;

internal static class LayoutValidation
{
    internal static bool Insets(BindableObject _, object value) => value is Thickness insets &&
        IsLength(insets.Left) && IsLength(insets.Top) && IsLength(insets.Right) && IsLength(insets.Bottom);

    internal static bool Spacing(BindableObject _, object value) => value is double spacing && IsLength(spacing);

    internal static bool ScrollBar(BindableObject _, object value) =>
        value is ScrollBarVisibility visibility && Enum.IsDefined(visibility);

    private static bool IsLength(double value) => double.IsFinite(value) && value >= 0;
}
