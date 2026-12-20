using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PQLauncher.JsonTemplates;
using SukiUI.Dialogs;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;

namespace PQLauncher;

public class ModManagerEntry
{
    public string ID { get; set; }
    public string Name { get; set; }
    public Uri URL { get; set; }
}

public partial class ModManager : UserControl
{
    ISukiDialogManager dialogManager;
    LauncherConfig launcherConfig;

    public event EventHandler? RefreshMods;

    public ModManager(ISukiDialogManager dlgManager, LauncherConfig launcherConfig)
    {
        InitializeComponent();
        dialogManager = dlgManager;
        this.launcherConfig = launcherConfig;
    }

    private void OnMainThread(Action action)
    {
        Dispatcher.UIThread.Post(action);
    }

    private void AddCancel_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        dialogManager.DismissDialog();
    }

    private void AddModConfirm_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            var configUrl = new Uri(ConfigUrlBox.Text);
            Task.Run(async () =>
            {
                await launcherConfig.DownloadMod(null, configUrl);
                OnMainThread(() =>
                {
                    RefreshMods?.Invoke(this, EventArgs.Empty);
                });
            });
        }
        catch (Exception ex)
        {
            return;
        }
        dialogManager.DismissDialog();
    }
}