using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Newtonsoft.Json;
using PQLauncher.JsonTemplates;
using SukiUI;
using SukiUI.Controls;
using SukiUI.Dialogs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace PQLauncher
{
    public partial class MainWindow : SukiWindow
    {
        LauncherConfig launcherConfig;
        string currentMod = "";
        Updater updater;
        System.Diagnostics.Process gameProcess;

        string[] gameLaunchArgs;
        bool shouldLaunchGame = false;

        public static ISukiDialogManager DialogManager = new SukiDialogManager();

        public MainWindow()
        {
            InitializeComponent();

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                WindowDecorations = WindowDecorations.BorderOnly;
                ResizeGrips.IsVisible = false;
            }

            NewsBusy.IsBusy = true;
            UpdatesBusy.IsBusy = true;
            SettingsBusy.IsBusy = true;

            DownloadProgress.IsVisible = false;
            UpdateProgress.IsVisible = false;
            PlayButton.IsVisible = true;
            PlayButton.IsEnabled = false;

            DialogHost.Manager = DialogManager;

            Settings.Load();
            if (Settings.DarkTheme)
            {
                SukiTheme.GetInstance().ChangeBaseTheme(Avalonia.Styling.ThemeVariant.Dark);
                ThemeChange.IsChecked = true;
            }


            //if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            //{
            //    ProtocolHandler.TryParseArguments((args) =>
            //    {
            //        shouldLaunchGame = true;
            //        gameLaunchArgs = args;
            //    });
            //    ProtocolHandler.TryRegister();
            //}

            launcherConfig = new LauncherConfig(new Uri(Platform.LauncherConfigurationUrl));

            _ = Task.Run(async () =>
            {
                var loaded = await LoadConfig();
                if (loaded)
                {
                    // Check if we need to update the launcher
                    var md5 = Updater.GetMD5(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
                    if (launcherConfig.launchermd5 != md5)
                    {
                        OnMainThread(() =>
                        {
                            // Show popup
                            var dlg = DialogManager.CreateDialog();
                            dlg.SetTitle("Launcher Update Available");
                            dlg.SetType(Avalonia.Controls.Notifications.NotificationType.Information);
                            dlg.SetCanDismissWithBackgroundClick(false);
                            dlg.SetContent("A new version of the launcher is available. Would you like to update now?");
                            dlg.AddActionButton("Update", async _ =>
                            {
                                // Send them to main site: marbleblast.com
                                await TopLevel.GetTopLevel(this).Launcher.LaunchUriAsync(new Uri("https://marbleblast.com/index.php/games/pq/category/10-pq"));
                            }, true, []);
                            dlg.AddActionButton("Later", _ => { }, true, []);

                            dlg.TryShow();
                        });
                    }

                    OnMainThread(() =>
                    {
                        PopulateEntries();
                        PlayButton.IsEnabled = true;
                    });
                }
                else
                {
                    OnMainThread(() =>
                    {
                        NewsBusy.IsBusy = false;
                        UpdatesBusy.IsBusy = false;
                        SettingsBusy.IsBusy = false;
                        PlayButton.IsEnabled = true;
                        NewsBlock.Text = "Failed to load config";
                        UpdatesBlock.Text = "Failed to load config";
                    });
                }
            });
        }

        async Task<bool> LoadConfig()
        {
            Directory.CreateDirectory(Platform.ConfigurationPath);

            var downloaded = await launcherConfig.DownloadConfig();
            try
            {
                if (!downloaded)
                {
                    // Load from settings
                    if (!File.Exists(Path.Join(Platform.ConfigurationPath, "config.json")))
                    {
                        return false;
                    }
                    using (var file = File.OpenRead(Path.Join(Platform.ConfigurationPath, "config.json")))
                    {
                        launcherConfig = JsonConvert.DeserializeObject<LauncherConfig>(new StreamReader(file).ReadToEnd());
                    }
                }
                else
                {
                    // Save to settings
                    using (var writer = new StreamWriter(File.Create(Path.Join(Platform.ConfigurationPath, "config.json"))))
                    {
                        writer.Write(launcherConfig.jsonData);
                    }
                }
            }
            catch (Exception e)
            {
                return false;
            }
            return true;
        }

        void PopulateEntries()
        {
            ModConfig defaultMod;
            if (launcherConfig.mods.ContainsKey("pq"))
                defaultMod = launcherConfig.mods["pq"];
            else
                defaultMod = launcherConfig.mods.First().Value;

            // Add to modList
            ModList.Children.Clear();
            // Add default mod
            var defaultBtn = new ModButton();
            ModList.Children.Add(defaultBtn);
            defaultBtn.OnModChanged += OnModChanged;
            defaultBtn.SetModConfig(defaultMod);

            // Add the rest of the mods
            foreach (var mod in launcherConfig.mods)
            {
                if (mod.Key != defaultMod.name)
                {
                    var modBtn = new ModButton();
                    ModList.Children.Add(modBtn);
                    modBtn.OnModChanged += OnModChanged;
                    modBtn.SetModConfig(mod.Value);
                }
            }

            SettingsBusy.IsBusy = false;

            currentMod = defaultMod.name;

            // Focus the first mod
            (ModList.Children.First() as ModButton)?.SetFocused(true);

            Task.Run(FetchHTTPEntries);

            if (shouldLaunchGame)
            {
                shouldLaunchGame = false;
                LaunchGame(false);
                gameLaunchArgs = null;
            }

            RefreshView();
        }

        private void OnModChanged(ModButton sender, ModConfig obj)
        {
            currentMod = obj.name;
            Task.Run(FetchHTTPEntries);
            foreach (var ch in ModList.Children)
            {
                if (ch is ModButton mb)
                    mb.SetFocused(false);
            }
            sender.SetFocused(true);

            RefreshView();
        }

        public void RefreshView()
        {
            // Update buttons
            var modIsInstalled = launcherConfig.mods[currentMod].IsInstalled;
            OpenFolderBtn.IsVisible = modIsInstalled;
            PlayButtonText.Text = modIsInstalled ? "Play" : "Download";
            PlayButtonIcon.Kind = modIsInstalled ? Material.Icons.MaterialIconKind.PlayCircleOutline : Material.Icons.MaterialIconKind.Download;
            UninstallGame.IsEnabled = modIsInstalled;
            RemoveConfiguration.IsEnabled = !modIsInstalled && !launcherConfig.defaultmods.Values.Contains(currentMod); // can remove only if its not installed and its not a default mod
            foreach (var btn in ModList.Children)
            {
                if (btn is ModButton mb)
                    mb.UpdateView();
            }    
        }

        private void OnMainThread(Action action)
        {
            Dispatcher.UIThread.InvokeAsync(action);
        }

        async void FetchHTTPEntries()
        {
            OnMainThread(() =>
            {
                NewsBusy.IsBusy = true;
                UpdatesBusy.IsBusy = true;
                TitleBusy.IsBusy = true;
                GameLocation.Content = "Game Location: " + Settings.InstallationPaths[currentMod];
            });
            var mod = launcherConfig.mods[currentMod];
            var newsTask = LoadNewsAsync(mod);
            var changelogTask = LoadChangelogAsync(mod);
            var imagesTask = LoadImagesAsync(mod);

            await Task.WhenAll(newsTask, changelogTask, imagesTask);
        }

        async Task LoadNewsAsync(ModConfig mod)
        {
            var cacheDir = Path.Join(Platform.ConfigurationPath, "mod", mod.name);
            if (!mod.news.ready) await mod.news.Download(cacheDir);
            OnMainThread(() =>
            {
                FormatHTML(NewsBlock, mod.news.value);
                NewsBusy.IsBusy = false;
            });
        }

        async Task LoadChangelogAsync(ModConfig mod)
        {
            var cacheDir = Path.Join(Platform.ConfigurationPath, "mod", mod.name);
            if (!mod.changelog.ready) await mod.changelog.Download(cacheDir);
            OnMainThread(() =>
            {
                FormatHTML(UpdatesBlock, mod.changelog.value);
                UpdatesBusy.IsBusy = false;
            });
        }

        async Task LoadImagesAsync(ModConfig mod)
        {
            var imageTask = mod.DownloadImage();
            var backdropTask = mod.DownloadBackground();
            await Task.WhenAll(imageTask, backdropTask);

            var image = imageTask.Result;
            var backdrop = backdropTask.Result;

            OnMainThread(() =>
            {
                TitleBusy.IsBusy = false;
                GameTitle.Content = mod.gamename;
                GameImage.Source = image;
                GameBackdrop.Source = backdrop;
            });
        }

        void FormatHTML(TextBlock textBlock, string htmlText)
        {
            textBlock.Text = "";
            // Parse the xml
            // This is a hacky way to parse HTML, but it works for our purposes
            // Fix <br>
            htmlText = htmlText.Replace("<br>", "<br/>");
            htmlText = htmlText.Replace("<hr>", "<hr/>");
            var xml = System.Xml.Linq.XDocument.Parse(htmlText);
            // Find the body element
            var body = xml.Descendants("body").FirstOrDefault();
            // Iterate over each element

            var inlineCollection = new InlineCollection();
            foreach (var element in body.Elements())
            {
                var value = element.Value;
                // Replace <br> with actual line breaks
                value = value.Replace("<br>", "\n");
                if (element.Name == "h1")
                {
                    inlineCollection.Add(new Run(value) { FontSize = 24, FontWeight = FontWeight.Bold });
                    inlineCollection.Add(new LineBreak());
                }
                if (element.Name == "h2")
                {
                    inlineCollection.Add(new Run(value) { FontSize = 20, FontWeight = FontWeight.Bold });
                    inlineCollection.Add(new LineBreak());
                }
                if (element.Name == "p")
                {
                    inlineCollection.Add(new Run(value));
                    inlineCollection.Add(new LineBreak());
                    inlineCollection.Add(new LineBreak());
                }
                if (element.Name == "hr")
                {
                    inlineCollection.Add(new LineBreak());
                }
            }

            textBlock.Inlines = inlineCollection;

        }

        private void AddMod_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var modManager = new ModManager(DialogManager, launcherConfig);
            modManager.RefreshMods += (object sender, EventArgs e) =>
            {
                PopulateEntries();
            };

            var dlg = DialogManager.CreateDialog();
            dlg.SetContent(modManager);
            dlg.TryShow();
        }

        private void OpenGame_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (currentMod != null && currentMod != "")
            {
                Settings.InstallationPaths.TryGetValue(currentMod, out string path);
                if (path != null)
                {
                    Platform.OpenDirectory(path);
                }
            }
        }

        private async void ChangeGameLocation_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (currentMod != null && currentMod != "")
            {
                Settings.InstallationPaths.TryGetValue(currentMod, out string path);
                if (path != null && path != "")
                {
                    Settings.InstallationPaths.TryGetValue(currentMod, out string existingPath);
                    try
                    {
                        var startLoc = await StorageProvider.TryGetFolderFromPathAsync(new Uri(existingPath));
                        var folderTask = StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions()
                        {
                            AllowMultiple = false,
                            SuggestedStartLocation = startLoc,
                            Title = "Select the game folder",
                        });
                        await folderTask.ContinueWith((t) =>
                        {
                            var folder = t.Result;
                            if (folder.Count != 0)
                            {
                                // Set the game folder
                                var selectedFolder = folder.First().Path.ToString();
                                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                                    selectedFolder = selectedFolder.Replace("file:///", "");
                                else
                                    selectedFolder = selectedFolder.Replace("file:///", "/");

                                OnMainThread(() =>
                                {
                                    Settings.InstallationPaths[currentMod] = selectedFolder;
                                    Settings.Save();

                                    GameLocation.Content = "Game Location: " + Settings.InstallationPaths[currentMod];
                                });
                            }
                        });
                    }
                    catch (Exception)
                    {
                        var folderTask = StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions()
                        {
                            AllowMultiple = false,
                            Title = "Select the game folder",
                        });
                        await folderTask.ContinueWith((t) =>
                        {
                            var folder = t.Result;
                            if (folder.Count != 0)
                            {
                                OnMainThread(() =>
                                {
                                    // Set the game folder
                                    var selectedFolder = folder.First().Path.ToString();
                                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                                        selectedFolder = selectedFolder.Replace("file:///", "");
                                    else
                                        selectedFolder = selectedFolder.Replace("file:///", "/");
                                    Settings.InstallationPaths[currentMod] = selectedFolder;
                                    Settings.Save();

                                    GameLocation.Content = "Game Location: " + Settings.InstallationPaths[currentMod];
                                });
                            }
                        });
                    }
                }
                else
                {
                    var folderTask = StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions()
                    {
                        AllowMultiple = false,
                        Title = "Select the game folder",
                    });
                    await folderTask.ContinueWith((t) =>
                    {
                        var folder = t.Result;
                        if (folder.Count != 0)
                        {
                            OnMainThread(() =>
                            {
                                // Set the game folder
                                var selectedFolder = folder.First().Path.ToString();
                                if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                                    selectedFolder = selectedFolder.Replace("file:///", "");
                                else
                                    selectedFolder = selectedFolder.Replace("file:///", "/");
                                Settings.InstallationPaths[currentMod] = selectedFolder;
                                Settings.Save();

                                GameLocation.Content = "Game Location: " + Settings.InstallationPaths[currentMod];
                            });
                        }
                    });
                }
            }
        }

        void DoPlayButton(bool fullUpdate)
        {
            if (currentMod != null && currentMod != "")
            {
                PlayButton.IsVisible = false;
                PlayButton.IsEnabled = false;
                DownloadProgress.IsVisible = true;
                UpdateProgress.IsVisible = true;
                DownloadProgress.Value = 0.0;
                UpdateProgress.Value = 0.0;

                updater = new Updater(launcherConfig.mods[currentMod]);

                bool w1 = false;
                bool w2 = false;
                bool w3 = false;
                var logQueue = new StringBuilder();
                var consoleHistory = new StringBuilder();

                updater.ProgressUpdate += (object sender, UpdateProgress progress) =>
                {
                    if (w1) return;
                    w1 = true;
                    OnMainThread(() =>
                    {
                        w1 = false;
                        DownloadProgress.Value = progress.progress * 100.0 / progress.total;
                    });

                };
                updater.DownloadProgressUpdate += (object sender, UpdateProgress progress) =>
                {
                    if (w2) return;
                    w2 = true;
                    OnMainThread(() =>
                    {
                        w2 = false;
                        UpdateProgress.Value = progress.progress * 100.0 / progress.total;
                    });
                };
                updater.Logger += (object sender, string message) =>
                {
                    bool shouldSchedule = false;

                    lock (logQueue)
                    {
                        logQueue.AppendLine(message);
                        if (!w3)
                        {
                            w3 = true;
                            shouldSchedule = true;
                        }
                    }

                    if (shouldSchedule)
                    {
                        OnMainThread(() =>
                        {
                            string batch;
                            lock (logQueue)
                            {
                                batch = logQueue.ToString();
                                logQueue.Clear();
                                w3 = false; // Reset inside the lock!
                            }

                            consoleHistory.Append(batch);
                            ConsoleBlock.Text = consoleHistory.ToString();
                            ConsoleScroll.ScrollToEnd();
                        });
                    }
                };
                Task.Run(async () =>
                {
                    var res = await updater.Update(fullUpdate);

                    OnMainThread(() =>
                    {
                        if (!res)
                        {
                            var dlg = DialogManager.CreateDialog();
                            dlg.SetTitle("Error");
                            dlg.SetType(Avalonia.Controls.Notifications.NotificationType.Error);
                            dlg.SetCanDismissWithBackgroundClick(true);
                            dlg.SetContent("Failed to update the game. Launch the game anyway?");
                            dlg.AddActionButton("Launch", _ => { LaunchGame(true); }, true, []);
                            dlg.AddActionButton("Close", _ => { }, true, []);

                            dlg.TryShow();
                        }
                        else
                        {
                            LaunchGame(false);
                        }

                        DownloadProgress.IsVisible = false;
                        UpdateProgress.IsVisible = false;

                        PlayButton.IsVisible = true;
                        PlayButton.IsEnabled = true;

                        RefreshView();
                    });
                });
            }
        }

        private void Play_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            DoPlayButton(false);
        }

        void LaunchGame(bool offline)
        {
            if (currentMod != null && currentMod != "")
            {
                PlayButton.IsEnabled = false;

                var gamePath = Settings.InstallationPaths[currentMod];
                var executablePath = launcherConfig.mods[currentMod].launchpath.TrimStart('/');

                var fullPath = Path.Join(gamePath, executablePath);
                gameProcess = Platform.LaunchGame(fullPath, offline, gameLaunchArgs);
                if (gameProcess != null)
                {
                    gameProcess.EnableRaisingEvents = true;
                    gameProcess.Exited += (object sender, EventArgs e) =>
                    {
                        OnMainThread(() =>
                        {
                            PlayButton.IsEnabled = true;
                            IsVisible = true;
                        });
                    };
                    IsVisible = false;
                }
            }
        }

        private void FullUpdate_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            DoPlayButton(true);
        }

        private void Import_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (currentMod != null && currentMod != "")
            {
                var folderPathTask = StorageProvider.TryGetFolderFromPathAsync(new Uri(Settings.InstallationPaths[currentMod]));
                folderPathTask.Wait();
                var fileTask = StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions()
                {
                    AllowMultiple = false,
                    SuggestedStartLocation = folderPathTask.Result,
                    Title = "Select the preferences file",
                });
                fileTask.ContinueWith(async (t) =>
                {
                    var file = t.Result;
                    if (file.Count != 0)
                    {
                        using (var fileStream = await file.First().OpenReadAsync())
                        {
                            using (var sr = new StreamReader(fileStream))
                            {
                                var prefsData = await sr.ReadToEndAsync();
                                // This needs to be appended to the existing prefs file

                                var prefsPath = Path.Join(Settings.InstallationPaths[currentMod], launcherConfig.mods[currentMod].prefsfile.TrimStart('/'));
                                var prefsDir = Path.GetDirectoryName(prefsPath);
                                if (prefsDir != null)
                                {
                                    // Check if we can find the prefs file - case insensitive
                                    var prefsFile = Directory.GetFiles(prefsDir, Path.GetFileName(prefsPath), new EnumerationOptions() { MatchCasing = MatchCasing.CaseInsensitive, RecurseSubdirectories = false }).FirstOrDefault();

                                    // Append
                                    if (prefsFile != null)
                                    {
                                        using (var writer = File.AppendText(prefsFile))
                                        {
                                            await writer.WriteLineAsync();
                                            await writer.WriteAsync(prefsData);
                                        }
                                    }
                                    else
                                    {
                                        // Write new
                                        using (var writer = File.CreateText(prefsPath))
                                        {
                                            await writer.WriteAsync(prefsData);
                                        }
                                    }
                                }
                            }
                        }
                    }
                });
            }
        }

        private void UninstallGame_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var dlg = DialogManager.CreateDialog();
            dlg.SetTitle("Uninstall");
            dlg.SetType(Avalonia.Controls.Notifications.NotificationType.Warning);
            dlg.SetCanDismissWithBackgroundClick(true);
            dlg.SetContent("Are you sure you want to uninstall this game?");
            dlg.AddActionButton("Yes", async _ =>
            {
                var updater = new Updater(launcherConfig.mods[currentMod]);
                await updater.DeleteGame();
                RefreshView();

            }, true, []);
            dlg.AddActionButton("Close", _ => { }, true, []);

            dlg.TryShow();
        }

        private void RemoveConfiguration_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            var modID = currentMod;
            Settings.InstalledMods.Remove(modID);
            Settings.InstallationPaths.Remove(modID);
            launcherConfig.mods.Remove(modID);
            Settings.Save();
            PopulateEntries();
        }

        private void CopyConsole_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            TopLevel.GetTopLevel(this)?.Clipboard?.SetTextAsync(ConsoleBlock.Text);
        }

        private void ThemeChange_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            SukiTheme.GetInstance().SwitchBaseTheme();
            Settings.DarkTheme = !Settings.DarkTheme;
            Settings.Save();
        }

        private void ResizeGrip_PointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (sender is Control control && control.Tag is string edgeName && Enum.TryParse<WindowEdge>(edgeName, out var edge) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginResizeDrag(edge, e);
                e.Handled = true;
            }
        }
    }
}
