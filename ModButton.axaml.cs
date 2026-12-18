using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using PQLauncher.JsonTemplates;
using System;
using System.Threading.Tasks;

namespace PQLauncher
{
    public partial class ModButton : UserControl
    {
        ModConfig config;

        public event Action<ModButton, ModConfig> OnModChanged;

        public ModButton()
        {
            InitializeComponent();
        }

        public void SetModConfig(ModConfig config)
        {
            this.config = config;
            ModName.Text = config.gamename;

            var inlineCollection = new InlineCollection();
            inlineCollection.Add(new Run(config.gamename));
            if (config.IsInstalled)
            {
                inlineCollection.Add(new LineBreak());
                inlineCollection.Add(new Run("Installed") { FontWeight = FontWeight.Normal });
            }
            ModName.Inlines = inlineCollection;
            ImageBusy.IsBusy = true;
            Task.Run(async () =>
            {
                var image = await config.DownloadImage();
                await Dispatcher.InvokeAsync(() =>
                {
                    ImageBusy.IsBusy = false;
                    ModImage.Source = image;
                });
            });
        }

        public void UpdateView()
        {
            ModName.Text = config.gamename;

            var inlineCollection = new InlineCollection();
            inlineCollection.Add(new Run(config.gamename));
            if (config.IsInstalled)
            {
                inlineCollection.Add(new LineBreak());
                inlineCollection.Add(new Run("Installed") { FontWeight = FontWeight.Normal });
            }
            ModName.Inlines = inlineCollection;
        }

        private void Button_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            OnModChanged?.Invoke(this, config);
        }

        public void SetFocused(bool focused)
        {
            ActionButton.Classes.Clear();
            if (focused)
                ActionButton.Classes.Add("Flat");
        }
    }
}