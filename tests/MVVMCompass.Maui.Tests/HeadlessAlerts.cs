using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Controls.Platform;
using Microsoft.Maui.Graphics;

namespace MVVMCompass.Maui.Tests;

// Replace only the OS alert presenter. MVVMCompass still invokes the real guard,
// dispatches the view action and validates the originating window and screen.
internal sealed class HeadlessAlerts : IAlertManager, IDisposable
{
    private readonly ServiceProvider services;
    public AlertArguments? Pending { get; private set; }
    public HeadlessAlerts() => services = new ServiceCollection().AddSingleton<IAlertManager>(this).BuildServiceProvider();
    public void Attach(Window window, View screen)
    {
        var context = new MauiContext(services);
        window.Handler ??= new ElementHandler(context);
        window.Page!.Handler ??= new ViewHandler(context);
        screen.Handler ??= new ViewHandler(context);
    }
    public void Answer(bool accept)
    {
        var pending = Assert.IsType<AlertArguments>(Pending);
        Pending = null;
        pending.SetResult(accept);
    }
    public void Subscribe() { }
    public void Unsubscribe() { }
    public void RequestAlert(Page page, AlertArguments args) => Pending = args;
    public void RequestActionSheet(Page page, ActionSheetArguments args) => throw new NotSupportedException();
    public void RequestPrompt(Page page, PromptArguments args) => throw new NotSupportedException();
    public void RequestPageBusy(Page page, bool busy) { }
    public void Dispose() { Pending?.SetResult(false); Pending = null; services.Dispose(); }

    private class ElementHandler(IMauiContext context) : IElementHandler
    {
        public object PlatformView { get; } = new();
        public IElement VirtualView { get; private set; } = null!;
        public IMauiContext MauiContext { get; private set; } = context;
        public void SetMauiContext(IMauiContext value) => MauiContext = value;
        public void SetVirtualView(IElement view) => VirtualView = view;
        public void UpdateValue(string property) { }
        public void DisconnectHandler() { }
        public void Invoke(string command, object? args) { }
    }
    private sealed class ViewHandler(IMauiContext context) : ElementHandler(context), IViewHandler
    {
        public new IView VirtualView => (IView)base.VirtualView;
        public object ContainerView => PlatformView;
        public bool HasContainer { get; set; }
        public Size GetDesiredSize(double width, double height) => new(width, height);
        public void PlatformArrange(Rect frame) { }
    }
}
